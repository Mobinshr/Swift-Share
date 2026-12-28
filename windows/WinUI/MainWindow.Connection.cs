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
        _wifiConnectionRequested = true;
        _showGroupInvitation = true;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T("در حال ساخت گروه…", "Creating group…");

        if (!await EnsureWifiServicesStartedAsync())
        {
            _wifiConnectionRequested = false;
            _showGroupInvitation = false;
            GroupQrPanel.Visibility = Visibility.Collapsed;
            GroupConnectionStatus.Text = WifiStatusText.Text;
            GroupActionsPanel.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            await ShowWifiConnectionQrAsync();
            GroupQrPanel.Visibility = Visibility.Visible;
            GroupConnectionStatus.Text = AppLocalization.T(
                "کد آماده است؛ آن را با برنامه Swift Share روی گوشی اسکن کن.",
                "Invitation ready. Scan it in Swift Share on the phone.");
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not create the group invitation.", error);
            GroupConnectionStatus.Text = AppLocalization.T("ساخت کد دعوت ناموفق بود: ", "Could not create invitation: ") + error.Message;
            GroupActionsPanel.Visibility = Visibility.Visible;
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

        _wifiConnectionRequested = true;
        _showGroupInvitation = false;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال بررسی دعوت‌نامه و ایجاد اتصال…",
            "Validating invitation and connecting…");
        try
        {
            if (!await EnsureWifiServicesStartedAsync())
            {
                _wifiConnectionRequested = false;
                throw new InvalidOperationException(AppLocalization.T(
                    "سرویس‌های Wi-Fi راه‌اندازی نشدند. اتصال هات‌اسپات گوشی را بررسی کن.",
                    "Wi-Fi services could not start. Check the phone hotspot connection."));
            }
            await JoinWifiInvitationAsync(input.Text.Trim());
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not join the group.", error);
            GroupConnectionStatus.Text = AppLocalization.T("پیوستن ناموفق بود: ", "Could not join: ") + error.Message;
            await ShowMessageAsync(error.Message, AppLocalization.T("خطای اتصال", "Connection error"));
        }
    }

    private async Task JoinWifiInvitationAsync(string payload)
    {
        if (!WifiTransport.TryParseConnectionInvitation(payload, out var target) ||
            target is null || target.PairingSecret is null)
            throw new InvalidDataException(AppLocalization.T(
                "کد دعوت معتبر نیست یا اطلاعات جفت‌سازی آن ناقص است.",
                "The invitation is invalid or its pairing information is incomplete."));

        if (_preferences.WifiDeviceId.Length != 32)
            _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
        _preferences.Save();

        using var client = new TcpClient();
        ConfigureTcpClient(client);
        var localWifiAddress = GetPreferredLocalIpv4Address();
        client.Client.Bind(new IPEndPoint(localWifiAddress, 0));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await client.ConnectAsync(target.Address, target.Port, timeout.Token);
        client.ReceiveTimeout = 20_000;
        client.SendTimeout = 20_000;
        using var networkStream = client.GetStream();
        WifiTransport.WritePeerIdentity(
            networkStream, _preferences.WifiDeviceId, Environment.MachineName, pairingRequest: true);
        using (var plainSession = await Task.Run(() => WifiPlainSession.Open(networkStream)))
        {
            plainSession.Stream.WriteByte(WifiTransport.PairCommand);
            plainSession.Stream.Flush();
            if (plainSession.Stream.ReadByte() != WifiTransport.PairAcceptedCommand)
                throw new CryptographicException(AppLocalization.T("دستگاه میزبان جفت‌سازی را تأیید نکرد.", "The host did not accept pairing."));
        }

        WifiPairingStore.SavePeer(
            target.DeviceId, target.Name, target.AddressText, target.PairingSecret);
        RememberConfirmedWifiPeer(target, target.PairingSecret, localWifiAddress);
        var existing = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == target.DeviceId);
        if (existing is not null) _wifiDevices.Remove(existing);
        _wifiDevices.Add(target);
        GroupDevicesList.SelectedItem = target;
        GroupConnectionStatus.Text = AppLocalization.T("به دستگاه «", "Paired with ") +
            target.Name + AppLocalization.T("» متصل شدی.", ".");
        WifiStatusText.Text = GroupConnectionStatus.Text;
        AppDiagnostics.Info("Group", "Group pairing completed (plaintext transport) with " + target.DeviceId);
        UpdateDeviceUi();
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
        EmptyWifiDevicesText.Visibility = _wifiDevices.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        ConversationPanel.Visibility = _wifiDevices.Count == 0
            ? Visibility.Collapsed
            : Visibility.Visible;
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
            var bindAddress = GetPreferredLocalIpv4Address();
            var cancellationToken = _wifiCancellation?.Token ?? CancellationToken.None;
            IReadOnlyList<WifiPeer> found;
            try
            {
                found = await WifiTransport.DiscoverAsync(
                    bindAddress,
                    TimeSpan.FromSeconds(3),
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                // A failed UDP socket must not prevent the independent TCP
                // last-known-peer fallback from running.
                AppDiagnostics.Warning("Wi-Fi", "UDP discovery failed; trying paired-device TCP fallback: " + error.Message);
                found = Array.Empty<WifiPeer>();
            }

            // Refresh a saved address only when the response belongs to a paired device.
            // A broadcast response from this PC itself is not a destination device.
            var trusted = new List<WifiPeer>();
            var pairedUdpCount = 0;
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
                    var suffix = peer.DeviceId.Length >= 6 ? peer.DeviceId[^6..] : "invalid";
                    AppDiagnostics.Verbose(
                        "Wi-Fi",
                        "Ignored a UDP discovery response without a matching paired-device record. DeviceIdSuffix=" + suffix + ".");
                    continue;
                }

                WifiPairingStore.SavePeer(peer.DeviceId, peer.Name, peer.AddressText, secret);
                var pairedPeer = peer with { PairingSecret = secret };
                trusted.Add(pairedPeer);
                RememberConfirmedWifiPeer(pairedPeer, secret, bindAddress);
                pairedUdpCount++;
            }

            var knownPeers = WifiPairingStore.GetPeers()
                .Where(saved => trusted.All(peer => peer.DeviceId != saved.DeviceId))
                .Take(12)
                .ToArray();
            var recoveredResults = await Task.WhenAll(knownPeers.Select(async saved =>
            {
                var secret = WifiPairingStore.GetSecret(saved.DeviceId);
                if (secret is null ||
                    !WifiTransport.TryParseLastKnownIpv4Address(saved.Host, out var address) ||
                    address is null)
                    return null;

                var reachable = await WifiTransport.ProbePairedPeerAsync(
                    bindAddress,
                    saved.Host,
                    _preferences.WifiDeviceId,
                    Environment.MachineName,
                    saved.DeviceId,
                    cancellationToken);
                return reachable
                    ? new WifiPeer(saved.Name, address, WifiTransport.TcpPort, saved.DeviceId, secret)
                    : null;
            }));
            var recoveredPeers = recoveredResults.OfType<WifiPeer>().ToArray();
            trusted.AddRange(recoveredPeers);
            foreach (var peer in recoveredPeers)
            {
                if (peer.PairingSecret is { } secret)
                    RememberConfirmedWifiPeer(peer, secret, bindAddress);
            }

            // A paired device that has just completed a valid inbound TCP request
            // is positively known to be on this Wi-Fi subnet. Keep that verified
            // address across short UDP/TCP discovery gaps instead of clearing the
            // destination list immediately after one unsuccessful scan.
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
                if (secret is null)
                {
                    _recentlyConfirmedWifiPeers.Remove(entry.Key);
                    continue;
                }

                if (trusted.Any(peer => peer.DeviceId == entry.Key))
                    continue;

                trusted.Add(observation.Peer with { PairingSecret = secret });
                recentlyConfirmedCount++;
            }

            var selectedId = (GroupDevicesList.SelectedItem as WifiPeer)?.DeviceId;
            _wifiDevices.Clear();
            foreach (var peer in trusted)
                _wifiDevices.Add(peer);

            GroupActionsPanel.Visibility = _wifiDevices.Count == 0 && !_showGroupInvitation
                ? Visibility.Visible
                : Visibility.Collapsed;

            var selected = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == selectedId)
                ?? _wifiDevices.FirstOrDefault();
            GroupDevicesList.SelectedItem = selected;
            UpdateDeviceUi();
            UpdateChatConnectionHeader();

            if (trusted.Count > 0)
            {
                GroupConnectionStatus.Text = trusted.Count + AppLocalization.T(
                    " دستگاه جفت‌شده آماده انتقال است.",
                    " paired device(s) ready for transfer.");
                if (_pendingWifiFiles.Length > 0 && _sendCancellation is null && !_sendQueuePausedByUser)
                    _ = SendWifiAsync(userInitiated: false);
            }
            else if (updateStatus)
            {
                WifiStatusText.Text = AppLocalization.T(
                    "لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR را یک‌بار اسکن کن.",
                    "Connect this PC to the phone hotspot and scan the QR code once.");
            }

            AppDiagnostics.Info(
                "Wi-Fi",
                $"Discovery completed. UDP visible={found.Count}; paired UDP={pairedUdpCount}; " +
                $"unpaired UDP={unpairedUdpCount}; local UDP responses={localUdpResponseCount}; " +
                $"TCP fallback={recoveredPeers.Length}; recently confirmed retained={recentlyConfirmedCount}; " +
                $"total paired={trusted.Count}.");
        }
        catch (OperationCanceledException) when (_wifiCancellation?.IsCancellationRequested == true)
        {
        }
        catch (Exception error)
        {
            AppDiagnostics.Warning("Wi-Fi", "Paired-device discovery failed: " + error.Message);
            if (updateStatus)
                WifiStatusText.Text = AppLocalization.T("جست‌وجوی دستگاه ناموفق بود: ", "Device discovery failed: ") + error.Message;
        }
        finally
        {
            _isDiscovering = false;
        }
    }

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

    private static (IPAddress Address, string InterfaceId) GetPreferredWifiRoute()
    {
        var candidates = new List<WifiNetworkAddressCandidate>();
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
                    .Where(address => address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.Any.Equals(address) && !IPAddress.IsLoopback(address))
                    .ToArray();

                foreach (var entry in properties.UnicastAddresses)
                {
                    var candidate = entry.Address;
                    if (candidate.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(candidate))
                        continue;

                    var octets = candidate.GetAddressBytes();
                    if (octets[0] == 0 || octets[0] == 127 || octets[0] >= 224 ||
                        (octets[0] == 169 && octets[1] == 254))
                        continue;

                    var hasGatewayOnSubnet = gateways.Any(gateway =>
                        WifiNetworkAddressSelector.IsInSameSubnet(candidate, entry.IPv4Mask, gateway));

                    candidates.Add(new WifiNetworkAddressCandidate(
                        candidate, hasGatewayOnSubnet,
                        network.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                        network.Id));
                }
            }
            catch (NetworkInformationException)
            {
                // Ignore network interfaces that disappear during enumeration.
            }
        }

        var selectedAddress = WifiNetworkAddressSelector.SelectPreferredAddress(candidates);
        var selectedRoute = candidates.First(candidate =>
            candidate.Address.Equals(selectedAddress) && candidate.IsWireless && candidate.HasGateway);
        return (selectedAddress, selectedRoute.InterfaceId);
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
