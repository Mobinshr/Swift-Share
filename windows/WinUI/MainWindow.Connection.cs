using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using QRCoder;
using SwiftShare;
using System.Collections.ObjectModel;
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
    private async void CreateGroup_Click(object sender, RoutedEventArgs e)
    {
        _groupActionCancellation?.Cancel();
        _groupActionCancellation?.Dispose();
        var action = new CancellationTokenSource();
        _groupActionCancellation = action;
        _groupActionInProgress = true;
        _wifiConnectionRequested = true;
        _showGroupInvitation = true;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T("در حال ساخت گروه…", "Creating group…");
        UpdateDeviceUi();

        try
        {
            if (!await EnsureWifiServicesStartedAsync() || action.IsCancellationRequested)
            {
                if (action.IsCancellationRequested) return;
                _wifiConnectionRequested = false;
                _showGroupInvitation = false;
                FinishGroupAction();
                GroupQrPanel.Visibility = Visibility.Collapsed;
                GroupConnectionStatus.Text = WifiStatusText.Text;
                UpdateDeviceUi();
                return;
            }

            action.Token.ThrowIfCancellationRequested();
            await ShowWifiConnectionQrAsync();
            action.Token.ThrowIfCancellationRequested();
            GroupQrPanel.Visibility = Visibility.Visible;
            GroupConnectionStatus.Text = AppLocalization.T(
                "کد آماده است؛ آن را با برنامه Swift Share روی گوشی اسکن کن.",
                "Invitation ready. Scan it in Swift Share on the phone.");
            CancelGroupActionButton.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException) when (action.IsCancellationRequested)
        {
            // The user intentionally returned to the initial connection screen.
        }
        catch (Exception) when (action.IsCancellationRequested)
        {
            // Closing the active socket can surface as an I/O exception; cancellation is expected.
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not create the group invitation.", error);
            GroupConnectionStatus.Text = AppLocalization.T("ساخت کد دعوت ناموفق بود: ", "Could not create invitation: ") + error.Message;
            _showGroupInvitation = false;
            FinishGroupAction();
            UpdateDeviceUi();
        }
    }

    private async void JoinGroup_Click(object sender, RoutedEventArgs e)
    {
        var input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            PlaceholderText = AppLocalization.T("کد دعوت را اینجا وارد کن", "Paste the invitation here"),
            MinHeight = 100
        };
        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("پیوستن به گروه", "Join group"),
            Content = input,
            PrimaryButtonText = AppLocalization.T("اتصال", "Join"),
            CloseButtonText = AppLocalization.T("انصراف", "Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(input.Text))
            return;

        _groupActionCancellation?.Cancel();
        _groupActionCancellation?.Dispose();
        var action = new CancellationTokenSource();
        _groupActionCancellation = action;
        _groupActionInProgress = true;
        _wifiConnectionRequested = true;
        _showGroupInvitation = false;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال بررسی دعوت‌نامه و ایجاد اتصال…",
            "Validating invitation and connecting…");
        UpdateDeviceUi();

        try
        {
            if (!await EnsureWifiServicesStartedAsync() || action.IsCancellationRequested)
            {
                if (action.IsCancellationRequested) return;
                _wifiConnectionRequested = false;
                throw new InvalidOperationException(AppLocalization.T(
                    "سرویس‌های Wi-Fi راه‌اندازی نشدند. اتصال هات‌اسپات گوشی را بررسی کن.",
                    "Wi-Fi services could not start. Check the phone hotspot connection."));
            }

            action.Token.ThrowIfCancellationRequested();
            await JoinWifiInvitationAsync(input.Text.Trim(), action.Token);
            action.Token.ThrowIfCancellationRequested();
            FinishGroupAction();
            UpdateDeviceUi();
        }
        catch (OperationCanceledException) when (action.IsCancellationRequested)
        {
            // Cancel button restores the original connection view.
        }
        catch (Exception) when (action.IsCancellationRequested)
        {
            // Closing the active socket can surface as an I/O exception; cancellation is expected.
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not join the group.", error);
            GroupConnectionStatus.Text = AppLocalization.T("پیوستن ناموفق بود: ", "Could not join: ") + error.Message;
            await ShowMessageAsync(error.Message, AppLocalization.T("خطای اتصال", "Connection error"));
        }
    }

    private async Task JoinWifiInvitationAsync(string payload, CancellationToken cancellationToken)
    {
        if (!WifiTransport.TryParseConnectionInvitation(payload, out var target) ||
            target is null || target.PairingSecret is null)
            throw new InvalidDataException(AppLocalization.T(
                "کد دعوت معتبر نیست یا اطلاعات جفت‌سازی آن ناقص است.",
                "The invitation is invalid or its pairing information is incomplete."));

        cancellationToken.ThrowIfCancellationRequested();
        if (_preferences.WifiDeviceId.Length != 32)
            _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
        _preferences.Save();

        using var client = new TcpClient();
        _activeGroupJoinClient = client;
        try
        {
            ConfigureTcpClient(client);
            var localWifiAddress = GetPreferredLocalIpv4Address();
            client.Client.Bind(new IPEndPoint(localWifiAddress, 0));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await client.ConnectAsync(target.Address, target.Port, timeout.Token);
            client.ReceiveTimeout = 20_000;
            client.SendTimeout = 20_000;
            using var networkStream = client.GetStream();
            WifiTransport.WritePeerIdentity(
                networkStream, _preferences.WifiDeviceId, Environment.MachineName, pairingRequest: true);
            using (var plainSession = await Task.Run(() => WifiPlainSession.Open(networkStream), timeout.Token))
            {
                plainSession.Stream.WriteByte(WifiTransport.PairCommand);
                plainSession.Stream.Flush();
                if (plainSession.Stream.ReadByte() != WifiTransport.PairAcceptedCommand)
                    throw new CryptographicException(AppLocalization.T("دستگاه میزبان جفت‌سازی را تأیید نکرد.", "The host did not accept pairing."));
            }

            timeout.Token.ThrowIfCancellationRequested();
            WifiPairingStore.SavePeer(
                target.DeviceId, target.Name, target.AddressText, target.PairingSecret);
            var reachableTarget = target with
            {
                PairingSecret = target.PairingSecret,
                IsReachableForSending = true,
                ProbeStatus = WifiPeerProbeStatus.Reachable,
                LastInboundSeenUtc = null
            };
            RememberConfirmedWifiPeer(reachableTarget, target.PairingSecret, localWifiAddress);
            var existing = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == target.DeviceId);
            if (existing is not null) _wifiDevices.Remove(existing);
            _wifiDevices.Add(reachableTarget);
            GroupDevicesList.SelectedItem = reachableTarget;
            GroupConnectionStatus.Text = AppLocalization.T("به دستگاه «", "Paired with ") +
                target.Name + AppLocalization.T("» متصل شدی.", ".");
            WifiStatusText.Text = GroupConnectionStatus.Text;
            AppDiagnostics.Info("Group", "Group pairing completed (plaintext transport) with " + target.DeviceId);
            UpdateDeviceUi();
        }
        finally
        {
            if (ReferenceEquals(_activeGroupJoinClient, client))
                _activeGroupJoinClient = null;
        }
    }

    private void FinishGroupAction()
    {
        _groupActionInProgress = false;
        var action = _groupActionCancellation;
        _groupActionCancellation = null;
        action?.Dispose();
        CancelGroupActionButton.Visibility = Visibility.Collapsed;
    }

    private void CancelGroupAction_Click(object sender, RoutedEventArgs e)
    {
        if (_wifiDevices.Count > 0) return;
        var action = _groupActionCancellation;
        _groupActionCancellation = null;
        try { action?.Cancel(); } catch { }
        action?.Dispose();
        try { _activeGroupJoinClient?.Close(); } catch { }
        _activeGroupJoinClient = null;
        _groupActionInProgress = false;
        _wifiConnectionRequested = false;
        _showGroupInvitation = false;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupActionsPanel.Visibility = Visibility.Visible;
        CancelGroupActionButton.Visibility = Visibility.Collapsed;
        _currentInvitation = "";
        StopWifiReceiving();
        GroupConnectionStatus.Text = AppLocalization.T("اتصال لغو شد؛ آماده شروع دوباره هستی.", "Connection cancelled. Ready to start again.");
        WifiStatusText.Text = GroupConnectionStatus.Text;
        UpdateDeviceUi();
    }

    private async void DisconnectSelectedPeer_Click(object sender, RoutedEventArgs e)
    {
        if (_sendCancellation is not null || _incomingTransferSemaphore.CurrentCount == 0)
            return;
        var target = GroupDevicesList.SelectedItem as WifiPeer ?? _wifiDevices.FirstOrDefault();
        if (target is null) return;

        DisconnectButton.IsEnabled = false;
        var remoteAcknowledged = false;
        try
        {
            using var client = new TcpClient();
            ConfigureTcpClient(client);
            client.Client.Bind(new IPEndPoint(GetPreferredLocalIpv4Address(), 0));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            await client.ConnectAsync(target.Address, target.Port, timeout.Token);
            client.ReceiveTimeout = 4_000;
            client.SendTimeout = 4_000;
            using var networkStream = client.GetStream();
            WifiTransport.WritePeerIdentity(networkStream, _preferences.WifiDeviceId, Environment.MachineName);
            using var session = await Task.Run(() => WifiPlainSession.Open(networkStream), timeout.Token);
            WifiTransport.WriteDisconnectRequest(session.Stream);
            remoteAcknowledged = WifiTransport.ReadDisconnectAcknowledgement(session.Stream);
        }
        catch (Exception error)
        {
            AppDiagnostics.Warning("Group", "Remote disconnect notification failed; local pairing will still be removed: " + error.Message);
        }

        RemoveDisconnectedPeer(target.DeviceId);
        AppDiagnostics.Info("Group", "Local disconnect completed. Remote acknowledged=" + remoteAcknowledged + ".");
    }

    private void RemoveDisconnectedPeer(string deviceId)
    {
        WifiPairingStore.RemovePeer(deviceId);
        _recentlyConfirmedWifiPeers.Remove(deviceId);
        var peer = _wifiDevices.FirstOrDefault(item => item.DeviceId == deviceId);
        if (peer is not null) _wifiDevices.Remove(peer);
        if (_wifiDevices.Count > 0 && GroupDevicesList.SelectedItem is null)
            GroupDevicesList.SelectedItem = _wifiDevices.FirstOrDefault();

        if (_wifiDevices.Count == 0)
        {
            _wifiConnectionRequested = false;
            _showGroupInvitation = false;
            _groupActionInProgress = false;
            var action = _groupActionCancellation;
            _groupActionCancellation = null;
            try { action?.Cancel(); } catch { }
            action?.Dispose();
            _currentInvitation = "";
            GroupQrPanel.Visibility = Visibility.Collapsed;
            StopWifiReceiving();
        }

        GroupConnectionStatus.Text = AppLocalization.T("اتصال قطع شد.", "Connection disconnected.");
        WifiStatusText.Text = GroupConnectionStatus.Text;
        StatusText.Text = GroupConnectionStatus.Text;
        UpdateDeviceUi();
        UpdateChatConnectionHeader();
        ShowDisconnectNotice();
    }

    private void ShowDisconnectNotice()
    {
        DisconnectNoticeText.Text = AppLocalization.T("اتصال قطع شد", "Connection disconnected");
        DisconnectNoticePopup.Visibility = Visibility.Visible;
        _disconnectNoticeTimer.Stop();
        _disconnectNoticeTimer.Start();
    }

    private void CopyInvitation_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentInvitation))
            return;
        var package = new DataPackage();
        package.SetText(_currentInvitation);
        Clipboard.SetContent(package);
        GroupConnectionStatus.Text = AppLocalization.T("کد دعوت کپی شد.", "Invitation copied.");
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e)
    {
        _wifiConnectionRequested = true;
        if (!await EnsureWifiServicesStartedAsync())
        {
            _wifiConnectionRequested = false;
            return;
        }
        await DiscoverPairedWifiPeersAsync();
        UpdateChatConnectionHeader();
    }

    /// <summary>
    /// Starts Wi-Fi services and discovers saved peers in response to a deliberate
    /// user action such as opening chat or choosing files to send. Services remain
    /// stopped at application startup.
    /// </summary>
    private async Task<bool> EnsureWifiConnectionForUserActionAsync()
    {
        _wifiConnectionRequested = true;
        var servicesWereReady = AreWifiServicesReady;
        if (!await EnsureWifiServicesStartedAsync())
        {
            UpdateChatConnectionHeader();
            return false;
        }

        // Initial startup already performs discovery. Refresh here only when
        // the listeners were active before this explicit user action.
        if (servicesWereReady)
            await DiscoverPairedWifiPeersAsync();

        UpdateChatConnectionHeader();
        return true;
    }

    private void GroupDevicesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDeviceUi();
    }

    private void UpdateDeviceUi()
    {
        DeviceCountText.Text = _wifiDevices.Count.ToString(
            System.Globalization.CultureInfo.InvariantCulture) +
            AppLocalization.T(" دستگاه", " device(s)");
        var hasPeers = _wifiDevices.Count > 0;
        EmptyWifiDevicesText.Visibility = hasPeers
            ? Visibility.Collapsed
            : Visibility.Visible;
        ConversationPanel.Visibility = hasPeers
            ? Visibility.Visible
            : Visibility.Collapsed;
        GroupConnectionCheck.Visibility = _wifiDevices.Any(peer => peer.IsReachableForSending)
            ? Visibility.Visible
            : Visibility.Collapsed;
        GroupActionsPanel.Visibility = !hasPeers && !_showGroupInvitation && !_groupActionInProgress
            ? Visibility.Visible
            : Visibility.Collapsed;
        CancelGroupActionButton.Visibility = !hasPeers && _groupActionInProgress
            ? Visibility.Visible
            : Visibility.Collapsed;
        DisconnectButton.Visibility = hasPeers ? Visibility.Visible : Visibility.Collapsed;
        DisconnectButton.IsEnabled = hasPeers &&
            _sendCancellation is null && _incomingTransferSemaphore.CurrentCount > 0;
        UpdateSnowEffectVisibility();
    }

    private void RememberConfirmedWifiPeer(WifiPeer peer, byte[] pairingSecret, IPAddress localAddress)
    {
        if (string.IsNullOrWhiteSpace(peer.DeviceId) ||
            string.Equals(peer.DeviceId, _preferences.WifiDeviceId, StringComparison.Ordinal))
            return;

        _recentlyConfirmedWifiPeers[peer.DeviceId] = new RecentWifiPeerObservation(
            peer with { PairingSecret = pairingSecret.ToArray() },
            localAddress,
            DateTime.UtcNow);
    }

    private async Task DiscoverPairedWifiPeersAsync(bool updateStatus = true)
    {
        if (_isDiscovering) return;
        _isDiscovering = true;
        try
        {
            AppDiagnostics.Verbose("Wi-Fi", "Starting paired-device discovery.");
            var route = GetPreferredWifiRoute();
            var bindAddress = route.Address;
            var cancellationToken = _wifiCancellation?.Token ?? CancellationToken.None;

            IReadOnlyList<WifiPeer> found;
            try
            {
                found = await WifiTransport.DiscoverAsync(
                    bindAddress, TimeSpan.FromSeconds(3), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                AppDiagnostics.Warning(
                    "Wi-Fi",
                    "UDP discovery failed; independent outbound TCP candidates will still be tested: " +
                    error.GetType().Name);
                found = Array.Empty<WifiPeer>();
            }

            var savedPeers = WifiPairingStore.GetPeers().Take(12).ToArray();
            var pairedUdp = new Dictionary<string, WifiPeer>(StringComparer.Ordinal);
            var unpairedUdpCount = 0;
            var localUdpResponseCount = 0;
            foreach (var peer in found)
            {
                if (string.Equals(peer.DeviceId, _preferences.WifiDeviceId, StringComparison.Ordinal))
                {
                    localUdpResponseCount++;
                    continue;
                }

                var secret = WifiPairingStore.GetSecret(peer.DeviceId);
                if (secret is null)
                {
                    unpairedUdpCount++;
                    continue;
                }

                pairedUdp[peer.DeviceId] = peer with { PairingSecret = secret };
            }

            var finalPeers = new Dictionary<string, WifiPeer>(StringComparer.Ordinal);
            var probeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var saved in savedPeers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var secret = WifiPairingStore.GetSecret(saved.DeviceId);
                if (secret is null) continue;

                pairedUdp.TryGetValue(saved.DeviceId, out var udpPeer);
                var displayName = udpPeer?.Name ?? saved.Name;
                var candidates = new List<(string Kind, IPAddress? Address)>
                {
                    ("gateway", route.Gateway)
                };
                candidates.Add((
                    "saved",
                    WifiTransport.TryParseLastKnownIpv4Address(saved.Host, out var savedAddress)
                        ? savedAddress
                        : null));
                if (udpPeer is not null)
                    candidates.Add(("udp", udpPeer.Address));

                var triedAddresses = new HashSet<string>(StringComparer.Ordinal);
                WifiPeerProbeResult lastResult = new(
                    WifiPeerProbeStatus.InvalidAddress, "saved");
                var matched = false;
                foreach (var candidate in candidates)
                {
                    if (candidate.Address is not null &&
                        !triedAddresses.Add(candidate.Address.ToString()))
                        continue;

                    var result = await WifiTransport.ProbePairedPeerAsync(
                        bindAddress,
                        candidate.Address,
                        candidate.Kind,
                        _preferences.WifiDeviceId,
                        Environment.MachineName,
                        saved.DeviceId,
                        cancellationToken);
                    lastResult = result;
                    var probeResultKey = candidate.Kind + ":" + result.Status;
                    probeCounts[probeResultKey] = probeCounts.GetValueOrDefault(probeResultKey) + 1;

                    if (!result.IsReachable || result.Address is null)
                        continue;

                    WifiPairingStore.SavePeer(
                        saved.DeviceId, displayName, result.Address.ToString(), secret);
                    var reachablePeer = new WifiPeer(
                        displayName,
                        result.Address,
                        WifiTransport.TcpPort,
                        saved.DeviceId,
                        secret,
                        IsReachableForSending: true,
                        ProbeStatus: WifiPeerProbeStatus.Reachable);
                    finalPeers[saved.DeviceId] = reachablePeer;
                    RememberConfirmedWifiPeer(reachablePeer, secret, bindAddress);
                    matched = true;
                    break;
                }

                if (matched) continue;

                var fallbackAddress = udpPeer?.Address;
                if (fallbackAddress is null &&
                    WifiTransport.TryParseLastKnownIpv4Address(saved.Host, out var knownAddress))
                    fallbackAddress = knownAddress;
                if (fallbackAddress is not null)
                {
                    finalPeers[saved.DeviceId] = new WifiPeer(
                        displayName,
                        fallbackAddress,
                        WifiTransport.TcpPort,
                        saved.DeviceId,
                        secret,
                        IsReachableForSending: false,
                        ProbeStatus: lastResult.Status);
                }
            }

            var now = DateTime.UtcNow;
            var recentlyConfirmedCount = 0;
            foreach (var entry in _recentlyConfirmedWifiPeers.ToArray())
            {
                var observation = entry.Value;
                if (!WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
                        observation.LocalAddress,
                        bindAddress,
                        observation.LastSeenUtc,
                        now,
                        RecentlyConfirmedWifiPeerLifetime))
                {
                    _recentlyConfirmedWifiPeers.Remove(entry.Key);
                    continue;
                }

                var secret = WifiPairingStore.GetSecret(entry.Key);
                if (secret is null ||
                    finalPeers.TryGetValue(entry.Key, out var existing) &&
                    existing.IsReachableForSending)
                    continue;

                finalPeers[entry.Key] = observation.Peer with
                {
                    PairingSecret = secret,
                    IsReachableForSending = false,
                    ProbeStatus = finalPeers.TryGetValue(entry.Key, out var failedPeer)
                        ? failedPeer.ProbeStatus
                        : observation.Peer.ProbeStatus,
                    LastInboundSeenUtc = observation.LastSeenUtc
                };
                recentlyConfirmedCount++;
            }

            var desired = finalPeers.Values
                .OrderByDescending(peer => peer.IsReachableForSending)
                .ThenBy(peer => peer.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();

            var selectedPeerId = (GroupDevicesList.SelectedItem as WifiPeer)?.DeviceId;
            var desiredIds = desired.Select(peer => peer.DeviceId).ToHashSet(StringComparer.Ordinal);
            for (var index = _wifiDevices.Count - 1; index >= 0; index--)
            {
                if (!desiredIds.Contains(_wifiDevices[index].DeviceId))
                    _wifiDevices.RemoveAt(index);
            }

            for (var index = 0; index < desired.Length; index++)
            {
                var peer = desired[index];
                var currentIndex = -1;
                for (var candidateIndex = 0; candidateIndex < _wifiDevices.Count; candidateIndex++)
                {
                    if (_wifiDevices[candidateIndex].DeviceId == peer.DeviceId)
                    {
                        currentIndex = candidateIndex;
                        break;
                    }
                }

                if (currentIndex < 0)
                {
                    _wifiDevices.Insert(index, peer);
                    continue;
                }

                if (currentIndex != index)
                    _wifiDevices.Move(currentIndex, index);

                var current = _wifiDevices[index];
                if (current.Name != peer.Name ||
                    !current.Address.Equals(peer.Address) ||
                    current.IsReachableForSending != peer.IsReachableForSending ||
                    current.ProbeStatus != peer.ProbeStatus ||
                    current.LastInboundSeenUtc != peer.LastInboundSeenUtc)
                    _wifiDevices[index] = peer;
            }

            var selectedId = selectedPeerId;
            var selected = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == selectedId)
                ?? _wifiDevices.FirstOrDefault();
            if (!ReferenceEquals(GroupDevicesList.SelectedItem, selected))
                GroupDevicesList.SelectedItem = selected;

            GroupActionsPanel.Visibility = _wifiDevices.Count == 0 && !_showGroupInvitation
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateDeviceUi();
            UpdateChatConnectionHeader();

            var reachableCount = desired.Count(peer => peer.IsReachableForSending);
            var unconfirmedCount = desired.Length - reachableCount;
            if (reachableCount > 0)
            {
                GroupConnectionStatus.Text = reachableCount + AppLocalization.T(
                    " دستگاه برای ارسال تأیید شده است.",
                    " device(s) confirmed for sending.") +
                    (unconfirmedCount > 0
                        ? " " + unconfirmedCount + AppLocalization.T(
                            " دستگاه هنوز تأیید نشده است.",
                            " device(s) are not yet confirmed.")
                        : "");
                if (_pendingWifiFiles.Length > 0 && _sendCancellation is null && !_sendQueuePausedByUser)
                    _ = SendWifiAsync(userInitiated: false);
            }
            else if (desired.Length > 0)
            {
                var mostRecent = desired
                    .Where(peer => peer.LastInboundSeenUtc.HasValue)
                    .OrderByDescending(peer => peer.LastInboundSeenUtc)
                    .FirstOrDefault();
                var ageText = mostRecent?.LastInboundSeenUtc is { } lastSeen
                    ? AppLocalization.T(
                        $"گوشی {Math.Max(0, (int)(now - lastSeen).TotalSeconds)} ثانیه پیش از سمت گوشی دیده شده است؛ ",
                        $"Phone was last seen inbound {Math.Max(0, (int)(now - lastSeen).TotalSeconds)} seconds ago; ")
                    : "";
                var reasonPeer = desired.FirstOrDefault(peer => peer.ProbeStatus.HasValue);
                GroupConnectionStatus.Text = ageText + AppLocalization.T(
                    "اتصال خروجی برای ارسال هنوز تأیید نشده است.",
                    "outbound connectivity for sending has not been confirmed.") +
                    (reasonPeer?.ProbeStatus is { } status
                        ? " " + GetProbeStatusMessage(status)
                        : "");
            }
            else if (updateStatus)
            {
                WifiStatusText.Text = AppLocalization.T(
                    "لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR را یک‌بار اسکن کن.",
                    "Connect this PC to the phone hotspot and scan the QR code once.");
            }

            AppDiagnostics.Info(
                "Wi-Fi",
                $"Connectivity snapshot: gateway={(route.Gateway is null ? "absent" : "present")}; UDP visible={found.Count}; paired UDP={pairedUdp.Count}; " +
                $"unpaired UDP={unpairedUdpCount}; local UDP={localUdpResponseCount}; " +
                $"probe results {FormatProbeCounts(probeCounts, "gateway")}; " +
                $"{FormatProbeCounts(probeCounts, "saved")}; {FormatProbeCounts(probeCounts, "udp")}; " +
                $"inbound retained={recentlyConfirmedCount}; outbound ready={reachableCount}; " +
                $"not confirmed={unconfirmedCount}.");
        }
        catch (OperationCanceledException) when (_wifiCancellation?.IsCancellationRequested == true)
        {
        }
        catch (Exception error)
        {
            AppDiagnostics.Warning("Wi-Fi", "Paired-device discovery failed: " + error.GetType().Name + ": " + error.Message);
            if (updateStatus)
                WifiStatusText.Text = AppLocalization.T(
                    "جست‌وجوی دستگاه ناموفق بود: ",
                    "Device discovery failed: ") + error.Message;
        }
        finally
        {
            _isDiscovering = false;
        }
    }

    private static string FormatProbeCounts(
        IReadOnlyDictionary<string, int> counts,
        string addressKind)
    {
        var statuses = Enum.GetValues<WifiPeerProbeStatus>();
        return addressKind + "[" + string.Join(
            ",",
            statuses.Select(status =>
                status + "=" + counts.GetValueOrDefault(addressKind + ":" + status))) + "]";
    }

    private static string GetProbeStatusMessage(WifiPeerProbeStatus status) => status switch
    {
        WifiPeerProbeStatus.ConnectionRefused => AppLocalization.T(
            "گوشی در دسترس است، اما گیرندهٔ Swift Share روی آن گوش نمی‌دهد.",
            "Phone is reachable, but the Swift Share receiver is not listening."),
        WifiPeerProbeStatus.ConnectTimeout => AppLocalization.T(
            "گوشی پاسخ نداد؛ ممکن است هات‌اسپات اتصال ورودی را مسدود کرده باشد.",
            "Phone did not answer; the hotspot may block inbound connections."),
        WifiPeerProbeStatus.WrongIdentity => AppLocalization.T(
            "پاسخ مربوط به دستگاه جفت‌شده نیست؛ جفت‌سازی را بررسی کن.",
            "The responding device identity does not match the paired phone."),
        WifiPeerProbeStatus.NoPong => AppLocalization.T(
            "اتصال برقرار شد، اما پاسخ تأیید گوشی دریافت نشد.",
            "The connection opened, but the phone did not return a valid Pong."),
        WifiPeerProbeStatus.NotOnSubnet => AppLocalization.T(
            "نشانی دستگاه در شبکهٔ Wi-Fi فعلی نیست.",
            "The peer address is not on the active Wi-Fi subnet."),
        WifiPeerProbeStatus.InvalidAddress => AppLocalization.T(
            "نشانی معتبر برای دستگاه جفت‌شده در دسترس نیست.",
            "No valid address is available for the paired device."),
        _ => AppLocalization.T("اتصال خروجی تأیید شد.", "Outbound connection confirmed.")
    };

    private async Task<bool> EnsureWifiServicesStartedAsync()
    {
        if (!WifiServiceActivationPolicy.ShouldStartServices(_wifiConnectionRequested))
        {
            AppDiagnostics.Warning("Wi-Fi", "Ignored service startup without an explicit user connection request.");
            return false;
        }
        if (AreWifiServicesReady) return true;
        if (_startingWifiServices) return false;

        _startingWifiServices = true;
        StopWifiReceiving();
        try
        {
            AppDiagnostics.Info("Wi-Fi", "Starting direct Wi-Fi services after an explicit user request.");
            if (_preferences.WifiDeviceId.Length != 32)
                _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
            _preferences.Save();

            // Never expose transfer listeners on Ethernet, VPN, loopback, or
            // multiple adapters. Windows can identify a wireless route, but it
            // cannot prove the route's SSID is the phone hotspot; the user must
            // connect to the phone hotspot before explicitly starting the group.
            var route = GetPreferredWifiRoute();
            var bindAddress = route.Address;
            var sockets = WifiServiceSockets.Start(
                WifiTransport.TcpPort,
                WifiTransport.DiscoveryPort,
                bindAddress);
            _wifiListener = sockets.Listener;
            _wifiDiscoveryServer = sockets.Discovery;
            _activeWifiBindAddress = route.Address;
            _activeWifiInterfaceId = route.InterfaceId;
            _wifiCancellation = new CancellationTokenSource();
            _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);

            AppDiagnostics.Info("Wi-Fi", $"Bound TCP/UDP transfer services to hotspot Wi-Fi address {bindAddress}.");
            var token = _wifiCancellation.Token;
            _ = WifiTransport.RespondToDiscoveryAsync(
                _wifiDiscoveryServer, Environment.MachineName, _preferences.WifiDeviceId, token);
            _ = ReceiveWifiLoopAsync(_wifiListener, token);

            StatusText.Text = AppLocalization.T("در انتظار دستگاه جفت‌شده…", "Waiting for a paired device…");
            TransferProgress.Value = 0;
            try
            {
                await ShowWifiConnectionQrAsync();
                WifiStatusText.Text = AppLocalization.T(
                    "سرویس انتقال پس از درخواست شما روی رابط Wi-Fi انتخاب‌شده فعال است؛ مطمئن شو این همان هات‌اسپات گوشی است.",
                    "Transfer services are active on the selected Wi-Fi route after your request; confirm it is the phone hotspot.");
            }
            catch (InvalidOperationException)
            {
                GroupQrPanel.Visibility = Visibility.Collapsed;
                GroupConnectionStatus.Text = AppLocalization.T(
                    "سرویس آماده است؛ کد دعوت پس از اتصال به هات‌اسپات گوشی نمایش داده می‌شود.",
                    "Services are ready; the invitation appears after connecting to the phone hotspot.");
                WifiStatusText.Text = GroupConnectionStatus.Text;
            }
            await DiscoverPairedWifiPeersAsync();
            return AreWifiServicesReady;
        }
        catch (Exception error)
        {
            AppDiagnostics.Warning("Wi-Fi", "Wi-Fi services remain stopped until a usable phone-hotspot route is available: " + error.Message);
            StopWifiReceiving();
            WifiStatusText.Text = AppLocalization.T(
                "برای شروع انتقال، لپ‌تاپ را به هات‌اسپات گوشی وصل کن. ",
                "Connect this PC to the phone hotspot to start transfer. ") + error.Message;
            return false;
        }
        finally
        {
            _startingWifiServices = false;
        }
    }

    private async Task ShowWifiConnectionQrAsync()
    {
        var address = GetPreferredLocalIpv4Address();
        _wifiInvitationSecret ??= RandomNumberGenerator.GetBytes(32);
        _currentInvitation = WifiTransport.CreateConnectionInvitation(
            Environment.MachineName, _preferences.WifiDeviceId, address, _wifiInvitationSecret);

        var pngBytes = WifiInvitationQr.CreatePng(_currentInvitation);
        var bitmap = new BitmapImage();
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(pngBytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        await bitmap.SetSourceAsync(stream);
        GroupQrImage.Source = bitmap;
        GroupQrAddress.Text = AppLocalization.T("نشانی رایانه: ", "Computer address: ") + address;
        GroupQrPanel.Visibility = _showGroupInvitation
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static (IPAddress Address, string InterfaceId, IPAddress? Gateway) GetPreferredWifiRoute()
    {
        var addressCandidates = new List<WifiNetworkAddressCandidate>();
        var routeCandidates = new List<(IPAddress Address, string InterfaceId, IPAddress Gateway, IPAddress Mask)>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            try
            {
                var properties = network.GetIPProperties();
                var gateways = properties.GatewayAddresses
                    .Select(gateway => gateway.Address)
                    .Where(WifiTransport.IsUsableIpv4Address)
                    .Distinct()
                    .ToArray();

                foreach (var entry in properties.UnicastAddresses)
                {
                    var candidate = entry.Address;
                    if (!WifiTransport.IsUsableIpv4Address(candidate) ||
                        entry.IPv4Mask is not { AddressFamily: AddressFamily.InterNetwork } mask)
                        continue;

                    var matchingGateways = gateways.Where(gateway =>
                        WifiNetworkAddressSelector.IsInSameSubnet(candidate, mask, gateway)).ToArray();
                    addressCandidates.Add(new WifiNetworkAddressCandidate(
                        candidate,
                        matchingGateways.Length > 0,
                        network.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                        network.Id));

                    foreach (var gatewayAddress in matchingGateways)
                        routeCandidates.Add((candidate, network.Id, gatewayAddress, mask));
                }
            }
            catch (NetworkInformationException)
            {
                // Ignore interfaces that disappear during enumeration.
            }
        }

        var selectedAddress = WifiNetworkAddressSelector.SelectPreferredAddress(addressCandidates);
        var selectedRoute = routeCandidates.FirstOrDefault(candidate =>
            candidate.Address.Equals(selectedAddress) &&
            addressCandidates.Any(item =>
                item.Address.Equals(selectedAddress) &&
                item.InterfaceId == candidate.InterfaceId &&
                item.IsWireless &&
                item.HasGateway));
        if (string.IsNullOrWhiteSpace(selectedRoute.InterfaceId))
            throw new InvalidOperationException("The selected Wi-Fi interface disappeared while reading its route.");

        var gateway = WifiPeerProbePolicy.SelectGatewayCandidate(
            selectedAddress,
            selectedRoute.Mask,
            routeCandidates
                .Where(candidate => candidate.Address.Equals(selectedAddress) &&
                    candidate.InterfaceId == selectedRoute.InterfaceId)
                .Select(candidate => candidate.Gateway));
        if (gateway is null)
            AppDiagnostics.Warning(
                "Wi-Fi",
                "The selected Wi-Fi interface has no unique gateway candidate; saved and UDP peer addresses will still be probed.");

        return (selectedAddress, selectedRoute.InterfaceId, gateway);
    }

    private static IPAddress GetPreferredLocalIpv4Address() => GetPreferredWifiRoute().Address;

    private bool IsBoundWifiRouteAvailable()
    {
        var address = _activeWifiBindAddress;
        var interfaceId = _activeWifiInterfaceId;
        if (address is null || string.IsNullOrWhiteSpace(interfaceId))
            return false;

        try
        {
            var network = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(candidate =>
                string.Equals(candidate.Id, interfaceId, StringComparison.Ordinal));
            if (network is null || network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
                return false;

            var properties = network.GetIPProperties();
            var unicast = properties.UnicastAddresses.FirstOrDefault(entry => entry.Address.Equals(address));
            if (unicast is null)
                return false;

            return properties.GatewayAddresses.Any(gateway =>
                gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.Any.Equals(gateway.Address) &&
                !IPAddress.IsLoopback(gateway.Address) &&
                WifiNetworkAddressSelector.IsInSameSubnet(address, unicast.IPv4Mask, gateway.Address));
        }
        catch (NetworkInformationException)
        {
            return false;
        }
    }

    private static void ConfigureTcpClient(TcpClient client)
    {
        client.NoDelay = true;
        client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
    }

    private void CancelPendingRouteRecovery()
    {
        var pending = _routeRecoveryCts;
        _routeRecoveryCts = null;
        try { pending?.Cancel(); } catch { }
        pending?.Dispose();
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            // Ignore route events when the user has not explicitly started a session.
            if (!_wifiConnectionRequested)
            {
                CancelPendingRouteRecovery();
                return;
            }

            // Events from VPN, Ethernet, or another adapter must not disturb a
            // still-healthy binding. If a previous recovery attempt left the
            // requested session temporarily without listeners, a new route event
            // is also a reason to retry the selected Wi-Fi route.
            var routeNeedsRecovery = AreWifiServicesReady
                ? WifiRouteChangePolicy.ShouldStopServicesOnAddressChange(
                    AreWifiServicesReady,
                    IsBoundWifiRouteAvailable())
                : _wifiConnectionRequested;
            if (!routeNeedsRecovery)
            {
                CancelPendingRouteRecovery();
                return;
            }

            CancelPendingRouteRecovery();
            _routeRecoveryCts = new CancellationTokenSource();
            _ = RecoverWifiServicesAsync(_routeRecoveryCts.Token);
        });
    }

    private async Task RecoverWifiServicesAsync(CancellationToken token, int delayMilliseconds = 2500)
    {
        try
        {
            await Task.Delay(delayMilliseconds, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested) return;
        DispatcherQueue.TryEnqueue(async () =>
        {
            if (token.IsCancellationRequested || !_wifiConnectionRequested)
                return;

            // Re-check the exact original interface after the DHCP/hotspot handoff
            // grace period. A transient address notification should not tear down
            // a route that has already recovered.
            if (AreWifiServicesReady && IsBoundWifiRouteAvailable())
            {
                CancelPendingRouteRecovery();
                return;
            }

            if (_startingWifiServices)
            {
                _ = RecoverWifiServicesAsync(token, 250);
                return;
            }

            const string faMessage =
                "مسیر هات‌اسپات تغییر کرده؛ در حال بازیابی خودکار اتصال Wi-Fi…";
            const string enMessage =
                "The hotspot route changed. Recovering the Wi-Fi session automatically…";
            GroupConnectionStatus.Text = AppLocalization.T(faMessage, enMessage);
            WifiStatusText.Text = GroupConnectionStatus.Text;
            AppDiagnostics.Warning("Wi-Fi", "The original bound route was unavailable after the recovery grace period; attempting a controlled rebind.");

            CancelActiveSend();
            StopWifiReceiving();
            GroupQrPanel.Visibility = Visibility.Collapsed;

            var restarted = await EnsureWifiServicesStartedAsync();
            if (!restarted)
            {
                GroupActionsPanel.Visibility = Visibility.Visible;
                const string faFailure =
                    "بازیابی خودکار انجام نشد؛ به هات‌اسپات گوشی وصل شو و دوباره «ایجاد گروه» یا «جست‌وجو» را بزن.";
                const string enFailure =
                    "Automatic recovery failed. Reconnect to the phone hotspot and choose Create group or Search again.";
                GroupConnectionStatus.Text = AppLocalization.T(faFailure, enFailure);
                WifiStatusText.Text = GroupConnectionStatus.Text;
            }
            else
            {
                AppDiagnostics.Info("Wi-Fi", "Wi-Fi services were rebound successfully after the route-change grace period.");
            }
        });
    }


}
