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

public sealed partial class MainWindow : Window
{
    private readonly ObservableCollection<WifiPeer> _wifiDevices = new();
    private readonly AppPreferences _preferences;
    private readonly DispatcherQueueTimer _updateTimer;
    private readonly DispatcherQueueTimer _updateBlinkTimer;
    private readonly DispatcherQueueTimer _wifiDiscoveryTimer;
    private bool _updateBlinkPhase;

    private string[] _pendingWifiFiles = Array.Empty<string>();
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeWifiClient;
    private TcpClient? _activeSendWifiClient;
    private CancellationTokenSource? _wifiCancellation;
    private CancellationTokenSource? _sendCancellation;
    private byte[]? _wifiInvitationSecret;
    private string _currentInvitation = "";
    private bool _showGroupInvitation;
    private bool _updateBusy;
    private bool _isDiscovering;
    private bool _startingWifiServices;
    private bool _isStarted;
    private bool _updateAvailable;
    private AppUpdate? _availableUpdate;

    private bool AreWifiServicesReady =>
        _wifiListener is not null &&
        _wifiDiscoveryServer is not null &&
        _wifiCancellation is { IsCancellationRequested: false };

    internal MainWindow(AppPreferences preferences)
    {
        InitializeComponent();
        var windowId = Win32Interop.GetWindowIdFromWindow(
            WinRT.Interop.WindowNative.GetWindowHandle(this));
        var appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Title = "Swift Share";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "SwiftShare.ico");
        if (File.Exists(iconPath))
            appWindow.SetIcon(iconPath);
        appWindow.Resize(new SizeInt32(1060, 700));
        _preferences = preferences;
        MainContentGrid.SizeChanged += MainContentGrid_SizeChanged;
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();

        GroupDevicesList.ItemsSource = _wifiDevices;
        VersionText.Text = "v" + UpdateManager.CurrentVersion;

        _wifiDiscoveryTimer = DispatcherQueue.CreateTimer();
        _wifiDiscoveryTimer.Interval = TimeSpan.FromSeconds(20);
        _wifiDiscoveryTimer.IsRepeating = true;
        _wifiDiscoveryTimer.Tick += async (_, _) =>
        {
            if (_isDiscovering || _sendCancellation is not null) return;
            if (AreWifiServicesReady)
                await DiscoverPairedWifiPeersAsync(updateStatus: false);
            else
                await EnsureWifiServicesStartedAsync();
        };

        _updateTimer = DispatcherQueue.CreateTimer();
        _updateTimer.Interval = TimeSpan.FromHours(6);
        _updateTimer.IsRepeating = true;
        _updateBlinkTimer = DispatcherQueue.CreateTimer();
        _updateBlinkTimer.Interval = TimeSpan.FromMilliseconds(620);
        _updateBlinkTimer.IsRepeating = true;
        _updateBlinkTimer.Tick += (_, _) =>
        {
            _updateBlinkPhase = !_updateBlinkPhase;
            UpdateIndicatorHalo.Opacity = _availableUpdate is null
                ? 0
                : _updateBlinkPhase ? 0.42 : 0.06;
        };
        ApplyLanguageToUi();

        _updateTimer.Tick += async (_, _) =>
        {
            if (_preferences.AutoCheckUpdates &&
                !_updateBusy &&
                DateTime.UtcNow - _preferences.LastUpdateCheckUtc >= TimeSpan.FromHours(6))
            {
                await CheckUpdatesAsync(showPrompt: false);
            }
        };

        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
        RootGrid.Loaded += async (_, _) =>
        {
            if (_isStarted) return;
            _isStarted = true;
            AppDiagnostics.Info("Startup", $"WinUI 3 main window ready. Version={UpdateManager.CurrentVersion}");
            _wifiDiscoveryTimer.Start();
            _updateTimer.Start();
            await EnsureWifiServicesStartedAsync();
            if (_preferences.AutoCheckUpdates &&
                (_preferences.UpdateAvailable ||
                 DateTime.UtcNow - _preferences.LastUpdateCheckUtc >= TimeSpan.FromHours(6)))
            {
                await CheckUpdatesAsync(showPrompt: false);
            }
        };

        Closed += (_, _) =>
        {
            NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            _wifiDiscoveryTimer.Stop();
            _updateTimer.Stop();
            _updateBlinkTimer.Stop();
            CancelActiveSend();
            StopWifiReceiving();
        };
    }

    private void MainContentGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 860;
        if (compact)
        {
            MainContentGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            MainContentGrid.ColumnDefinitions[1].Width = new GridLength(0);
            MainContentGrid.ColumnSpacing = 0;
            Grid.SetColumn(TransferPanel, 0);
            Grid.SetRow(TransferPanel, 1);
        }
        else
        {
            MainContentGrid.ColumnDefinitions[0].Width = new GridLength(1.12, GridUnitType.Star);
            MainContentGrid.ColumnDefinitions[1].Width = new GridLength(0.88, GridUnitType.Star);
            MainContentGrid.ColumnSpacing = 20;
            Grid.SetColumn(TransferPanel, 1);
            Grid.SetRow(TransferPanel, 0);
        }
    }

    private void ApplyLanguageToUi()
    {
        var english = AppLocalization.CurrentLanguage == "en";
        RootGrid.FlowDirection = english ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        HeaderTagline.Text = english ? "DIRECT • PRIVATE • FAST" : "مستقیم • خصوصی • سریع";
        ToolTipService.SetToolTip(SettingsButton, english ? "Settings" : "تنظیمات");
        ConnectionTitleText.Text = english ? "Direct connection" : "اتصال مستقیم";
        ConnectionSubtitleText.Text = english
            ? "Connect the phone and PC through the phone's Wi-Fi hotspot."
            : "گوشی و رایانه را از طریق هات‌اسپات گوشی به هم وصل کن.";
        CreateGroupButton.Content = english ? "Create group" : "ایجاد گروه";
        JoinGroupButton.Content = english ? "Join group" : "پیوستن به گروه";
        DevicesTitleText.Text = english ? "Paired devices" : "دستگاه‌های جفت‌شده";
        EmptyWifiDevicesText.Text = english
            ? "After pairing, the destination device appears here."
            : "پس از جفت‌سازی، دستگاه مقصد اینجا نمایش داده می‌شود.";
        RefreshDevicesButton.Content = english ? "Search again" : "جست‌وجوی دوباره";
        TransferTitleText.Text = english ? "File transfer" : "انتقال فایل";
        TransferSubtitleText.Text = english
            ? "Direct, encrypted transfers between paired devices."
            : "ارسال مستقیم و رمزنگاری‌شده بین دستگاه‌های جفت‌شده.";
        SendButton.Content = english ? "Choose files and send" : "انتخاب فایل و ارسال";
        CancelTransferButton.Content = english ? "Cancel transfer" : "لغو ارسال";
        SecurityTitleText.Text = english ? "Security and privacy" : "امنیت و حریم خصوصی";
        SecurityDetailsText.Text = english
            ? "The connection uses ephemeral P-256 key exchange, HKDF-SHA-256 key derivation, and AES-256-GCM encryption."
            : "ارتباط با تبادل کلید موقت P-256، مشتق‌سازی HKDF-SHA-256 و رمزنگاری AES-256-GCM محافظت می‌شود.";
        IntegrityDetailsText.Text = english
            ? "Files are committed on the receiver only after full SHA-256 verification."
            : "فایل فقط پس از بررسی کامل SHA-256 در مقصد ثبت می‌شود.";
        InvitationCopyButton.Content = english ? "Copy invitation" : "کپی کد دعوت";
        FooterStatusText.Text = english ? "Direct Wi-Fi transfer" : "انتقال مستقیم Wi-Fi";
        RefreshUpdateIndicator();
        GroupConnectionStatus.Text = english
            ? "The phone must host the Wi-Fi hotspot for transfers."
            : "برای انتقال، گوشی باید نقطه اتصال Wi-Fi را فعال کند.";
        StatusText.Text = english ? "Waiting for a paired device…" : "در انتظار دستگاه جفت‌شده…";
        WifiStatusText.Text = english
            ? "Connect this PC to the phone hotspot."
            : "هات‌اسپات گوشی را روشن کن و لپ‌تاپ را به آن وصل کن.";
        if (!string.IsNullOrWhiteSpace(_currentInvitation))
        {
            GroupQrInstructions.Text = english
                ? "Scan this code in Swift Share on the phone hosting the hotspot."
                : "این کد را با برنامه Swift Share روی گوشی میزبان هات‌اسپات اسکن کن.";
        }
        else
        {
            GroupQrInstructions.Text = english
                ? "Connect this PC to the phone hotspot, then scan the invitation in Swift Share."
                : "لپ‌تاپ را به هات‌اسپات گوشی وصل کن و کد دعوت را با Swift Share اسکن کن.";
        }
    }

    private async void CreateGroup_Click(object sender, RoutedEventArgs e)
    {
        _showGroupInvitation = true;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T("در حال ساخت گروه…", "Creating group…");

        if (!await EnsureWifiServicesStartedAsync())
        {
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

        _showGroupInvitation = false;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال اعتبارسنجی دعوت‌نامه و ایجاد اتصال امن…",
            "Validating invitation and establishing a secure connection…");
        try
        {
            if (!await EnsureWifiServicesStartedAsync())
                throw new InvalidOperationException(AppLocalization.T(
                    "سرویس‌های Wi-Fi راه‌اندازی نشدند. اتصال هات‌اسپات گوشی را بررسی کن.",
                    "Wi-Fi services could not start. Check the phone hotspot connection."));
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
                "کد دعوت معتبر نیست یا کلید امن آن ناقص است.",
                "The invitation is invalid or its security key is incomplete."));

        if (_preferences.WifiDeviceId.Length != 32)
            _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
        _preferences.Save();

        using var client = new TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await client.ConnectAsync(target.Address, target.Port, timeout.Token);
        client.ReceiveTimeout = 20_000;
        client.SendTimeout = 20_000;
        using var networkStream = client.GetStream();
        WifiTransport.WritePeerIdentity(
            networkStream, _preferences.WifiDeviceId, Environment.MachineName, pairingRequest: true);
        using (var secureSession = await Task.Run(() => SecureWifiSession.Establish(
            networkStream, initiator: true, pairingSecret: target.PairingSecret)))
        {
            secureSession.Stream.WriteByte(WifiTransport.PairCommand);
            secureSession.Stream.Flush();
            if (secureSession.Stream.ReadByte() != WifiTransport.PairAcceptedCommand)
                throw new CryptographicException(AppLocalization.T("دستگاه میزبان جفت‌سازی را تأیید نکرد.", "The host did not accept pairing."));
        }

        WifiPairingStore.SavePeer(
            target.DeviceId, target.Name, target.AddressText, target.PairingSecret);
        var existing = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == target.DeviceId);
        if (existing is not null) _wifiDevices.Remove(existing);
        _wifiDevices.Add(target);
        GroupDevicesList.SelectedItem = target;
        GroupConnectionStatus.Text = AppLocalization.T("به دستگاه «", "Paired with ") +
            target.Name + AppLocalization.T("» متصل شدی.", ".");
        WifiStatusText.Text = GroupConnectionStatus.Text;
        AppDiagnostics.Info("Group", "Secure group pairing completed with " + target.DeviceId);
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

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e) =>
        await DiscoverPairedWifiPeersAsync();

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
    }

    private async Task DiscoverPairedWifiPeersAsync(bool updateStatus = true)
    {
        if (_isDiscovering) return;
        _isDiscovering = true;
        try
        {
            AppDiagnostics.Verbose("Wi-Fi", "Starting paired-device discovery.");
            var found = await WifiTransport.DiscoverAsync(
                TimeSpan.FromSeconds(3), _wifiCancellation?.Token ?? CancellationToken.None);
            var trusted = found
                .Where(peer => WifiPairingStore.GetSecret(peer.DeviceId) is not null)
                .ToArray();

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

            if (trusted.Length > 0)
            {
                GroupConnectionStatus.Text = trusted.Length + AppLocalization.T(
                    " دستگاه جفت‌شده آماده انتقال است.",
                    " paired device(s) ready for transfer.");
                if (_pendingWifiFiles.Length > 0 && _sendCancellation is null)
                    _ = SendWifiAsync();
            }
            else if (updateStatus)
            {
                WifiStatusText.Text = AppLocalization.T(
                    "لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR را یک‌بار اسکن کن.",
                    "Connect this PC to the phone hotspot and scan the QR code once.");
            }

            AppDiagnostics.Info("Wi-Fi", $"Discovery completed. Visible={found.Count}; Paired={trusted.Length}");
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
        if (AreWifiServicesReady) return true;
        if (_startingWifiServices) return false;

        _startingWifiServices = true;
        StopWifiReceiving();
        try
        {
            AppDiagnostics.Info("Wi-Fi", "Starting direct Wi-Fi services on the active phone-hotspot route.");
            if (_preferences.WifiDeviceId.Length != 32)
                _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
            _preferences.Save();

            // Never expose the transfer listeners on Ethernet, VPN, loopback, or
            // every available adapter. The selector requires one unambiguous
            // active wireless route with a gateway (the phone hotspot).
            var bindAddress = GetPreferredLocalIpv4Address();
            var sockets = WifiServiceSockets.Start(
                WifiTransport.TcpPort,
                WifiTransport.DiscoveryPort,
                bindAddress);
            _wifiListener = sockets.Listener;
            _wifiDiscoveryServer = sockets.Discovery;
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
                    "سرویس انتقال فقط روی اتصال Wi-Fi هات‌اسپات فعال است.",
                    "Transfer services are bound only to the active phone-hotspot Wi-Fi route.");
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

    private static IPAddress GetPreferredLocalIpv4Address()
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
                    if (candidate.AddressFamily != AddressFamily.InterNetwork ||
                        IPAddress.IsLoopback(candidate))
                        continue;

                    var octets = candidate.GetAddressBytes();
                    if (octets[0] == 0 || octets[0] == 127 || octets[0] >= 224 ||
                        (octets[0] == 169 && octets[1] == 254))
                        continue;

                    var hasGatewayOnSubnet = gateways.Any(gateway =>
                        WifiNetworkAddressSelector.IsInSameSubnet(candidate, entry.IPv4Mask, gateway));

                    candidates.Add(new WifiNetworkAddressCandidate(
                        candidate,
                        hasGatewayOnSubnet,
                        network.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                        network.Id));
                }
            }
            catch (NetworkInformationException)
            {
                // Ignore network interfaces that disappear during enumeration.
            }
        }
        return WifiNetworkAddressSelector.SelectPreferredAddress(candidates);
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            // A Wi-Fi address change invalidates the old bind endpoint and invitation.
            if (AreWifiServicesReady)
                StopWifiReceiving();

            if (!await EnsureWifiServicesStartedAsync())
            {
                GroupQrPanel.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                await ShowWifiConnectionQrAsync();
                WifiStatusText.Text = AppLocalization.T(
                    "اتصال شبکه تغییر کرد؛ سرویس‌ها روی رابط Wi-Fi جدید راه‌اندازی شدند.",
                    "Network changed. Services were rebound to the active Wi-Fi interface.");
                await DiscoverPairedWifiPeersAsync(updateStatus: false);
            }
            catch (Exception error)
            {
                GroupQrPanel.Visibility = Visibility.Collapsed;
                WifiStatusText.Text = AppLocalization.T(
                    "برای ساخت کد دعوت، لپ‌تاپ را به هات‌اسپات گوشی وصل کن. ",
                    "Connect this PC to the phone hotspot to generate an invitation. ") + error.Message;
            }
        });
    }

    private async Task ReceiveWifiLoopAsync(TcpListener listener, CancellationToken token)
    {
        var progress = new ProgressUpdateThrottle(new Progress<double>(value =>
            DispatcherQueue.TryEnqueue(() => TransferProgress.Value = value * 100)));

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

            _activeWifiClient = client;
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 120_000;
                    client.SendTimeout = 120_000;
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

                    using var secureSession = await Task.Run(
                        () => SecureWifiSession.Establish(
                            networkStream, initiator: false, pairingSecret: pairingSecret), token);
                    var command = secureSession.Stream.ReadByte();

                    if (command == WifiTransport.PairCommand)
                    {
                        WifiPairingStore.SavePeer(
                            identity.DeviceId,
                            identity.Name,
                            client.Client.RemoteEndPoint?.ToString() ?? "",
                            pairingSecret);
                        secureSession.Stream.WriteByte(WifiTransport.PairAcceptedCommand);
                        secureSession.Stream.Flush();

                        if (identity.PairingRequest || !isPaired)
                        {
                            _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);
                            DispatcherQueue.TryEnqueue(async () => await ShowWifiConnectionQrAsync());
                        }

                        DispatcherQueue.TryEnqueue(() =>
                        {
                            GroupConnectionStatus.Text = AppLocalization.T("دستگاه «", "Paired with ") +
                                identity.Name + AppLocalization.T("»؛ انتقال دوطرفه فعال است.", ". Two-way transfer is ready.");
                            StatusText.Text = AppLocalization.T("جفت‌سازی امن کامل شد.", "Secure pairing completed.");
                        });
                        _ = DiscoverPairedWifiPeersAsync();
                        continue;
                    }

                    if (!isPaired || command != WifiTransport.TransferCommand)
                        throw new CryptographicException(AppLocalization.T("درخواست از دستگاه جفت‌شده معتبر نیست.", "The incoming request is not from a paired device."));

                    var approved = await ConfirmIncomingTransferAsync(identity.Name);
                    if (!approved)
                    {
                        DispatcherQueue.TryEnqueue(() =>
                            WifiStatusText.Text = AppLocalization.T("درخواست دریافت رد شد.", "Incoming transfer declined."));
                        continue;
                    }

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        WifiStatusText.Text = AppLocalization.T(
                            "در حال دریافت و بررسی فایل رمزنگاری‌شده…",
                            "Receiving and verifying the encrypted file…");
                        TransferProgress.Value = 0;
                    });

                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(
                            secureSession.Stream, progress, token, _preferences.SaveFolder), token);
                    AppDiagnostics.Info("Wi-Fi", "Incoming encrypted file transfer completed and verified.");
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        WifiStatusText.Text = AppLocalization.T("فایل دریافت و تأیید شد: ", "File received and verified: ") +
                            Path.GetFileName(path);
                        StatusText.Text = AppLocalization.T("دریافت کامل شد.", "Receive completed.");
                        TransferProgress.Value = 100;
                    });
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    AppDiagnostics.Error("Wi-Fi", "Incoming file transfer failed.", error);
                    DispatcherQueue.TryEnqueue(() =>
                        WifiStatusText.Text = AppLocalization.T("دریافت ناموفق بود: ", "Receive failed: ") + error.Message);
                }
                finally
                {
                    _activeWifiClient = null;
                }
            }
        }
    }

    private async Task<bool> ConfirmIncomingTransferAsync(string deviceName)
    {
        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("درخواست دریافت", "Incoming transfer"),
            Content = AppLocalization.T("دستگاه «", "Device “") + deviceName +
                AppLocalization.T("» می‌خواهد فایلی ارسال کند. دریافت را تأیید می‌کنی؟", "” wants to send a file. Accept it?"),
            PrimaryButtonText = AppLocalization.T("دریافت", "Accept"),
            CloseButtonText = AppLocalization.T("رد", "Decline"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void StopWifiReceiving()
    {
        var cancellation = _wifiCancellation;
        _wifiCancellation = null;
        try { cancellation?.Cancel(); } catch { }
        try { _activeWifiClient?.Close(); } catch { }
        _activeWifiClient = null;
        try { _wifiListener?.Stop(); } catch { }
        _wifiListener = null;
        try { _wifiDiscoveryServer?.Dispose(); } catch { }
        _wifiDiscoveryServer = null;
        cancellation?.Dispose();

        if (_wifiInvitationSecret is { } secret)
            CryptographicOperations.ZeroMemory(secret);
        _wifiInvitationSecret = null;
        _currentInvitation = "";
    }

    private async void Send_Click(object sender, RoutedEventArgs e) =>
        await SendWifiAsync();

    private async Task SendWifiAsync()
    {
        var target = GroupDevicesList.SelectedItem as WifiPeer
            ?? (_wifiDevices.Count == 1 ? _wifiDevices[0] : null);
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
        if (target is null)
        {
            _pendingWifiFiles = files;
            GroupConnectionStatus.Text = AppLocalization.T(
                "فایل‌ها در صف هستند؛ ابتدا گوشی را جفت کن.",
                "Files are queued. Pair the phone first.");
            StatusText.Text = AppLocalization.T(
                "فایل‌ها پس از پیدا شدن مقصد ارسال می‌شوند.",
                "Files will be sent when a destination is available.");
            return;
        }

        if (_sendCancellation is not null) return;
        _sendCancellation = new CancellationTokenSource();
        var token = _sendCancellation.Token;
        CancelTransferButton.Visibility = Visibility.Visible;
        SendButton.IsEnabled = false;
        TransferProgress.Value = 0;

        var progress = new ProgressUpdateThrottle(new Progress<double>(value =>
            DispatcherQueue.TryEnqueue(() => TransferProgress.Value = value * 100)));
        var transferSucceeded = false;

        try
        {
            for (var index = 0; index < files.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                var filePath = files[index];
                WifiStatusText.Text = AppLocalization.T(
                    $"در حال ارسال فایل {index + 1} از {files.Length}: {Path.GetFileName(filePath)}",
                    $"Sending file {index + 1} of {files.Length}: {Path.GetFileName(filePath)}");
                StatusText.Text = AppLocalization.T("در حال اتصال به ", "Connecting to ") + target.Name + "…";
                TransferProgress.Value = 0;

                using var client = new TcpClient();
                _activeSendWifiClient = client;
                try
                {
                    using var connectionTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    connectionTimeout.CancelAfter(TimeSpan.FromSeconds(20));
                    await client.ConnectAsync(target.Address, target.Port, connectionTimeout.Token);
                    token.ThrowIfCancellationRequested();
                    client.ReceiveTimeout = 120_000;
                    client.SendTimeout = 120_000;
                    using var networkStream = client.GetStream();
                    var pairingSecret = WifiPairingStore.GetSecret(target.DeviceId)
                        ?? throw new CryptographicException(AppLocalization.T("این دستگاه دیگر جفت‌شده نیست.", "This device is no longer paired."));
                    WifiTransport.WritePeerIdentity(
                        networkStream, _preferences.WifiDeviceId, Environment.MachineName);
                    using var secureSession = await Task.Run(
                        () => SecureWifiSession.Establish(
                            networkStream, initiator: true, pairingSecret: pairingSecret), token);
                    secureSession.Stream.WriteByte(WifiTransport.TransferCommand);
                    secureSession.Stream.Flush();
                    await Task.Run(
                        () => TransferProtocol.SendFileAsync(
                            secureSession.Stream, filePath, progress, token), token);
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
            TransferProgress.Value = 100;
            transferSucceeded = true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            SetSendCancelledStatus();
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            SetSendCancelledStatus();
        }
        catch (Exception error)
        {
            WifiStatusText.Text = AppLocalization.T("ارسال ناموفق بود: ", "Send failed: ") + error.Message;
            await ShowMessageAsync(error.Message, AppLocalization.T("خطای انتقال", "Transfer error"));
        }
        finally
        {
            if (transferSucceeded) _pendingWifiFiles = Array.Empty<string>();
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

    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        var language = new ComboBox { Width = 260 };
        language.Items.Add("فارسی");
        language.Items.Add("English");
        language.SelectedIndex = _preferences.Language == "en" ? 1 : 0;

        var saveFolder = new TextBox { Text = _preferences.SaveFolder, Width = 360 };
        var autoUpdates = new CheckBox
        {
            Content = AppLocalization.T("بررسی خودکار بروزرسانی", "Check for updates automatically"),
            IsChecked = _preferences.AutoCheckUpdates
        };
        var diagnostics = new CheckBox
        {
            Content = AppLocalization.T("ثبت گزارش عیب‌یابی", "Enable diagnostics"),
            IsChecked = _preferences.DiagnosticsEnabled
        };
        var level = new ComboBox { Width = 260 };
        level.Items.Add("VERBOSE");
        level.Items.Add("INFO");
        level.Items.Add("WARNING");
        level.Items.Add("ERROR");
        level.SelectedIndex = _preferences.DiagnosticsLevel switch
        {
            "VERBOSE" => 0,
            "WARNING" => 2,
            "ERROR" => 3,
            _ => 1
        };

        var logs = new TextBox
        {
            Text = AppDiagnostics.ReadRecent(80),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            Height = 150,
            MinWidth = 360,
            IsSpellCheckEnabled = false
        };
        var export = new Button
        {
            Content = AppLocalization.T("خروجی گزارش متنی", "Export text report"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        export.Click += async (_, _) => await ExportDiagnosticsAsync();

        var panel = new StackPanel { Spacing = 10, MinWidth = 360 };
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("زبان", "Language") });
        panel.Children.Add(language);
        panel.Children.Add(autoUpdates);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("پوشه ذخیره فایل‌ها", "File save folder") });
        panel.Children.Add(saveFolder);
        panel.Children.Add(diagnostics);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("سطح گزارش", "Diagnostic level") });
        panel.Children.Add(level);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("گزارش‌های اخیر", "Recent diagnostics"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(logs);
        panel.Children.Add(export);

        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("تنظیمات Swift Share", "Swift Share settings"),
            Content = new ScrollViewer { Content = panel, MaxHeight = 560 },
            PrimaryButtonText = AppLocalization.T("ذخیره", "Save"),
            CloseButtonText = AppLocalization.T("بستن", "Close"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _preferences.Language = language.SelectedIndex == 1 ? "en" : "fa";
        _preferences.AutoCheckUpdates = autoUpdates.IsChecked == true;
        _preferences.DiagnosticsEnabled = diagnostics.IsChecked == true;
        _preferences.DiagnosticsLevel = level.SelectedItem?.ToString() ?? "INFO";
        if (!string.IsNullOrWhiteSpace(saveFolder.Text))
            _preferences.SaveFolder = saveFolder.Text.Trim();
        Directory.CreateDirectory(_preferences.SaveFolder);
        _preferences.Save();
        AppDiagnostics.Configure(_preferences.DiagnosticsEnabled, _preferences.DiagnosticsLevel);
        AppLocalization.Apply(_preferences.Language);
        ApplyLanguageToUi();
        StatusText.Text = AppLocalization.T("تنظیمات ذخیره شد.", "Settings saved.");
    }

    private async Task ExportDiagnosticsAsync()
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = "Swift-Share-diagnostics.txt"
        };
        picker.FileTypeChoices.Add(
            AppLocalization.T("گزارش متنی", "Text report"),
            new List<string> { ".txt" });
        WinRT.Interop.InitializeWithWindow.Initialize(
            picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;
        AppDiagnostics.Export(file.Path);
        StatusText.Text = AppLocalization.T("گزارش عیب‌یابی ذخیره شد.", "Diagnostic report saved.");
    }

    private void RefreshUpdateIndicator(bool busy = false)
    {
        var english = AppLocalization.CurrentLanguage == "en";
        var update = _availableUpdate;
        UpdateIndicatorGlyph.Text = busy ? "…" : update is null ? "↻" : "";
        UpdateIndicatorGlyph.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            Microsoft.UI.ColorHelper.FromArgb(255, 169, 190, 212));
        UpdateIndicatorDot.Opacity = update is null ? 0 : 1;
        if (update is null)
        {
            UpdateIndicatorHalo.Opacity = 0;
            _updateBlinkTimer.Stop();
            _updateBlinkPhase = false;
        }
        else
        {
            _updateBlinkTimer.Start();
            UpdateIndicatorHalo.Opacity = 0.42;
        }

        ToolTipService.SetToolTip(
            UpdateIndicatorButton,
            busy
                ? (english ? "Checking or installing update…" : "در حال بررسی یا نصب به‌روزرسانی…")
                : update is null
                    ? (english ? "Check for updates" : "بررسی به‌روزرسانی")
                    : (english ? "Update available: " : "نسخه جدید موجود است: ") + update.Version);
    }

    private async void UpdateIndicator_Click(object sender, RoutedEventArgs e) =>
        await CheckUpdatesAsync(showPrompt: true);

    private async Task CheckUpdatesAsync(bool showPrompt)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        UpdateIndicatorButton.IsEnabled = false;
        RefreshUpdateIndicator(busy: true);
        try
        {
            if (_availableUpdate is null)
            {
                var update = await UpdateManager.CheckForUpdateAsync(
                    UpdateManager.CurrentVersion, UpdateManager.IsInstalled);
                _preferences.LastUpdateCheckUtc = DateTime.UtcNow;
                _preferences.UpdateAvailable = update is not null;
                _preferences.Save();
                _availableUpdate = update;
            }

            _updateAvailable = _availableUpdate is not null;
            if (_availableUpdate is null)
            {
                RefreshUpdateIndicator();
                if (showPrompt)
                    await ShowMessageAsync(
                        AppLocalization.T("برنامه به‌روز است · نسخه ", "App is up to date · version ") +
                        UpdateManager.CurrentVersion,
                        AppLocalization.T("به‌روزرسانی", "Updates"));
                return;
            }

            RefreshUpdateIndicator();
            if (showPrompt)
                await ShowUpdatePromptAsync(_availableUpdate);
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update check failed.", error);
            RefreshUpdateIndicator();
            if (showPrompt)
                await ShowMessageAsync(error.Message, AppLocalization.T("خطای به‌روزرسانی", "Update error"));
        }
        finally
        {
            _updateBusy = false;
            UpdateIndicatorButton.IsEnabled = true;
            RefreshUpdateIndicator();
        }
    }

    private async Task ShowUpdatePromptAsync(AppUpdate update)
    {
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("نسخه فعلی: ", "Installed version: ") +
                UpdateManager.CurrentVersion + "    " +
                AppLocalization.T("نسخه جدید: ", "New version: ") + update.Version,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("تغییرات این نسخه", "What's changed"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        content.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(update.Notes)
                ? AppLocalization.T("یادداشت تغییری ثبت نشده است.", "No release notes were provided.")
                : update.Notes,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            MaxHeight = 260
        });
        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("نسخه جدید Swift Share", "Swift Share update"),
            Content = new ScrollViewer { Content = content, MaxHeight = 360 },
            PrimaryButtonText = AppLocalization.T("دانلود و نصب", "Download and install"),
            CloseButtonText = AppLocalization.T("بعداً", "Later"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _updateBusy = true;
        UpdateIndicatorButton.IsEnabled = false;
        RefreshUpdateIndicator(busy: true);
        try
        {
            var progress = new Progress<double>(value =>
                DispatcherQueue.TryEnqueue(() =>
                    ToolTipService.SetToolTip(
                        UpdateIndicatorButton,
                        AppLocalization.T("در حال دریافت: ", "Downloading: ") +
                        (value * 100).ToString("0") + "%")));
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(update, installer, progress);
            UpdateManager.LaunchWindowsInstallerUpdater(installer);
            Application.Current.Exit();
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update installation failed.", error);
            _availableUpdate = null;
            _preferences.UpdateAvailable = false;
            _preferences.Save();
            await ShowMessageAsync(
                AppLocalization.T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message,
                AppLocalization.T("خطای بروزرسانی", "Update error"));
        }
        finally
        {
            _updateBusy = false;
            UpdateIndicatorButton.IsEnabled = true;
            RefreshUpdateIndicator();
        }
    }
}
