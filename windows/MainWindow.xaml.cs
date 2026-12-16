using Microsoft.Win32;
using QRCoder;
using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SwiftShare;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<WifiPeer> _wifiDevices = new();
    private string[] _pendingWifiFiles = Array.Empty<string>();
    private readonly AppPreferences _preferences = AppPreferences.Load();
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeWifiClient;
    private CancellationTokenSource? _wifiCancellation;
    private Task? _wifiAcceptTask;
    private Task? _wifiDiscoveryTask;
    private LocalSendHttpServer? _localSendServer;
    private LocalSendDiscoveryService? _localSendDiscovery;
    private LocalSendDeviceInfo? _localSendInfo;
    private byte[]? _wifiInvitationSecret;
    private string _wifiQrAddress = "";
    private bool _showGroupInvitation;
    private CancellationTokenSource? _sendCancellation;
    private volatile TcpClient? _activeSendWifiClient;
    private AppUpdate? _availableUpdate;
    private bool _updateBusy;
    private bool _updateIndicatorBlinking;
    private string _updateStatus = "";
    private string _updateButtonText = "";
    private SettingsWindow? _settingsWindow;
    private UpdateWindow? _updateWindow;
    private readonly DispatcherTimer _updateTimer = new()
    {
        Interval = TimeSpan.FromHours(6)
    };
    private readonly DispatcherTimer _wifiDiscoveryTimer = new()
    {
        Interval = TimeSpan.FromSeconds(20)
    };

    public MainWindow()
    {
        InitializeComponent();
        StateChanged += (_, _) => RefreshWindowCaptionControls();
        RefreshWindowCaptionControls();
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
        FlowDirection = _preferences.Language == "fa"
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
        WifiDevicesList.ItemsSource = _wifiDevices;
        GroupDevicesList.ItemsSource = _wifiDevices;
        _updateStatus = AppLocalization.T("نسخه فعلی: ", "Current version: ") + UpdateManager.CurrentVersion;
        _updateButtonText = AppLocalization.T("بررسی به‌روزرسانی", "Check for updates");
        Loaded += async (_, _) =>
        {
            RefreshUpdateIndicator();
            AnimateEntrance(TransferStatusCard, 0);
            AnimateEntrance(GroupHomeCard, 90);
            AnimateEntrance(MainContentCard, 75);
            AnimateEntrance(MainActionsBar, 140);
            AppDiagnostics.Info("Startup", $"Main window ready. Version={UpdateManager.CurrentVersion}; Transport={_preferences.PreferredTransport}; OS={Environment.OSVersion.Version}");
            _wifiDiscoveryTimer.Tick += async (_, _) =>
            {
                if (_sendCancellation is null && _wifiListener is not null)
                    await DiscoverPairedWifiPeersAsync(updateStatus: false);
            };
            _wifiDiscoveryTimer.Start();
            await EnsureWifiServicesStartedAsync();
            if (_preferences.AutoCheckUpdates &&
                (_preferences.UpdateAvailable ||
                 DateTime.UtcNow - _preferences.LastUpdateCheckUtc >= TimeSpan.FromHours(6)))
            {
                await CheckUpdatesAsync(showPrompt: false);
            }
            _updateTimer.Tick += async (_, _) =>
            {
                if (_preferences.AutoCheckUpdates &&
                    !_updateBusy &&
                    DateTime.UtcNow - _preferences.LastUpdateCheckUtc >= TimeSpan.FromHours(6))
                {
                    await CheckUpdatesAsync(showPrompt: false);
                }
            };
            _updateTimer.Start();
        };
        Closed += (_, _) =>
        {
            NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            _updateTimer.Stop();
            _wifiDiscoveryTimer.Stop();
            CancelActiveSend();
            StopWifiReceiving();
        };
    }


    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) =>
        this.WindowState = System.Windows.WindowState.Minimized;

    private void MaximizeWindow_Click(object sender, RoutedEventArgs e)
    {
        this.WindowState = this.WindowState == System.Windows.WindowState.Maximized
            ? System.Windows.WindowState.Normal
            : System.Windows.WindowState.Maximized;
        RefreshWindowCaptionControls();
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    private void RefreshWindowCaptionControls()
    {
        if (WindowMaximizeButton is null) return;
        var isMaximized = this.WindowState == System.Windows.WindowState.Maximized;
        WindowMaximizeButton.Content = isMaximized ? "❐" : "□";
        WindowMaximizeButton.ToolTip = AppLocalization.T(
            isMaximized ? "بازگردانی" : "بزرگ‌نمایی",
            isMaximized ? "Restore" : "Maximize");
    }

    private async void CreateGroup_Click(object sender, RoutedEventArgs e)
    {
        _showGroupInvitation = true;
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال ساخت گروه…",
            "Creating group…");

        // Never show a valid-looking QR invitation unless both receive and
        // discovery sockets are bound and running.
        if (!await EnsureWifiServicesStartedAsync())
        {
            GroupConnectionStatus.Text = WifiStatusText.Text;
            GroupQrPanel.Visibility = Visibility.Collapsed;
            GroupActionsPanel.Visibility = Visibility.Visible;
            TransferStatusCard.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            ShowWifiConnectionQr();
            GroupActionsPanel.Visibility = Visibility.Collapsed;
            TransferStatusCard.Visibility = Visibility.Collapsed;
            GroupConnectionStatus.Text = AppLocalization.T(
                "گروه آماده است؛ کد را با برنامهٔ Swift Share روی گوشیِ میزبان هات‌اسپات اسکن کنید.",
                "Group ready. Scan this code in Swift Share on the phone hosting the hotspot.");
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not create the group invitation.", error);
            GroupQrPanel.Visibility = Visibility.Collapsed;
            GroupActionsPanel.Visibility = Visibility.Visible;
            TransferStatusCard.Visibility = Visibility.Visible;
            GroupConnectionStatus.Text = AppLocalization.T(
                "هات‌اسپات گوشی را روشن کنید و لپ‌تاپ را به آن وصل کنید؛ پس از اتصال، کد QR نمایش داده می‌شود.",
                "Turn on your phone's hotspot and connect this PC to it; the QR code will appear once the connection is ready.");
        }
    }

    private async void JoinGroup_Click(object sender, RoutedEventArgs e)
    {
        _showGroupInvitation = false;
        var invitation = PromptForGroupInvitation();
        if (string.IsNullOrWhiteSpace(invitation)) return;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال اعتبارسنجی دعوت‌نامه و برقراری اتصال امن…",
            "Validating the invitation and establishing a secure connection…");
        try
        {
            if (!await EnsureWifiServicesStartedAsync())
                throw new InvalidOperationException(AppLocalization.T(
                    "سرویس‌های Wi-Fi راه‌اندازی نشدند؛ ابتدا اتصال هات‌اسپات گوشی را بررسی کنید.",
                    "Wi-Fi services could not start. Check the phone hotspot connection and try again."));

            await JoinWifiInvitationAsync(invitation);
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Group", "Could not join the group.", error);
            GroupConnectionStatus.Text = AppLocalization.T("پیوستن به گروه ناموفق بود: ", "Could not join the group: ") + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void GroupSend_Click(object sender, RoutedEventArgs e) => await SendWifiAsync();

    private void GroupDevicesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        GroupSendButton.IsEnabled = GroupDevicesList.SelectedItem is WifiPeer;
    }


    private string? PromptForGroupInvitation()
    {
        var dialog = new Window
        {
            Title = AppLocalization.T("پیوستن به گروه", "Join group"),
            Owner = this,
            Width = 560,
            Height = 310,
            MinWidth = 440,
            MinHeight = 260,
            ResizeMode = ResizeMode.CanResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("AppBackgroundBrush"),
            Foreground = (Brush)FindResource("AppPrimaryTextBrush"),
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI")
        };
        var grid = new Grid { Margin = new Thickness(20) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var description = new TextBlock
        {
            Text = AppLocalization.T(
                "کد دعوتی را که دستگاه میزبان از صفحهٔ ایجاد گروه کپی کرده است، اینجا وارد کنید. ابتدا به هات‌اسپات میزبان وصل شوید.",
                "Paste the invitation copied from the host's Create group screen. Connect to the host hotspot first."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
            Foreground = (Brush)FindResource("AppMutedBrush")
        };
        Grid.SetRow(description, 0);
        var input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontSize = 12,
            Padding = new Thickness(10),
            MinHeight = 100
        };
        Grid.SetRow(input, 1);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var join = new Button
        {
            Content = AppLocalization.T("اتصال", "Join"),
            Style = (Style)FindResource("PrimaryButton"),
            MinWidth = 110,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var cancel = new Button
        {
            Content = AppLocalization.T("انصراف", "Cancel"),
            Style = (Style)FindResource("SecondaryButton"),
            MinWidth = 100
        };
        join.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult = true;
        };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        buttons.Children.Add(cancel);
        buttons.Children.Add(join);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(description);
        grid.Children.Add(input);
        grid.Children.Add(buttons);
        dialog.Content = grid;
        dialog.Loaded += (_, _) => input.Focus();
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private async Task JoinWifiInvitationAsync(string payload)
    {
        if (!WifiTransport.TryParseConnectionInvitation(payload, out var target) ||
            target is null || target.PairingSecret is null)
            throw new InvalidDataException("کد دعوت گروه معتبر نیست یا کلید امن آن ناقص است.");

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
                throw new CryptographicException("دستگاه میزبان جفت‌سازی گروه را تأیید نکرد.");
        }

        WifiPairingStore.SavePeer(
            target.DeviceId, target.Name, target.AddressText, target.PairingSecret);
        var paired = target;
        var existing = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == paired.DeviceId);
        if (existing is not null) _wifiDevices.Remove(existing);
        _wifiDevices.Add(paired);
        GroupDevicesList.SelectedItem = paired;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupDevicesPanel.Visibility = Visibility.Visible;
        GroupSendButton.Visibility = Visibility.Visible;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupDevicesPanel.Visibility = Visibility.Visible;
        GroupConnectionStatus.Text = AppLocalization.T("به گروه «", "Joined group with ") +
            paired.Name + AppLocalization.T(" متصل شدید؛ ارسال و دریافت دوطرفه فعال است.",
                ". Two-way file sending and receiving are now enabled.");
        WifiStatusText.Text = GroupConnectionStatus.Text;
        AppDiagnostics.Info("Group", "Secure group pairing completed with " + paired.DeviceId);
    }



    private void WifiSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateSendButtonState();
    }

    private void UpdateSendButtonState()
    {
        // Wi-Fi sends may be queued before the paired target appears.
        SendButton.IsEnabled = _sendCancellation is null;
    }





    private async void Send_Click(object sender, RoutedEventArgs e) => await SendWifiAsync();

    private CancellationToken BeginSendOperation()
    {
        if (_sendCancellation is not null)
            throw new InvalidOperationException("A send operation is already active.");

        _sendCancellation = new CancellationTokenSource();
        CancelTransferButton.Visibility = Visibility.Visible;
        CancelTransferButton.IsEnabled = true;
        SendButton.IsEnabled = false;
        return _sendCancellation.Token;
    }

    private void CancelActiveSend()
    {
        _sendCancellation?.Cancel();
        try { _activeSendWifiClient?.Close(); } catch { }
    }

    private void CancelTransfer_Click(object sender, RoutedEventArgs e)
    {
        if (_sendCancellation is null) return;
        CancelActiveSend();
        CancelTransferButton.IsEnabled = false;
        var message = AppLocalization.T(
            "در حال لغو ارسال…",
            "Cancelling send…");
        StatusText.Text = message;
        WifiStatusText.Text = message;
    }

    private void FinishSendOperation()
    {
        var cancellation = _sendCancellation;
        _sendCancellation = null;
        cancellation?.Dispose();
        _activeSendWifiClient = null;
        CancelTransferButton.IsEnabled = true;
        CancelTransferButton.Visibility = Visibility.Collapsed;
        UpdateSendButtonState();
    }

    private void SetSendCancelledStatus()
    {
        var message = AppLocalization.T(
            "ارسال لغو شد؛ ممکن است فایل جاری درست پیش از لغو در مقصد کامل شده باشد.",
            "Sending was cancelled. The current file may still have been saved if the receiver completed it just before cancellation.");
        StatusText.Text = message;
        WifiStatusText.Text = message;
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_preferences, UpdateManager.CurrentVersion)
        {
            Owner = this
        };
        _settingsWindow = dialog;
        dialog.SetUpdateState(_updateStatus, _updateButtonText, _updateBusy);
        dialog.CheckUpdatesRequested += async (_, _) => await CheckUpdatesAsync(showPrompt: true);

        try
        {
            if (dialog.ShowDialog() != true) return;
            AppLocalization.Apply(_preferences.Language);
            StatusText.Text = AppLocalization.T("تنظیمات ذخیره شد.", "Settings saved.");
        }
        finally
        {
            if (ReferenceEquals(_settingsWindow, dialog))
                _settingsWindow = null;
        }
    }

    private async Task DiscoverPairedWifiPeersAsync(bool updateStatus = true)
    {
        AppDiagnostics.Verbose("Wi-Fi", "Starting paired-device discovery.");
        var found = await WifiTransport.DiscoverAsync(TimeSpan.FromSeconds(3), CancellationToken.None);
        var trusted = found.Where(peer => WifiPairingStore.GetSecret(peer.DeviceId) is not null).ToArray();
        var localSendPeers = _localSendDiscovery?.Devices.Select(peer =>
            new WifiPeer(peer.Name, peer.Address, peer.Port, "localsend:" + peer.Fingerprint)).ToArray()
            ?? Array.Empty<WifiPeer>();
        var visiblePeers = trusted.Concat(localSendPeers)
            .GroupBy(peer => peer.DeviceId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First()).ToArray();
        AppDiagnostics.Info("Wi-Fi", $"Discovery completed. Paired={trusted.Length}; LocalSend={localSendPeers.Length}");
        var selectedIdBeforeRefresh = (GroupDevicesList.SelectedItem as WifiPeer)?.DeviceId;
        _wifiDevices.Clear();
        foreach (var peer in visiblePeers) _wifiDevices.Add(peer);
        EmptyWifiDevicesText.Visibility = visiblePeers.Length == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        var selectedPeer = _wifiDevices.FirstOrDefault(peer =>
                string.Equals(peer.DeviceId, selectedIdBeforeRefresh, StringComparison.OrdinalIgnoreCase))
            ?? _wifiDevices.FirstOrDefault();
        GroupDevicesList.SelectedItem = selectedPeer;

        var invitationIsVisible = _showGroupInvitation &&
            GroupQrPanel.Visibility == Visibility.Visible;
        GroupSendButton.Visibility = visiblePeers.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        GroupDevicesPanel.Visibility = visiblePeers.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        GroupActionsPanel.Visibility = visiblePeers.Length > 0 || invitationIsVisible
            ? Visibility.Collapsed
            : Visibility.Visible;
        if (visiblePeers.Length > 0)
        {
            _showGroupInvitation = false;
            GroupQrPanel.Visibility = Visibility.Collapsed;
            TransferStatusCard.Visibility = Visibility.Visible;
            GroupConnectionStatus.Text = AppLocalization.T(
                "دستگاه‌های نزدیک آماده انتقال هستند.",
                "Nearby devices are ready for file transfer.");
        }
        else
        {
            TransferStatusCard.Visibility = invitationIsVisible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
        if (updateStatus)
        {
            WifiStatusText.Text = visiblePeers.Length == 0
                ? AppLocalization.T(
                    "برای کشف خودکار، هر دو دستگاه را به یک شبکه Wi-Fi وصل کن؛ می‌توانی همچنان از QR گروه Swift Share هم استفاده کنی.",
                    "Connect both devices to the same Wi-Fi network for automatic discovery. The Swift Share group QR is still available.")
                : localSendPeers.Length > 0
                    ? AppLocalization.T("دستگاه LocalSend در شبکه پیدا شد؛ آن را برای ارسال انتخاب کن.", "LocalSend device found. Select it to send files.")
                    : trusted.Length + AppLocalization.T(" دستگاه جفت‌شده Swift Share آماده ارسال است.", " paired Swift Share device(s) ready to send.");
        }
        UpdateSendButtonState();
    }

    private void AddLocalSendPeer(LocalSendDiscoveredDevice device)
    {
        if (!IsLoaded) return;
        var id = "localsend:" + device.Fingerprint;
        var existing = _wifiDevices.FirstOrDefault(peer =>
            peer.DeviceId.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) _wifiDevices.Remove(existing);
        _wifiDevices.Add(new WifiPeer(device.Name, device.Address, device.Port, id));
        EmptyWifiDevicesText.Visibility = Visibility.Collapsed;
        GroupSendButton.Visibility = Visibility.Visible;
        GroupDevicesPanel.Visibility = Visibility.Visible;
        GroupActionsPanel.Visibility = Visibility.Collapsed;
        GroupQrPanel.Visibility = Visibility.Collapsed;
        TransferStatusCard.Visibility = Visibility.Visible;
        GroupConnectionStatus.Text = AppLocalization.T("دستگاه LocalSend پیدا شد: ", "LocalSend device found: ") + device.Name;
        if (GroupDevicesList.SelectedItem is not WifiPeer)
            GroupDevicesList.SelectedItem = _wifiDevices.LastOrDefault();
        UpdateSendButtonState();
    }
    private async Task SendWifiAsync()
    {
        var target = GroupDevicesList.SelectedItem as WifiPeer
            ?? WifiDevicesList.SelectedItem as WifiPeer
            ?? (_wifiDevices.Count == 1 ? _wifiDevices[0] : null);
        string[] files;

        if (_pendingWifiFiles.Length > 0)
        {
            files = _pendingWifiFiles;
        }
        else
        {
            var dialog = new OpenFileDialog
            {
                Title = AppLocalization.T("انتخاب یک یا چند فایل برای ارسال از طریق Wi-Fi", "Choose one or more files to send over Wi-Fi"),
                Filter = string.Join("|", new[]
                {
                    AppLocalization.T("همه فایل‌ها", "All files"),
                    "*.*",
                    AppLocalization.T("فایل‌های C/C++", "C/C++ source files"),
                    "*.c;*.cc;*.cpp;*.cxx;*.h;*.hh;*.hpp;*.hxx;*.inl;*.ipp",
                    AppLocalization.T("فایل‌های Python", "Python source files"),
                    "*.py;*.pyw;*.pyi;*.ipynb;*.pyx;*.pxd;*.pxi"
                }),
                FilterIndex = 1,
                CheckFileExists = true,
                Multiselect = true
            };
            if (dialog.ShowDialog(this) != true) return;

            files = dialog.FileNames;
            if (target is null)
            {
                _pendingWifiFiles = files;
                WifiStatusText.Text = AppLocalization.T(
                    "فایل‌ها در صف هستند؛ لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR بالا را با گوشی اسکن کن. دستگاه به‌صورت خودکار ظاهر می‌شود.",
                    "Files are queued. Connect the laptop to the phone hotspot and scan the QR above. The paired device will appear automatically.");
                StatusText.Text = AppLocalization.T("فایل‌ها تا انتخاب دستگاه مقصد در صف می‌مانند.", "Files will stay queued until a destination is selected.");
                return;
            }
        }

        if (target is null)
        {
            WifiStatusText.Text = AppLocalization.T(
                "برای ارسال Wi-Fi، لپ‌تاپ را به هات‌اسپات گوشی وصل کن و جفت‌سازی QR را کامل کن؛ دستگاه جفت‌شده خودکار پیدا می‌شود.",
                "To send over Wi-Fi, connect the laptop to the phone hotspot and complete QR pairing; the paired device is discovered automatically.");
            return;
        }

        var token = BeginSendOperation();
        var transferSucceeded = false;
        TransferProgress.Value = 0;
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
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
                if (target.DeviceId.StartsWith("localsend:", StringComparison.OrdinalIgnoreCase))
                {
                    var fingerprint = target.DeviceId["localsend:".Length..];
                    var localPeer = _localSendDiscovery?.Devices.FirstOrDefault(peer =>
                        peer.Fingerprint.Equals(fingerprint, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException("The LocalSend device is no longer available.");
                    var localInfo = _localSendInfo
                        ?? throw new InvalidOperationException("LocalSend is not ready on this computer.");
                    await LocalSendTransferClient.SendFileAsync(
                        localPeer, localInfo, filePath, progress, token);
                    AppDiagnostics.Info("LocalSend", "Outgoing file was accepted and verified by " + target.Name);
                    WifiStatusText.Text = AppLocalization.T("فایل با LocalSend ارسال شد: ", "File sent with LocalSend: ")
                        + Path.GetFileName(filePath);
                    continue;
                }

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
                        ?? throw new CryptographicException("این دستگاه جفت‌شده نیست؛ ابتدا QR را اسکن کنید.");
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

            var summary = AppLocalization.T(
                files.Length == 1
                    ? "فایل با Wi-Fi ارسال شد و مقصد صحت آن را تأیید کرد."
                    : $"{files.Length} فایل با Wi-Fi ارسال شد و مقصد صحت همه را تأیید کرد.",
                files.Length == 1
                    ? "File sent over Wi-Fi and verified by the receiver."
                    : $"{files.Length} files sent over Wi-Fi and verified by the receiver.");
            WifiStatusText.Text = summary;
            StatusText.Text = AppLocalization.T("ارسال Wi-Fi کامل شد: ", "Wi-Fi transfer completed: ")
                + files.Length + AppLocalization.T(" فایل", " file(s)");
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
            WifiStatusText.Text = AppLocalization.T("ارسال Wi-Fi ناموفق بود: ", "Wi-Fi send failed: ") + error.Message;
            MessageBox.Show(this, error.Message, AppLocalization.T("ارسال Wi-Fi", "Wi-Fi send"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (transferSucceeded) _pendingWifiFiles = Array.Empty<string>();
            FinishSendOperation();
        }
    }

    private void ShowWifiConnectionQr()
    {
        var address = GetPreferredLocalIpv4Address();
        _wifiInvitationSecret ??= RandomNumberGenerator.GetBytes(32);
        var payload = WifiTransport.CreateConnectionInvitation(
            Environment.MachineName, _preferences.WifiDeviceId, address, _wifiInvitationSecret);

        var pngBytes = WifiInvitationQr.CreatePng(payload);
        var bitmap = new BitmapImage();
        using (var stream = new MemoryStream(pngBytes))
        {
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
            bitmap.DecodePixelWidth = 1024;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
        }
        bitmap.Freeze();

        WifiQrImage.Source = bitmap;
        GroupQrImage.Source = bitmap;
        GroupQrPanel.Visibility = _showGroupInvitation ? Visibility.Visible : Visibility.Collapsed;
        GroupQrAddress.Text = AppLocalization.T("نشانی میزبان: ", "Host address: ") + address;
        GroupQrInstructions.Text = AppLocalization.T(
            "کد را با برنامهٔ Swift Share روی گوشی‌ای که هات‌اسپات را ساخته اسکن کنید.",
            "Scan this code in Swift Share on the phone hosting the hotspot.");
        _wifiQrAddress = address.ToString();
        WifiQrTitle.Text = AppLocalization.T(
            "برای جفت‌سازی، این کد را فقط یک‌بار با گوشی اسکن کنید.",
            "Scan this code once with the phone to pair the devices.");
        WifiQrInstructions.Text = AppLocalization.T(
            "۱) لپ‌تاپ را به نقطه اتصال Wi-Fi گوشی وصل کن. ۲) این کد را با گوشی اسکن کن. مودم و اینترنت لازم نیست؛ پس از جفت‌سازی هر دو طرف می‌توانند فایل بفرستند.",
            "1) Connect the laptop to the phone's Wi-Fi hotspot. 2) Scan this code with the phone. No router or internet is needed; after pairing, both devices can send files.");
        WifiQrAddress.Text = AppLocalization.T("نشانی رایانه: ", "Computer address: ") + address;
        WifiQrPanel.Visibility = Visibility.Visible;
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
                // Skip interfaces that disappear or cannot be queried while the dialog is opened.
            }
        }

        return WifiNetworkAddressSelector.SelectPreferredAddress(candidates);
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(RefreshWifiInvitationForActiveNetwork));
            return;
        }

        RefreshWifiInvitationForActiveNetwork();
    }

    private void RefreshWifiInvitationForActiveNetwork()
    {
        if (!IsLoaded || _preferences.PreferredTransport != "wifi" || _wifiListener is null)
            return;

        try
        {
            var address = GetPreferredLocalIpv4Address().ToString();
            if (string.Equals(address, _wifiQrAddress, StringComparison.Ordinal))
                return;

            ShowWifiConnectionQr();
            WifiStatusText.Text = AppLocalization.T(
                "اتصال هات‌اسپات تغییر کرد؛ QR به‌روز شد. آن را با گوشی اسکن کن.",
                "The hotspot connection changed. The QR code was refreshed; scan it with the phone.");
            _ = DiscoverPairedWifiPeersAsync(updateStatus: false);
        }
        catch (Exception)
        {
            _wifiQrAddress = "";
            WifiQrPanel.Visibility = Visibility.Collapsed;
            WifiStatusText.Text = AppLocalization.T(
                "ابتدا لپ‌تاپ را به نقطه اتصال گوشی وصل کن تا QR اتصال مستقیم ساخته شود.",
                "Connect the laptop to the phone's hotspot first. The direct-connection QR will appear automatically.");
        }
    }

    private bool AreWifiServicesReady =>
        _wifiListener is not null &&
        _wifiDiscoveryServer is not null &&
        _wifiCancellation is { IsCancellationRequested: false };

    private async Task<bool> EnsureWifiServicesStartedAsync()
    {
        if (AreWifiServicesReady) return true;

        // Clean up any partial state left by an interrupted/failed startup
        // before binding the fixed application ports again.
        StopWifiReceiving();

        try
        {
            AppDiagnostics.Info("Wi-Fi", "Starting direct Wi-Fi receive and discovery services.");
            if (_preferences.WifiDeviceId.Length != 32)
                _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
            _preferences.Save();

            // Bind both ports atomically. If either bind fails, the partially
            // opened listener is disposed and this method reports failure.
            var sockets = WifiServiceSockets.Start(
                WifiTransport.TcpPort,
                WifiTransport.DiscoveryPort);
            var listener = sockets.Listener;
            var discoveryServer = sockets.Discovery;
            _wifiListener = listener;
            _wifiDiscoveryServer = discoveryServer;
            _wifiCancellation = new CancellationTokenSource();
            _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);

            var token = _wifiCancellation.Token;
            _wifiDiscoveryTask = WifiTransport.RespondToDiscoveryAsync(
                discoveryServer, Environment.MachineName, _preferences.WifiDeviceId, token);

            // LocalSend uses its own default port and protocol; keep the existing
            // private Swift Share transport available for already-paired devices.
            try
            {
                var localInfo = new LocalSendDeviceInfo
                {
                    Alias = Environment.MachineName,
                    Version = LocalSendProtocol.Version,
                    DeviceModel = "Windows",
                    DeviceType = "desktop",
                    Fingerprint = LocalSendTlsIdentity.Fingerprint,
                    Port = LocalSendProtocol.DefaultPort,
                    Protocol = "https",
                    Download = false
                };
                var localServer = new LocalSendHttpServer(
                    localInfo,
                    _preferences.SaveFolder,
                    async (alias, files, approvalToken) =>
                    {
                        approvalToken.ThrowIfCancellationRequested();
                        var fileNames = string.Join(Environment.NewLine, files.Take(5)
                            .Select(file => "• " + file.FileName));
                        if (files.Count > 5)
                            fileNames += Environment.NewLine + "… " + (files.Count - 5) + " more";
                        var decision = await Dispatcher.InvokeAsync(() => MessageBox.Show(
                            this,
                            AppLocalization.T("دستگاه «", "Device “") + alias +
                            AppLocalization.T("» می‌خواهد فایل‌های زیر را بفرستد:", "” wants to send these files:") +
                            Environment.NewLine + fileNames + Environment.NewLine + Environment.NewLine +
                            AppLocalization.T("دریافت را تأیید می‌کنی؟", "Accept these files?"),
                            AppLocalization.T("درخواست دریافت LocalSend", "LocalSend receive request"),
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question));
                        return decision == MessageBoxResult.Yes && !approvalToken.IsCancellationRequested;
                    },
                    path =>
                    {
                        AppDiagnostics.Info("LocalSend", "Incoming file verified and saved: " + Path.GetFileName(path));
                        if (!Dispatcher.HasShutdownStarted)
                            _ = Dispatcher.BeginInvoke(new Action(() =>
                            {
                                WifiStatusText.Text = AppLocalization.T("فایل LocalSend دریافت شد: ", "LocalSend file received: ")
                                    + Path.GetFileName(path);
                                StatusText.Text = AppLocalization.T("دریافت LocalSend کامل شد.", "LocalSend receive completed.");
                            }));
                    });
                localServer.Start();
                _localSendInfo = localInfo;
                _localSendServer = localServer;
                _localSendDiscovery = new LocalSendDiscoveryService(
                    localInfo,
                    peer => _ = Dispatcher.BeginInvoke(new Action(() => AddLocalSendPeer(peer))),
                    message => AppDiagnostics.Verbose("LocalSend", message));
            }
            catch (Exception localSendError)
            {
                AppDiagnostics.Error("LocalSend", "LocalSend service could not start; the existing Swift Share transport remains available.", localSendError);
                try { _localSendServer?.Dispose(); } catch { }
                _localSendServer = null;
                _localSendDiscovery = null;
                _localSendInfo = null;
            }

            try
            {
                ShowWifiConnectionQr();
                WifiStatusText.Text = AppLocalization.T(
                    "Wi-Fi آماده است؛ لپ‌تاپ را به نقطه اتصال گوشی وصل کن و QR را اسکن کن.",
                    "Wi-Fi is ready. Connect the laptop to the phone hotspot, then scan the QR code.");
            }
            catch (InvalidOperationException)
            {
                _wifiQrAddress = "";
                WifiQrPanel.Visibility = Visibility.Collapsed;
                WifiStatusText.Text = AppLocalization.T(
                    "سرویس آماده است؛ ابتدا لپ‌تاپ را به نقطه اتصال گوشی وصل کن تا QR ساخته شود.",
                    "The transfer service is ready. Connect the laptop to the phone hotspot to generate the QR code.");
            }

            StatusText.Text = AppLocalization.T("در انتظار دستگاه جفت‌شده…", "Waiting for a paired device…");
            TransferProgress.Value = 0;
            _wifiAcceptTask = ReceiveWifiLoopAsync(listener, token);
            await DiscoverPairedWifiPeersAsync();
            return AreWifiServicesReady;
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Wi-Fi", "Could not start Wi-Fi services.", error);
            if (_wifiCancellation?.IsCancellationRequested == true) return false;

            StopWifiReceiving();
            WifiStatusText.Text = AppLocalization.T(
                "راه‌اندازی Wi-Fi ناموفق بود: ",
                "Could not start Wi-Fi: ") + error.Message;
            return false;
        }
    }

    private async Task ReceiveWifiLoopAsync(TcpListener listener, CancellationToken token)
    {
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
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
                    var remote = client.Client.RemoteEndPoint?.ToString() ?? AppLocalization.T("دستگاه شبکه", "Network device");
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
                            ?? throw new CryptographicException("برای جفت‌سازی مجدد، یک QR دعوت تازه نمایش دهید.")
                        : storedSecret ?? _wifiInvitationSecret?.ToArray()
                            ?? throw new CryptographicException("این دستگاه جفت نشده است و کد دعوت فعالی وجود ندارد.");
                    using var secureSession = await Task.Run(
                        () => SecureWifiSession.Establish(
                            networkStream, initiator: false, pairingSecret: pairingSecret), token);
                    var command = secureSession.Stream.ReadByte();
                    if (command == WifiTransport.PairCommand)
                    {
                        WifiPairingStore.SavePeer(
                            identity.DeviceId, identity.Name, client.Client.RemoteEndPoint?.ToString() ?? "", pairingSecret);
                        secureSession.Stream.WriteByte(WifiTransport.PairAcceptedCommand);
                        secureSession.Stream.Flush();
                        if (identity.PairingRequest || !isPaired)
                        {
                            // Rotate the one-time invitation after every successful QR pairing,
                            // including replacement of a stale pairing key.
                            _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);
                            ShowWifiConnectionQr();
                        }
                        GroupActionsPanel.Visibility = Visibility.Collapsed;
                        GroupDevicesPanel.Visibility = Visibility.Visible;
                        GroupSendButton.Visibility = Visibility.Visible;
                        GroupConnectionStatus.Text = AppLocalization.T("گروه با «", "Group connected with ") + identity.Name + AppLocalization.T("»؛ ارسال و دریافت دوطرفه فعال است.", ". Two-way sending and receiving are enabled.");
                        WifiStatusText.Text = AppLocalization.T("دستگاه با موفقیت جفت شد: ", "Device paired successfully: ") + identity.Name;
                        _ = DiscoverPairedWifiPeersAsync();
                        continue;
                    }
                    if (!isPaired || command != WifiTransport.TransferCommand)
                        throw new CryptographicException("درخواست انتقال از یک دستگاه جفت‌شده معتبر نیست.");

                    var approval = MessageBox.Show(
                        this,
                        AppLocalization.T(
                            "دستگاه جفت‌شده «", "Paired device «") + identity.Name +
                        AppLocalization.T("» درخواست ارسال فایل دارد. دریافت را تأیید می‌کنید؟",
                            "» wants to send files. Do you want to accept the transfer?"),
                        AppLocalization.T("درخواست دریافت Wi-Fi", "Incoming Wi-Fi transfer"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        AppDiagnostics.Info("Wi-Fi", "Incoming transfer request declined by user.");
                        WifiStatusText.Text = AppLocalization.T("درخواست دریافت از ", "Incoming request from ") + identity.Name + AppLocalization.T(" رد شد.", " was rejected.");
                        continue;
                    }

                    WifiStatusText.Text = AppLocalization.T("در حال دریافت و بررسی فایل رمزنگاری‌شده از طریق Wi-Fi…", "Receiving and verifying the encrypted Wi-Fi file…");
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(secureSession.Stream, progress, token, _preferences.SaveFolder), token);
                    AppDiagnostics.Info("Wi-Fi", "Incoming encrypted file transfer completed and verified.");
                    WifiStatusText.Text = AppLocalization.T("فایل دریافت و صحت آن تأیید شد: ", "File received and verified: ") + Path.GetFileName(path);
                    StatusText.Text = AppLocalization.T("دریافت Wi-Fi کامل شد.", "Wi-Fi receiving completed.");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    AppDiagnostics.Error("Wi-Fi", "Incoming file transfer failed.", error);
                    WifiStatusText.Text = AppLocalization.T("دریافت فایل ناموفق بود: ", "File receive failed: ") + error.Message;
                }
                finally
                {
                    _activeWifiClient = null;
                }
            }
        }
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
        try { _localSendServer?.Dispose(); } catch { }
        _localSendServer = null;
        if (_localSendDiscovery is { } localDiscovery)
        {
            _localSendDiscovery = null;
            _ = localDiscovery.DisposeAsync();
        }
        _localSendInfo = null;
        cancellation?.Dispose();

        if (_wifiInvitationSecret is { } invitationSecret)
            CryptographicOperations.ZeroMemory(invitationSecret);
        _wifiInvitationSecret = null;
        _wifiAcceptTask = null;
        _wifiDiscoveryTask = null;
        _wifiQrAddress = "";

        if (IsLoaded && WifiQrPanel is not null)
        {
            WifiQrPanel.Visibility = Visibility.Collapsed;
            WifiQrImage.Source = null;
        }
        if (IsLoaded && WifiStatusText is not null)
            WifiStatusText.Text = AppLocalization.T("دریافت خودکار Wi-Fi خاموش است.", "Automatic Wi-Fi receiving is stopped.");
    }


    private void RefreshUpdateIndicator()
    {
        var update = _availableUpdate;
        UpdateIndicatorButton.ToolTip = update is null
            ? AppLocalization.T("بررسی به‌روزرسانی", "Check for updates")
            : AppLocalization.T("نسخهٔ جدید موجود است: ", "Update available: ") + update.Version;

        var shouldBlink = update is not null;
        if (shouldBlink == _updateIndicatorBlinking) return;
        _updateIndicatorBlinking = shouldBlink;
        if (shouldBlink)
        {
            UpdateIndicatorDot.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1d, 0.18d, TimeSpan.FromMilliseconds(620))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
            UpdateIndicatorHalo.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.65d, 0.08d, TimeSpan.FromMilliseconds(620))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
        }
        else
        {
            UpdateIndicatorDot.BeginAnimation(UIElement.OpacityProperty, null);
            UpdateIndicatorHalo.BeginAnimation(UIElement.OpacityProperty, null);
            UpdateIndicatorDot.Opacity = 1d;
            UpdateIndicatorHalo.Opacity = 0d;
        }
    }

    private async void UpdateIndicator_Click(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is not null)
            await ShowUpdatePromptAsync(_availableUpdate, this);
        else
            await CheckUpdatesAsync(showPrompt: true);
    }

    private static void AnimateEntrance(UIElement element, double delayMilliseconds)
    {
        element.Opacity = 0d;
        var translation = new TranslateTransform(0d, 9d);
        element.RenderTransform = translation;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0d, 1d, TimeSpan.FromMilliseconds(320))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            EasingFunction = easing
        });
        translation.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9d, 0d, TimeSpan.FromMilliseconds(320))
        {
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            EasingFunction = easing
        });
    }


    private void RefreshSettingsUpdateUi(bool busy, double? progress = null)
    {
        RefreshUpdateIndicator();
        if (_settingsWindow is { IsLoaded: true } window)
            window.SetUpdateState(_updateStatus, _updateButtonText, busy, progress);
        if (_updateWindow is { IsLoaded: true } updateWindow)
            updateWindow.SetUpdateState(_updateStatus, busy, progress);
    }

    private async Task CheckUpdatesAsync(bool showPrompt)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        _updateButtonText = AppLocalization.T("در حال بررسی…", "Checking…");
        RefreshSettingsUpdateUi(busy: true);

        try
        {
            AppDiagnostics.Info("Updates", "Checking GitHub release metadata.");
            if (_availableUpdate is null)
            {
                _updateStatus = AppLocalization.T("در حال بررسی نسخه جدید در گیت‌هاب…", "Checking GitHub for updates…");
                RefreshSettingsUpdateUi(busy: true);

                var update = await UpdateManager.CheckForUpdateAsync(
                    UpdateManager.CurrentVersion, UpdateManager.IsInstalled);

                _preferences.LastUpdateCheckUtc = DateTime.UtcNow;
                _preferences.UpdateAvailable = update is not null;
                _preferences.Save();

                if (update is null)
                {
                    AppDiagnostics.Info("Updates", "No newer stable version was found.");
                    _updateStatus = AppLocalization.T("برنامه به‌روز است · نسخه ", "App is up to date · version ")
                        + UpdateManager.CurrentVersion;
                    _updateButtonText = AppLocalization.T("بررسی به‌روزرسانی", "Check for updates");
                    if (showPrompt)
                        MessageBox.Show(this, _updateStatus,
                            AppLocalization.T("به‌روزرسانی Swift Share", "Swift Share updates"),
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                _availableUpdate = update;
                AppDiagnostics.Info("Updates", $"New stable version available: {_availableUpdate.Version}");
            }

            _updateStatus = AppLocalization.T("نسخه ", "Version ") + _availableUpdate!.Version
                + AppLocalization.T(" موجود است.", " is available.");
            _updateButtonText = AppLocalization.T("دانلود و نصب", "Download and install");
            RefreshSettingsUpdateUi(busy: false);

            if (showPrompt)
            {
                // Release the metadata-check lock before waiting for a modal update prompt.
                _updateBusy = false;
                RefreshSettingsUpdateUi(busy: false);
                await ShowUpdatePromptAsync(
                    _availableUpdate,
                    _settingsWindow is { IsLoaded: true } ? _settingsWindow : this);
            }
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update check failed.", error);
            _updateStatus = AppLocalization.T("بررسی به‌روزرسانی ناموفق بود: ", "Update check failed: ") + error.Message;
            _availableUpdate = null;
            _preferences.UpdateAvailable = false;
            _preferences.LastUpdateCheckUtc = DateTime.UtcNow;
            _preferences.Save();
            _updateButtonText = AppLocalization.T("تلاش دوباره", "Try again");
            if (showPrompt)
                MessageBox.Show(this, _updateStatus,
                    AppLocalization.T("خطای به‌روزرسانی", "Update error"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _updateBusy = false;
            RefreshSettingsUpdateUi(busy: false);
        }
    }

    private async Task ShowUpdatePromptAsync(AppUpdate update, Window owner)
    {
        if (_updateWindow is { IsLoaded: true })
        {
            _updateWindow.Activate();
            return;
        }

        var dialog = new UpdateWindow(
            UpdateManager.CurrentVersion,
            update.Version,
            update.Notes)
        {
            Owner = owner
        };
        _updateWindow = dialog;
        dialog.DownloadRequested += async (_, _) => await DownloadAndInstallUpdateAsync(update, dialog);
        dialog.SetUpdateState(_updateStatus, busy: _updateBusy);
        try
        {
            dialog.ShowDialog();
        }
        finally
        {
            if (ReferenceEquals(_updateWindow, dialog))
                _updateWindow = null;
        }
    }

    private async Task DownloadAndInstallUpdateAsync(AppUpdate update, UpdateWindow window)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        _updateButtonText = AppLocalization.T("در حال دریافت…", "Downloading…");
        _updateStatus = AppLocalization.T("در حال دانلود و بررسی صحت فایل نسخه ", "Downloading and verifying v")
            + update.Version + "…";
        window.SetUpdateState(_updateStatus, busy: true);
        RefreshSettingsUpdateUi(busy: true);

        try
        {
            var progress = new Progress<double>(value =>
            {
                _updateStatus = AppLocalization.T("دانلود و بررسی صحت فایل: ", "Downloading and verifying: ")
                    + (value * 100).ToString("0") + "%";
                window.SetUpdateState(_updateStatus, busy: true, progress: value);
                RefreshSettingsUpdateUi(busy: true, progress: value);
            });

            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(update, installer, progress);

            _updateStatus = AppLocalization.T(
                "دانلود کامل شد؛ صحت SHA-256 تأیید شد و نصب در حال آماده‌سازی است.",
                "Download complete. SHA-256 verified; preparing installation.");
            window.SetUpdateState(_updateStatus, busy: true, progress: 1d);
            UpdateManager.LaunchWindowsInstallerUpdater(installer);
            Application.Current.Shutdown();
        }
        catch (Exception error)
        {
            _updateStatus = AppLocalization.T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message;
            _availableUpdate = null;
            _preferences.UpdateAvailable = false;
            _preferences.Save();
            window.SetUpdateState(_updateStatus, busy: false, progress: 0d);
            MessageBox.Show(window, _updateStatus,
                AppLocalization.T("خطای به‌روزرسانی", "Update error"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _updateBusy = false;
            RefreshSettingsUpdateUi(busy: false);
        }
    }

}
