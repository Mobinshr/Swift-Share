using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using QRCoder;
using SwiftShare;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.Graphics;

namespace SwiftShare.WinUI;

public sealed partial class MainWindow
{
    private static string FormatTransferBytes(long bytes)
    {
        var value = Math.Max(0, bytes);
        var units = new[] { "B", "KB", "MB", "GB", "TB" };
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.0} {units[unit]}";
    }

    private static (string Kind, string Glyph) GetSharePresentation(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".heic" =>
                (AppLocalization.T("عکس", "Image"), "🖼️"),
            ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".3gp" or ".m4v" =>
                (AppLocalization.T("ویدیو", "Video"), "🎬"),
            ".mp3" or ".wav" or ".aac" or ".flac" or ".ogg" or ".m4a" =>
                (AppLocalization.T("صوت", "Audio"), "🎵"),
            ".pdf" or ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx" or ".txt" or ".rtf" =>
                (AppLocalization.T("سند", "Document"), "📄"),
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" =>
                (AppLocalization.T("فایل فشرده", "Archive"), "🗜️"),
            _ => (AppLocalization.T("فایل", "File"), "📦")
        };
    }

    private void AddIncomingShare(string path, string senderName)
    {
        var fileName = Path.GetFileName(path);
        var size = new FileInfo(path).Length;
        var (kind, glyph) = GetSharePresentation(path);
        var details = AppLocalization.T("از ", "From ") + senderName + " • " +
            FormatTransferBytes(size) + " • " + DateTime.Now.ToString("HH:mm");
        _incomingShares.Insert(0, new SharedFileMessage(fileName, kind, details, glyph, path));
        AddChatFileMessage(path, senderName, outgoing: false);
        while (_incomingShares.Count > 40)
            _incomingShares.RemoveAt(_incomingShares.Count - 1);

        var english = AppLocalization.CurrentLanguage == "en";
        IncomingShareCountText.Text = english ? $"{_incomingShares.Count} files" : $"{_incomingShares.Count} فایل";
        ConversationEmptyText.Visibility = Visibility.Collapsed;
    }

    private async void IncomingShareList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SharedFileMessage message || !File.Exists(message.Path))
            return;

        try
        {
            Process.Start(new ProcessStartInfo { FileName = message.Path, UseShellExecute = true });
        }
        catch (Exception error)
        {
            await ShowMessageAsync(
                AppLocalization.T("بازکردن فایل ناموفق بود: ", "Could not open the file: ") + error.Message,
                AppLocalization.T("بازکردن فایل", "Open file"));
        }
    }

    private void SetTransferProgress(double value, long? transferredBytes = null, long? totalBytes = null)
    {
        var fraction = Math.Clamp(value, 0d, 1d);
        TransferProgress.Value = fraction * 100d;
        TransferPercentText.Text = $"{Math.Round(fraction * 100d):0}%";
        if (transferredBytes.HasValue && totalBytes.HasValue)
        {
            TransferBytesText.Text = $"{FormatTransferBytes(transferredBytes.Value)} / {FormatTransferBytes(totalBytes.Value)}";
        }
    }

    private static string FormatTransferEta(long seconds)
    {
        if (seconds < 60)
            return AppLocalization.T($"حدود {seconds} ثانیه باقی مانده", $"About {seconds}s left");

        var minutes = seconds / 60;
        var remainingSeconds = seconds % 60;
        return remainingSeconds == 0
            ? AppLocalization.T($"حدود {minutes} دقیقه باقی مانده", $"About {minutes}m left")
            : AppLocalization.T($"حدود {minutes} دقیقه و {remainingSeconds} ثانیه باقی مانده",
                $"About {minutes}m {remainingSeconds}s left");
    }

    private async Task ReceiveWifiLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException) when (token.IsCancellationRequested)
            {
                break;
            }

            ConfigureTcpClient(client);
            _incomingWifiClients.TryAdd(client, 0);
            _ = Task.Run(() => ProcessIncomingWifiClientAsync(client, token));
        }
    }

    private async Task ProcessIncomingWifiClientAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            var transferDisplayAwakeRequested = false;
            try
            {
                client.ReceiveTimeout = TransferProtocol.PreAuthenticationTimeoutSeconds * 1000;
                client.SendTimeout = TransferProtocol.PreAuthenticationTimeoutSeconds * 1000;
                using var networkStream = client.GetStream();
                var identity = WifiTransport.ReadPeerIdentity(networkStream);
                var storedSecret = WifiPairingStore.GetSecret(identity.DeviceId);
                var isPaired = storedSecret is not null;
                AppDiagnostics.Info(
                    "Wi-Fi",
                    $"Incoming peer identity received. PairingRequest={identity.PairingRequest}; PreviouslyPaired={isPaired}.");

                var pairingSecret = identity.PairingRequest
                    ? _wifiInvitationSecret?.ToArray()
                        ?? throw new CryptographicException("No active pairing invitation is available.")
                    : storedSecret ?? _wifiInvitationSecret?.ToArray()
                        ?? throw new CryptographicException("This device is not paired.");

                using var plainSession = await Task.Run(
                    () => WifiPlainSession.Open(networkStream), token);
                client.ReceiveTimeout = TransferProtocol.TransferIdleTimeoutSeconds * 1000;
                client.SendTimeout = TransferProtocol.TransferIdleTimeoutSeconds * 1000;
                var command = plainSession.Stream.ReadByte();

                if (isPaired && storedSecret is not null &&
                    (command == WifiTransport.PingCommand ||
                     command == WifiTransport.ChatMessageCommand ||
                     command == WifiTransport.TransferCommand))
                {
                    // Capture endpoints before the connection is disposed. The
                    // queued UI callback must never read a closed TcpClient.
                    var remotePeerAddress = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
                    var localPeerAddress = (client.Client.LocalEndPoint as IPEndPoint)?.Address;
                    var peerInterfaceId = _activeWifiInterfaceId;
                    if (remotePeerAddress is not null &&
                        localPeerAddress is not null &&
                        !string.IsNullOrWhiteSpace(peerInterfaceId))
                    {
                        DispatcherQueue.TryEnqueue(() =>
                            UpdatePairedPeerFromIncomingConnection(
                                identity,
                                remotePeerAddress,
                                localPeerAddress,
                                peerInterfaceId,
                                storedSecret));
                    }
                }

                if (command == WifiTransport.PingCommand && isPaired)
                {
                    WifiTransport.WritePingResponse(plainSession.Stream, _preferences.WifiDeviceId);
                    return;
                }

                if (command == WifiTransport.DisconnectCommand && isPaired && !identity.PairingRequest)
                {
                    WifiTransport.WriteDisconnectAcknowledgement(plainSession.Stream);
                    DispatcherQueue.TryEnqueue(() => RemoveDisconnectedPeer(identity.DeviceId));
                    AppDiagnostics.Info("Group", "Paired peer requested disconnection.");
                    return;
                }

                if (command == WifiTransport.PairCommand)
                {
                    var peerAddress = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "";
                    WifiPairingStore.SavePeer(
                        identity.DeviceId, identity.Name, peerAddress, pairingSecret);
                    plainSession.Stream.WriteByte(WifiTransport.PairAcceptedCommand);
                    plainSession.Stream.Flush();

                    if (identity.PairingRequest || !isPaired)
                    {
                        _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);
                        DispatcherQueue.TryEnqueue(async () => await ShowWifiConnectionQrAsync());
                    }

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        _showGroupInvitation = false;
                        GroupQrPanel.Visibility = Visibility.Collapsed;
                        FinishGroupAction();
                        GroupConnectionStatus.Text = AppLocalization.T("دستگاه «", "Paired with ") +
                            identity.Name + AppLocalization.T("»؛ در حال بررسی اتصال خروجی برای ارسال.", "; verifying outbound connectivity for sending.");
                        StatusText.Text = AppLocalization.T("جفت‌سازی کامل شد (بدون رمزنگاری).", "Pairing completed (unencrypted transport).");
                        _ = DiscoverPairedWifiPeersAsync();
                    });
                    return;
                }

                if (isPaired && command == WifiTransport.ChatMessageCommand)
                {
                    var message = WifiTransport.ReadChatMessage(plainSession.Stream);
                    WifiTransport.WriteChatMessageAcknowledgement(plainSession.Stream);
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        AddChatTextMessage(message, identity.Name, outgoing: false);
                        ChatStatusText.Text = AppLocalization.T(
                            "پیام جدید از " + identity.Name,
                            "New message from " + identity.Name);
                    });
                    AppDiagnostics.Info("Chat", "Incoming text message accepted from a paired device.");
                    return;
                }

                if (!isPaired || command != WifiTransport.TransferCommand)
                    throw new CryptographicException(AppLocalization.T(
                        "درخواست از دستگاه جفت‌شده معتبر نیست.",
                        "The incoming request is not from a paired device."));

                await _incomingTransferSemaphore.WaitAsync(token);
                try
                {
                    using var approvalTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    approvalTimeout.CancelAfter(TimeSpan.FromSeconds(60));
                    AppDiagnostics.Info("Wi-Fi", "Incoming transfer request received; awaiting user approval.");
                    var approved = await ConfirmIncomingTransferAsync(identity.Name, approvalTimeout.Token);
                    if (!approved)
                    {
                        AppDiagnostics.Warning("Wi-Fi", "Incoming transfer was declined or the approval prompt expired.");
                        DispatcherQueue.TryEnqueue(() =>
                            WifiStatusText.Text = AppLocalization.T(
                                "درخواست دریافت رد شد یا منقضی شد.",
                                "Incoming transfer was declined or expired."));
                        return;
                    }

                    await ChangeTransferDisplayAwakeAsync(true);
                    transferDisplayAwakeRequested = true;
                    AppDiagnostics.Info("Wi-Fi", "Incoming transfer approved; starting plaintext receive.");
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        TransferProgressPanel.Visibility = Visibility.Visible;
                        TransferFileNameText.Text = AppLocalization.T("در حال دریافت فایل…", "Receiving file…");
                        TransferQueueText.Text = "";
                        TransferEtaText.Text = "";
                        TransferActivityText.Text = AppLocalization.T("در حال دریافت و تأیید فایل…", "Receiving and verifying file…");
                        TransferPercentText.Text = "0%";
                        TransferBytesText.Text = AppLocalization.T("در حال آماده‌سازی…", "Preparing…");
                        WifiStatusText.Text = AppLocalization.T(
                            "در حال دریافت و بررسی فایل بدون رمزنگاری…",
                            "Receiving and verifying the file (unencrypted transport)…");
                        SetTransferProgress(0);
                    });

                    var progress = new ProgressUpdateThrottle(new Progress<double>(value =>
                        DispatcherQueue.TryEnqueue(() => SetTransferProgress(value))));
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(
                            plainSession.Stream, progress, token, _preferences.SaveFolder), token);
                    AppDiagnostics.Info("Wi-Fi", "Incoming plaintext file transfer completed and verified.");
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        AddIncomingShare(path, identity.Name);
                        if (_preferences.AutoOpenReceivedFiles)
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                            }
                            catch (Exception openError)
                            {
                                AppDiagnostics.Warning("Wi-Fi", "Received file could not be opened automatically: " + openError.Message);
                            }
                        }
                        WifiStatusText.Text = AppLocalization.T("فایل دریافت و تأیید شد: ", "File received and verified: ") +
                            Path.GetFileName(path);
                        StatusText.Text = AppLocalization.T("دریافت کامل شد.", "Receive completed.");
                        TransferFileNameText.Text = Path.GetFileName(path);
                        TransferBytesText.Text = AppLocalization.T("دریافت و بررسی کامل شد", "Received and verified");
                        TransferActivityText.Text = AppLocalization.T("فایل دریافت و تأیید شد.", "File received and verified.");
                        SetTransferProgress(1);
                    });
                }
                finally
                {
                    _incomingTransferSemaphore.Release();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (OperationCanceledException)
            {
                AppDiagnostics.Warning("Wi-Fi", "Incoming connection timed out or its approval expired.");
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                AppDiagnostics.Error("Wi-Fi", "Incoming file transfer or peer request failed.", error);
                DispatcherQueue.TryEnqueue(() =>
                    WifiStatusText.Text = AppLocalization.T("دریافت ناموفق بود: ", "Receive failed: ") + error.Message);
            }
            finally
            {
                if (transferDisplayAwakeRequested)
                    await ChangeTransferDisplayAwakeAsync(false);
                _incomingWifiClients.TryRemove(client, out _);
            }
        }
    }

    private async Task<bool> ConfirmIncomingTransferAsync(string deviceName, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ContentDialog? dialog = null;

        using var registration = cancellationToken.Register(() =>
        {
            completion.TrySetResult(false);
            DispatcherQueue.TryEnqueue(() =>
            {
                try { dialog?.Hide(); }
                catch (System.Runtime.InteropServices.COMException) { }
            });
        });

        if (!DispatcherQueue.TryEnqueue(async () =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                completion.TrySetResult(false);
                return;
            }

            dialog = new ContentDialog
            {
                Title = AppLocalization.T("درخواست دریافت", "Incoming transfer"),
                Content = AppLocalization.T("دستگاه «", "Device “") + deviceName +
                    AppLocalization.T("» می‌خواهد فایلی ارسال کند. دریافت را تأیید می‌کنی؟", "” wants to send a file. Accept it?"),
                PrimaryButtonText = AppLocalization.T("دریافت", "Accept"),
                CloseButtonText = AppLocalization.T("رد", "Decline"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = RootGrid.XamlRoot
            };

            try
            {
                var result = await dialog.ShowAsync();
                completion.TrySetResult(result == ContentDialogResult.Primary);
            }
            catch (System.Runtime.InteropServices.COMException error)
            {
                AppDiagnostics.Warning(
                    "Wi-Fi",
                    "Incoming approval dialog could not be shown (another ContentDialog may already be open): " +
                    error.HResult.ToString("X8"));
                completion.TrySetResult(false);
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
        }))
            return false;

        try
        {
            return await completion.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private void StopWifiReceiving()
    {
        CancelPendingRouteRecovery();
        var cancellation = _wifiCancellation;
        _wifiCancellation = null;
        try { cancellation?.Cancel(); } catch { }
        foreach (var client in _incomingWifiClients.Keys)
        {
            try { client.Close(); } catch { }
        }
        _incomingWifiClients.Clear();
        try { _wifiListener?.Stop(); } catch { }
        _wifiListener = null;
        try { _wifiDiscoveryServer?.Dispose(); } catch { }
        _wifiDiscoveryServer = null;
        _activeWifiBindAddress = null;
        _activeWifiInterfaceId = null;
        cancellation?.Dispose();

        if (_wifiInvitationSecret is { } secret)
            CryptographicOperations.ZeroMemory(secret);
        _wifiInvitationSecret = null;
        _currentInvitation = "";
    }

    private async void Send_Click(object sender, RoutedEventArgs e) =>
        await SendWifiAsync();

    private async Task SendWifiAsync(bool userInitiated = true)
    {
        if (_sendQueuePausedByUser && !userInitiated) return;
        if (userInitiated) _sendQueuePausedByUser = false;
        var selectedTarget = GroupDevicesList.SelectedItem as WifiPeer;
        var target = userInitiated
            ? selectedTarget ?? (_wifiDevices.Count == 1 ? _wifiDevices[0] : null)
            : selectedTarget?.IsReachableForSending == true
                ? selectedTarget
                : _wifiDevices.FirstOrDefault(peer => peer.IsReachableForSending);
        string[] files;

        if (_pendingWifiFiles.Length > 0)
        {
            files = _pendingWifiFiles;
        }
        else
        {
            var picker = new FileOpenPicker();
            foreach (var extension in new[]
            {
                "*", ".c", ".cc", ".cpp", ".cxx", ".h", ".hh", ".hpp", ".hxx", ".inl", ".ipp",
                ".py", ".pyw", ".pyi", ".ipynb", ".pyx", ".pxd", ".pxi"
            })
                picker.FileTypeFilter.Add(extension);
            WinRT.Interop.InitializeWithWindow.Initialize(
                picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var selectedFiles = await picker.PickMultipleFilesAsync();
            if (selectedFiles is null || selectedFiles.Count == 0) return;
            files = selectedFiles.Select(file => file.Path)
                .Where(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path))
                .ToArray();
        }

        if (files.Length == 0) return;
        if (target is not null && !target.IsReachableForSending)
        {
            _pendingWifiFiles = files;
            _sendQueuePausedByUser = true;
            if (userInitiated)
            {
                var ready = await EnsureWifiConnectionForUserActionAsync();
                if (ready)
                {
                    target = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == target.DeviceId);
                    if (target?.IsReachableForSending != true &&
                        _wifiDevices.Any(peer => peer.IsReachableForSending))
                        target = _wifiDevices.First(peer => peer.IsReachableForSending);
                }
            }

            if (target?.IsReachableForSending == true)
                _sendQueuePausedByUser = false;

            if (target?.IsReachableForSending != true)
            {
                _sendQueuePausedByUser = true;
                var reason = target?.ProbeStatus is { } probeStatus
                    ? GetProbeStatusMessage(probeStatus)
                    : AppLocalization.T(
                        "گوشی دیده شده، اما اتصال خروجی برای ارسال هنوز تأیید نشده است.",
                        "The phone was seen, but outbound connectivity for sending has not been confirmed.");
                GroupConnectionStatus.Text = reason;
                WifiStatusText.Text = reason;
                StatusText.Text = AppLocalization.T(
                    "فایل‌ها در صف می‌مانند تا اتصال خروجی تأیید شود.",
                    "Files remain queued until outbound connectivity is confirmed.");
                return;
            }
        }

        if (target is null)
        {
            _pendingWifiFiles = files;
            GroupConnectionStatus.Text = AppLocalization.T(
                "در حال جست‌وجوی گوشی جفت‌شده…",
                "Searching for the paired phone…");
            StatusText.Text = AppLocalization.T(
                "فایل‌ها در صف می‌مانند تا مقصد پیدا شود.",
                "Files will stay queued until a destination is found.");

            if (userInitiated)
            {
                var ready = await EnsureWifiConnectionForUserActionAsync();
                if (!ready)
                {
                    GroupConnectionStatus.Text = WifiStatusText.Text;
                    StatusText.Text = AppLocalization.T(
                        "پس از اتصال رایانه به هات‌اسپات گوشی، دوباره ارسال را بزن.",
                        "Connect this PC to the phone hotspot, then try sending again.");
                }
                else if (_wifiDevices.Count == 0)
                {
                    GroupConnectionStatus.Text = AppLocalization.T(
                        "گوشی جفت‌شده پیدا نشد؛ اتصال و جفت‌سازی را بررسی کن.",
                        "No paired phone was found. Check the connection and pairing.");
                }
            }
            return;
        }

        if (_sendCancellation is not null) return;
        // Keep only files that have not yet been acknowledged so retry never resends completed items.
        _pendingWifiFiles = files;
        _sendCancellation = new CancellationTokenSource();
        var token = _sendCancellation.Token;
        CancelTransferButton.Visibility = Visibility.Visible;
        SendButton.IsEnabled = false;
        TransferProgressPanel.Visibility = Visibility.Visible;
        TransferProgress.Value = 0;
        var transferSucceeded = false;

        try
        {
            for (var index = 0; index < files.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                var filePath = files[index];
                var fileSize = new FileInfo(filePath).Length;
                WifiStatusText.Text = AppLocalization.T(
                    $"در حال ارسال فایل {index + 1} از {files.Length}: {Path.GetFileName(filePath)}",
                    $"Sending file {index + 1} of {files.Length}: {Path.GetFileName(filePath)}");
                StatusText.Text = AppLocalization.T("در حال اتصال به ", "Connecting to ") + target.Name + "…";
                TransferFileNameText.Text = Path.GetFileName(filePath);
                TransferQueueText.Text = AppLocalization.T(
                    $"فایل {index + 1} از {files.Length}",
                    $"File {index + 1} of {files.Length}");
                TransferEtaText.Text = AppLocalization.T("در حال محاسبه…", "Calculating…");
                TransferActivityText.Text = AppLocalization.T("در حال اتصال به مقصد…", "Connecting to destination…");
                TransferBytesText.Text = $"0 B / {FormatTransferBytes(fileSize)}";
                SetTransferProgress(0);

                var transferClock = new Stopwatch();
                var progress = new ProgressUpdateThrottle(new Progress<double>(value =>
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        var fraction = Math.Clamp(value, 0d, 1d);
                        var sentBytes = (long)(fraction * fileSize);
                        SetTransferProgress(fraction, sentBytes, fileSize);
                        if (fraction >= 0.999d)
                        {
                            TransferEtaText.Text = "";
                            TransferActivityText.Text = AppLocalization.T(
                                "در حال تأیید فایل در دستگاه مقصد…",
                                "Waiting for destination verification…");
                        }
                        else
                        {
                            var remaining = TransferTimeEstimator.EstimateRemainingSeconds(
                                fraction, transferClock.Elapsed);
                            TransferEtaText.Text = remaining.HasValue
                                ? FormatTransferEta(remaining.Value)
                                : AppLocalization.T("در حال محاسبه زمان…", "Estimating time…");
                            TransferActivityText.Text = AppLocalization.T(
                                "در حال ارسال فایل…",
                                "Sending file…");
                        }
                    })));

                using var client = new TcpClient();
                _activeSendWifiClient = client;
                try
                {
                    ConfigureTcpClient(client);
                    var localWifiAddress = GetPreferredLocalIpv4Address();
                    client.Client.Bind(new IPEndPoint(localWifiAddress, 0));
                    using var connectionTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    connectionTimeout.CancelAfter(TimeSpan.FromSeconds(20));
                    try
                    {
                        await client.ConnectAsync(target.Address, target.Port, connectionTimeout.Token);
                    }
                    catch (SocketException error) when (!token.IsCancellationRequested)
                    {
                        var probeStatus = error.SocketErrorCode == SocketError.ConnectionRefused
                            ? WifiPeerProbeStatus.ConnectionRefused
                            : WifiPeerProbeStatus.ConnectTimeout;
                        MarkWifiPeerUnreachable(target, probeStatus);
                        throw new InvalidOperationException(GetProbeStatusMessage(probeStatus), error);
                    }
                    catch (OperationCanceledException error) when (!token.IsCancellationRequested)
                    {
                        MarkWifiPeerUnreachable(target, WifiPeerProbeStatus.ConnectTimeout);
                        throw new InvalidOperationException(
                            GetProbeStatusMessage(WifiPeerProbeStatus.ConnectTimeout), error);
                    }
                    token.ThrowIfCancellationRequested();
                    client.ReceiveTimeout = 120_000;
                    client.SendTimeout = 120_000;
                    using var networkStream = client.GetStream();
                    if (WifiPairingStore.GetSecret(target.DeviceId) is null)
                        throw new InvalidOperationException(AppLocalization.T("این دستگاه دیگر جفت‌شده نیست.", "This device is no longer paired."));
                    WifiTransport.WritePeerIdentity(
                        networkStream, _preferences.WifiDeviceId, Environment.MachineName);
                    using var plainSession = await Task.Run(
                        () => WifiPlainSession.Open(networkStream), token);
                    plainSession.Stream.WriteByte(WifiTransport.TransferCommand);
                    plainSession.Stream.Flush();
                    await ChangeTransferDisplayAwakeAsync(true);
                    try
                    {
                        transferClock.Start();
                        await Task.Run(
                            () => TransferProtocol.SendFileAsync(
                                plainSession.Stream, filePath, progress, token), token);
                        TransferEtaText.Text = "";
                        TransferActivityText.Text = AppLocalization.T(
                            "مقصد فایل را تأیید کرد.",
                            "The receiver verified the file.");
                    }
                    finally
                    {
                        await ChangeTransferDisplayAwakeAsync(false);
                    }
                    AddChatFileMessage(filePath, Environment.MachineName, outgoing: true);
                    _pendingWifiFiles = files.Skip(index + 1).ToArray();
                }
                finally
                {
                    if (ReferenceEquals(_activeSendWifiClient, client))
                        _activeSendWifiClient = null;
                }
            }

            WifiStatusText.Text = AppLocalization.T(
                files.Length == 1
                    ? "فایل ارسال شد و مقصد صحت آن را تأیید کرد."
                    : $"{files.Length} فایل ارسال شد و مقصد صحت همه را تأیید کرد.",
                files.Length == 1
                    ? "File sent and verified by the receiver."
                    : $"{files.Length} files sent and verified by the receiver.");
            StatusText.Text = AppLocalization.T("ارسال کامل شد.", "Transfer completed.");
            TransferQueueText.Text = AppLocalization.T(
                $"{files.Length} فایل ارسال و تأیید شد",
                $"{files.Length} file(s) sent and verified");
            TransferEtaText.Text = "";
            TransferActivityText.Text = AppLocalization.T(
                "همهٔ فایل‌ها در مقصد تأیید شدند.",
                "All files were verified by the receiver.");
            SetTransferProgress(1);
            transferSucceeded = true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            _sendQueuePausedByUser = true;
            SetSendCancelledStatus();
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            _sendQueuePausedByUser = true;
            SetSendCancelledStatus();
        }
        catch (Exception error)
        {
            _sendQueuePausedByUser = true;
            WifiStatusText.Text = AppLocalization.T("ارسال ناموفق بود: ", "Send failed: ") + error.Message;
            await ShowMessageAsync(error.Message, AppLocalization.T("خطای انتقال", "Transfer error"));
        }
        finally
        {
            if (transferSucceeded)
            {
                _pendingWifiFiles = Array.Empty<string>();
                _sendQueuePausedByUser = false;
            }
            FinishSendOperation();
        }
    }

    private void CancelTransfer_Click(object sender, RoutedEventArgs e)
    {
        CancelActiveSend();
        StatusText.Text = AppLocalization.T("در حال لغو ارسال…", "Cancelling transfer…");
    }

    private void CancelActiveSend()
    {
        if (_pendingWifiFiles.Length > 0) _sendQueuePausedByUser = true;
        try { _sendCancellation?.Cancel(); } catch { }
        try { _activeSendWifiClient?.Close(); } catch { }
    }

    private void FinishSendOperation()
    {
        var cancellation = _sendCancellation;
        _sendCancellation = null;
        cancellation?.Dispose();
        _activeSendWifiClient = null;
        CancelTransferButton.Visibility = Visibility.Collapsed;
        SendButton.IsEnabled = true;
    }

    private void SetSendCancelledStatus()
    {
        var message = AppLocalization.T(
            "ارسال لغو شد؛ ممکن است فایل جاری درست پیش از لغو در مقصد کامل شده باشد.",
            "Sending was cancelled. The current file may have completed just before cancellation.");
        StatusText.Text = message;
        WifiStatusText.Text = message;
    }

    private async Task ShowMessageAsync(string message, string title)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap },
            CloseButtonText = AppLocalization.T("باشه", "OK"),
            XamlRoot = RootGrid.XamlRoot
        };
        await dialog.ShowAsync();
    }



    private void MarkWifiPeerUnreachable(WifiPeer peer, WifiPeerProbeStatus status)
    {
        var index = -1;
        for (var candidate = 0; candidate < _wifiDevices.Count; candidate++)
        {
            if (_wifiDevices[candidate].DeviceId == peer.DeviceId)
            {
                index = candidate;
                break;
            }
        }

        if (index >= 0)
            _wifiDevices[index] = _wifiDevices[index] with
            {
                IsReachableForSending = false,
                ProbeStatus = status
            };

        UpdateDeviceUi();
        var message = GetProbeStatusMessage(status);
        GroupConnectionStatus.Text = message;
        WifiStatusText.Text = message;
        StatusText.Text = AppLocalization.T(
            "فایل‌های تأییدنشده در صف باقی ماندند.",
            "Unconfirmed files remain queued.");
        UpdateChatConnectionHeader();
    }

    private void UpdatePairedPeerFromIncomingConnection(
        WifiPeerIdentity identity,
        IPAddress peerAddress,
        IPAddress localAddress,
        string interfaceId,
        byte[] storedSecret)
    {
        if (!WifiTransport.IsUsableIpv4Address(peerAddress) ||
            !WifiTransport.IsUsableIpv4Address(localAddress) ||
            string.IsNullOrWhiteSpace(interfaceId))
            return;

        try
        {
            var network = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(candidate =>
                string.Equals(candidate.Id, interfaceId, StringComparison.Ordinal));
            if (network is null || network.OperationalStatus != OperationalStatus.Up)
                return;

            var unicast = network.GetIPProperties().UnicastAddresses.FirstOrDefault(entry =>
                entry.Address.Equals(localAddress));
            if (unicast?.IPv4Mask is null ||
                !WifiNetworkAddressSelector.IsInSameSubnet(localAddress, unicast.IPv4Mask, peerAddress))
                return;
        }
        catch (NetworkInformationException)
        {
            return;
        }

        // The socket is bound to the selected Wi-Fi route. Only accept address
        // changes from a usable IPv4 peer on that same subnet.
        try
        {
            WifiPairingStore.SavePeer(
                identity.DeviceId,
                identity.Name,
                peerAddress.ToString(),
                storedSecret);
        }
        catch (Exception error)
        {
            // A disk-write failure must not break an otherwise valid incoming
            // ping, chat message, or transfer on the active Wi-Fi connection.
            AppDiagnostics.Warning("Wi-Fi", "Could not persist the latest paired-peer address: " + error.Message);
        }

        var existing = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == identity.DeviceId);
        var inboundSeenAt = DateTime.UtcNow;
        // An inbound ping/chat updates the observation timestamp, but it does not
        // invalidate a still-current successful outbound identity probe.
        var outboundWasConfirmed = existing?.IsReachableForSending == true;
        var updated = new WifiPeer(
            identity.Name,
            peerAddress,
            WifiTransport.TcpPort,
            identity.DeviceId,
            storedSecret,
            IsReachableForSending: outboundWasConfirmed,
            ProbeStatus: outboundWasConfirmed
                ? WifiPeerProbeStatus.Reachable
                : existing?.ProbeStatus,
            LastInboundSeenUtc: inboundSeenAt);
        RememberConfirmedWifiPeer(updated, storedSecret, localAddress);
        if (existing is null)
            _wifiDevices.Add(updated);
        else
            _wifiDevices[_wifiDevices.IndexOf(existing)] = updated;

        if (GroupDevicesList.SelectedItem is not WifiPeer selected ||
            selected.DeviceId == identity.DeviceId)
            GroupDevicesList.SelectedItem = updated;

        UpdateDeviceUi();
        UpdateChatConnectionHeader();
        AppDiagnostics.Info(
            "Wi-Fi",
            "Updated the saved address for an already-paired device from a valid incoming local Wi-Fi connection.");
    }

}
