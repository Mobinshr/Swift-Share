using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;
using Microsoft.Win32;
using QRCoder;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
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
    private readonly ObservableCollection<DeviceItem> _devices = new();
    private readonly ObservableCollection<DeviceItem> _pairedDevices = new();
    private readonly ObservableCollection<WifiPeer> _wifiDevices = new();
    private string[] _pendingWifiFiles = Array.Empty<string>();
    private readonly AppPreferences _preferences = AppPreferences.Load();
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeWifiClient;
    private CancellationTokenSource? _wifiCancellation;
    private Task? _wifiAcceptTask;
    private Task? _wifiDiscoveryTask;
    private byte[]? _wifiInvitationSecret;
    private string _wifiQrAddress = "";
    private bool _showGroupInvitation;
    private BluetoothListener? _listener;
    private BluetoothClient? _activeClient;
    private CancellationTokenSource? _receiveCancellation;
    private CancellationTokenSource? _sendCancellation;
    private volatile TcpClient? _activeSendWifiClient;
    private volatile BluetoothClient? _activeSendBluetoothClient;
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
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
        FlowDirection = _preferences.Language == "fa"
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
        DevicesList.ItemsSource = _devices;
        PairedDevicesList.ItemsSource = _pairedDevices;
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
            UpdateTransportUi();
            AppDiagnostics.Info("Startup", $"Main window ready. Version={UpdateManager.CurrentVersion}; Transport={_preferences.PreferredTransport}; OS={Environment.OSVersion.Version}");
            _wifiDiscoveryTimer.Tick += async (_, _) =>
            {
                if (_preferences.PreferredTransport == "wifi" && _sendCancellation is null &&
                    _wifiListener is not null)
                    await DiscoverPairedWifiPeersAsync(updateStatus: false);
            };
            if (_preferences.PreferredTransport == "wifi")
            {
                _wifiDiscoveryTimer.Start();
                await EnsureWifiServicesStartedAsync();
            }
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
            StopReceiving();
            StopWifiReceiving();
        };
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async void CreateGroup_Click(object sender, RoutedEventArgs e)
    {
        _showGroupInvitation = true;
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();
        GroupQrPanel.Visibility = Visibility.Collapsed;
        GroupConnectionStatus.Text = AppLocalization.T(
            "در حال آماده‌سازی گروه و سرویس دریافت امن…",
            "Preparing the group and secure receive service…");
        await EnsureWifiServicesStartedAsync();
        try
        {
            ShowWifiConnectionQr();
            GroupConnectionStatus.Text = AppLocalization.T(
                "گروه آماده است. دستگاه دیگر باید به همین شبکهٔ Wi-Fi یا هات‌اسپات متصل شود و کد را اسکن کند.",
                "Group is ready. The other device must join this Wi-Fi network or hotspot and scan the invitation.");
        }
        catch (Exception)
        {
            GroupConnectionStatus.Text = AppLocalization.T(
                "برای ایجاد گروه مستقیم، هات‌اسپات موبایل ویندوز را روشن کنید؛ سپس دوباره «ایجاد گروه» را بزنید. در صورت نیاز، اتصال Wi-Fi را نیز بررسی کنید.",
                "Enable Windows Mobile Hotspot, then select Create group again. Check the Wi-Fi connection if the invitation still cannot be created.");
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:network-mobilehotspot")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception error)
            {
                AppDiagnostics.Warning("Group", "Could not open Windows Mobile Hotspot settings: " + error.Message);
            }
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
            await EnsureWifiServicesStartedAsync();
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
        if (GroupDevicesList.SelectedItem is WifiPeer selected)
        {
            WifiDevicesList.SelectedItem = _wifiDevices.FirstOrDefault(
                peer => peer.DeviceId == selected.DeviceId);
            GroupSendButton.IsEnabled = true;
        }
        else
        {
            WifiDevicesList.SelectedItem = null;
            GroupSendButton.IsEnabled = false;
        }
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
            networkStream, _preferences.WifiDeviceId, Environment.MachineName);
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
        WifiDevicesList.SelectedItem = paired;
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


    private async Task RefreshDevicesAsync()
    {
        BluetoothStatus.Text = AppLocalization.T("در حال جست‌وجوی دستگاه‌های حاضر در اطراف…", "Discovering nearby Bluetooth devices…");
        StatusText.Text = AppLocalization.T("در حال بررسی دستگاه‌های بلوتوث…", "Scanning for Bluetooth devices…");
        try
        {
            var results = await Task.Run(() =>
            {
                using var client = new BluetoothClient();
                var paired = client.PairedDevices
                    .Select(device => new DeviceItem(device.DeviceName, device.DeviceAddress, isPaired: true))
                    .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToArray();

                var pairedAddresses = paired.Select(device => device.Address).ToHashSet();
                var nearby = DiscoverCurrentlyVisibleBluetoothDevices()
                    .Where(device => !pairedAddresses.Contains(device.Address))
                    .Select(device => new DeviceItem(
                        device.Name,
                        device.Address,
                        isPaired: false))
                    .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToArray();

                // Keep every bonded device in the separate list. Windows discovery APIs can
                // merge remembered devices into inquiry results, so do not label them "nearby".
                return (Nearby: nearby, Paired: paired);
            });

            _devices.Clear();
            foreach (var device in results.Nearby) _devices.Add(device);
            _pairedDevices.Clear();
            foreach (var device in results.Paired) _pairedDevices.Add(device);

            EmptyDevicesText.Visibility = results.Nearby.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyPairedDevicesText.Visibility = results.Paired.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            PairedDevicesCount.Text = results.Paired.Length == 0
                ? string.Empty
                : "(" + results.Paired.Length + ")";

            BluetoothStatus.Text = results.Nearby.Length == 0
                ? AppLocalization.T("دستگاه قابل‌شناسایی جدیدی پیدا نشد.", "No new discoverable Bluetooth devices found.")
                : results.Nearby.Length + AppLocalization.T(" دستگاه جدید برای Pair پیدا شد.", " new device(s) found to pair.");
            StatusText.Text = AppLocalization.T(
                "دستگاه‌های Pair‌شده همیشه در فهرست جداگانه باقی می‌مانند. برای ارسال به دستگاه جدید، ابتدا آن را در تنظیمات ویندوز Pair کنید.",
                "Bonded devices remain in the separate paired list. Pair a new device in Windows Settings before sending.");
            UpdateSendButtonState();
        }
        catch (Exception error)
        {
            BluetoothStatus.Text = AppLocalization.T("وضعیت نامشخص", "Status unavailable");
            StatusText.Text = AppLocalization.T("جست‌وجوی دستگاه‌ها ناموفق بود: ", "Device discovery failed: ") + error.Message;
        }
    }

    private static IEnumerable<(string? Name, BluetoothAddress Address)> DiscoverCurrentlyVisibleBluetoothDevices()
    {
        var search = new NativeBluetoothDeviceSearchParameters
        {
            Size = (uint)Marshal.SizeOf<NativeBluetoothDeviceSearchParameters>(),
            ReturnAuthenticated = false,
            ReturnRemembered = false,
            ReturnUnknown = true,
            ReturnConnected = false,
            IssueInquiry = true,
            TimeoutMultiplier = 8,
            Radio = IntPtr.Zero
        };
        var device = new NativeBluetoothDeviceInfo
        {
            Size = (uint)Marshal.SizeOf<NativeBluetoothDeviceInfo>()
        };

        // Ask the Windows Bluetooth stack for inquiry results, not its cached remembered-device list.
        var findHandle = BluetoothFindFirstDevice(ref search, ref device);
        if (findHandle == IntPtr.Zero) yield break;

        try
        {
            do
            {
                yield return (device.Name, (BluetoothAddress)device.Address);
                device = new NativeBluetoothDeviceInfo
                {
                    Size = (uint)Marshal.SizeOf<NativeBluetoothDeviceInfo>()
                };
            }
            while (BluetoothFindNextDevice(findHandle, ref device));
        }
        finally
        {
            BluetoothFindDeviceClose(findHandle);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBluetoothDeviceSearchParameters
    {
        public uint Size;
        [MarshalAs(UnmanagedType.Bool)] public bool ReturnAuthenticated;
        [MarshalAs(UnmanagedType.Bool)] public bool ReturnRemembered;
        [MarshalAs(UnmanagedType.Bool)] public bool ReturnUnknown;
        [MarshalAs(UnmanagedType.Bool)] public bool ReturnConnected;
        [MarshalAs(UnmanagedType.Bool)] public bool IssueInquiry;
        public byte TimeoutMultiplier;
        public IntPtr Radio;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSystemTime
    {
        public ushort Year;
        public ushort Month;
        public ushort DayOfWeek;
        public ushort Day;
        public ushort Hour;
        public ushort Minute;
        public ushort Second;
        public ushort Milliseconds;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeBluetoothDeviceInfo
    {
        public uint Size;
        public ulong Address;
        public uint ClassOfDevice;
        [MarshalAs(UnmanagedType.Bool)] public bool Connected;
        [MarshalAs(UnmanagedType.Bool)] public bool Remembered;
        [MarshalAs(UnmanagedType.Bool)] public bool Authenticated;
        public NativeSystemTime LastSeen;
        public NativeSystemTime LastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
    }

    [DllImport("bthprops.cpl", EntryPoint = "BluetoothFindFirstDevice", SetLastError = true)]
    private static extern IntPtr BluetoothFindFirstDevice(
        ref NativeBluetoothDeviceSearchParameters searchParameters,
        ref NativeBluetoothDeviceInfo deviceInfo);

    [DllImport("bthprops.cpl", EntryPoint = "BluetoothFindNextDevice", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindNextDevice(
        IntPtr findHandle,
        ref NativeBluetoothDeviceInfo deviceInfo);

    [DllImport("bthprops.cpl", EntryPoint = "BluetoothFindDeviceClose", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindDeviceClose(IntPtr findHandle);

    private void BluetoothSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ReferenceEquals(sender, DevicesList) && DevicesList.SelectedItem is not null)
            PairedDevicesList.SelectedItem = null;
        else if (ReferenceEquals(sender, PairedDevicesList) && PairedDevicesList.SelectedItem is not null)
            DevicesList.SelectedItem = null;
        UpdateSendButtonState();
    }

    private void WifiSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateSendButtonState();
    }

    private void UpdateSendButtonState()
    {
        if (_sendCancellation is not null)
        {
            SendButton.IsEnabled = false;
            return;
        }
        if (_preferences.PreferredTransport == "wifi")
        {
            // File selection is independent of pairing; a chosen batch can wait for a target.
            SendButton.IsEnabled = true;
            return;
        }

        var selectedDevice = DevicesList.SelectedItem as DeviceItem
            ?? PairedDevicesList.SelectedItem as DeviceItem;
        SendButton.IsEnabled = selectedDevice?.IsPaired == true;
    }

    private void UpdateTransportUi()
    {
        var wifi = _preferences.PreferredTransport == "wifi";
        WifiPanel.Visibility = wifi ? Visibility.Visible : Visibility.Collapsed;
        BluetoothPanel.Visibility = wifi ? Visibility.Collapsed : Visibility.Visible;

        WifiModeButton.Background = wifi ? (System.Windows.Media.Brush)new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(35, 75, 120)) : (System.Windows.Media.Brush)new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(23, 38, 58));
        WifiModeButton.Foreground = new System.Windows.Media.SolidColorBrush(
            wifi ? System.Windows.Media.Color.FromRgb(244, 247, 252) : System.Windows.Media.Color.FromRgb(168, 183, 204));
        BluetoothModeButton.Background = !wifi ? (System.Windows.Media.Brush)new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(35, 75, 120)) : (System.Windows.Media.Brush)new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(23, 38, 58));
        BluetoothModeButton.Foreground = new System.Windows.Media.SolidColorBrush(
            !wifi ? System.Windows.Media.Color.FromRgb(244, 247, 252) : System.Windows.Media.Color.FromRgb(168, 183, 204));

        ReceiveButton.Visibility = wifi ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(SendButton, wifi ? 3 : 1);
        UpdateSendButtonState();
        UpdateReceiveButtonText();
    }

    private void SetPreferredTransport(string transport)
    {
        var next = transport == "bluetooth" ? "bluetooth" : "wifi";
        if (next != _preferences.PreferredTransport)
        {
            if (next == "wifi" && _listener is not null) StopReceiving();
            if (next == "bluetooth" && _wifiListener is not null) StopWifiReceiving();
        }
        _preferences.PreferredTransport = next;
        _preferences.Save();
        UpdateTransportUi();
        if (next == "wifi")
        {
            _wifiDiscoveryTimer.Start();
            _ = EnsureWifiServicesStartedAsync();
        }
        else
        {
            _wifiDiscoveryTimer.Stop();
        }
        StatusText.Text = _preferences.PreferredTransport == "wifi"
            ? AppLocalization.T("روش انتقال Wi-Fi انتخاب شد؛ دریافت خودکار فعال است.", "Wi-Fi selected; automatic receiving is active.")
            : AppLocalization.T("روش انتقال Bluetooth انتخاب شد.", "Bluetooth transfer selected.");
    }

    private void WifiMode_Click(object sender, RoutedEventArgs e) => SetPreferredTransport("wifi");

    private async void BluetoothMode_Click(object sender, RoutedEventArgs e)
    {
        SetPreferredTransport("bluetooth");
        await RefreshDevicesAsync();
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (_preferences.PreferredTransport == "wifi")
            await SendWifiAsync();
        else
            await SendBluetoothAsync();
    }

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
        try { _activeSendBluetoothClient?.Close(); } catch { }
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
        _activeSendBluetoothClient = null;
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

    private async Task SendBluetoothAsync()
    {
        var target = PairedDevicesList.SelectedItem as DeviceItem
            ?? DevicesList.SelectedItem as DeviceItem;
        if (target is null)
        {
            StatusText.Text = AppLocalization.T("ابتدا یک دستگاه را انتخاب کنید.", "Select a device first.");
            return;
        }
        if (!target.IsPaired)
        {
            StatusText.Text = AppLocalization.T(
                "این دستگاه هنوز Pair نشده است. ابتدا آن را در تنظیمات Bluetooth ویندوز جفت کنید.",
                "This device is not paired yet. Pair it in Windows Bluetooth settings first.");
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = AppLocalization.T("انتخاب یک یا چند فایل برای ارسال", "Choose one or more files to send"),
            CheckFileExists = true,
            Multiselect = true
        };
        if (dialog.ShowDialog(this) != true) return;

        var files = dialog.FileNames;
        AppDiagnostics.Info("Bluetooth", $"Starting outgoing transfer queue. FileCount={files.Length}; DevicePaired={target.IsPaired}");
        var token = BeginSendOperation();
        TransferProgress.Value = 0;
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
        try
        {
            for (var index = 0; index < files.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                var filePath = files[index];
                StatusText.Text = AppLocalization.T(
                    $"در حال ارسال فایل {index + 1} از {files.Length}: {Path.GetFileName(filePath)}",
                    $"Sending file {index + 1} of {files.Length}: {Path.GetFileName(filePath)}");
                TransferProgress.Value = 0;
                await Task.Run(async () =>
                {
                    token.ThrowIfCancellationRequested();
                    using var client = new BluetoothClient
                    {
                        Authenticate = true,
                        Encrypt = true
                    };
                    _activeSendBluetoothClient = client;
                    try
                    {
                        await Task.Run(
                            () => client.Connect(target.Address, TransferProtocol.ServiceUuid),
                            token).WaitAsync(TimeSpan.FromSeconds(20), token);
                        token.ThrowIfCancellationRequested();
                        using var stream = client.GetStream();
                        await TransferProtocol.SendFileAsync(stream, filePath, progress, token);
                    }
                    finally
                    {
                        if (ReferenceEquals(_activeSendBluetoothClient, client))
                            _activeSendBluetoothClient = null;
                    }
                }, token);
            }

            AppDiagnostics.Info("Bluetooth", $"Outgoing transfer queue completed. FileCount={files.Length}");
            StatusText.Text = AppLocalization.T(
                files.Length == 1
                    ? "فایل با موفقیت ارسال شد و صحت آن در مقصد تأیید شد."
                    : $"{files.Length} فایل با موفقیت ارسال شد و صحت همه در مقصد تأیید شد.",
                files.Length == 1
                    ? "File sent successfully and verified by the receiver."
                    : $"{files.Length} files sent successfully and verified by the receiver.");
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
            AppDiagnostics.Error("Bluetooth", "Outgoing transfer failed.", error);
            StatusText.Text = AppLocalization.T("ارسال ناموفق بود: ", "Send failed: ") + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            FinishSendOperation();
        }
    }

    private async void Receive_Click(object sender, RoutedEventArgs e)
    {
        if (_preferences.PreferredTransport == "wifi")
            await EnsureWifiServicesStartedAsync();
        else
            await ReceiveBluetoothAsync();
    }

    private async Task ReceiveBluetoothAsync()
    {
        if (_listener is not null)
        {
            StopReceiving();
            StatusText.Text = AppLocalization.T("دریافت متوقف شد.", "Receiving stopped.");
            return;
        }
        try
        {
            AppDiagnostics.Info("Bluetooth", "Starting Bluetooth receive listener.");
            var listener = new BluetoothListener(TransferProtocol.ServiceUuid) { ServiceName = "Swift Share" };
            listener.Start();
            _listener = listener;
            _receiveCancellation = new CancellationTokenSource();
            UpdateReceiveButtonText();
            StatusText.Text = AppLocalization.T("در انتظار اتصال امن دستگاه جفت‌شده…", "Waiting for a paired device to connect securely…");
            BluetoothStatus.Text = AppLocalization.T("آماده دریافت", "Ready to receive");
            TransferProgress.Value = 0;
            await ReceiveLoopAsync(listener, _receiveCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = AppLocalization.T("دریافت متوقف شد.", "Receiving stopped.");
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Bluetooth", "Bluetooth receive listener failed.", error);
            if (_receiveCancellation?.IsCancellationRequested == true)
                StatusText.Text = AppLocalization.T("دریافت متوقف شد.", "Receiving stopped.");
            else
            {
                StatusText.Text = AppLocalization.T("شروع دریافت ناموفق بود: ", "Could not start receiving: ") + error.Message;
                MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            StopReceiving();
            _receiveCancellation?.Dispose();
            _receiveCancellation = null;
        }
    }

    private async Task ReceiveLoopAsync(BluetoothListener listener, CancellationToken token)
    {
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
        while (!token.IsCancellationRequested)
        {
            BluetoothClient client;
            try
            {
                client = await listener.AcceptBluetoothClientAsync().WaitAsync(token);
            }
            catch (Exception) when (token.IsCancellationRequested)
            {
                break;
            }

            _activeClient = client;
            using (client)
            {
                try
                {
                    if (!TrySecureIncomingBluetoothClient(client, out var securityError))
                    {
                        StatusText.Text = securityError;
                        continue;
                    }

                    var remoteName = string.IsNullOrWhiteSpace(client.RemoteMachineName)
                        ? AppLocalization.T("دستگاه بلوتوث ناشناس", "Unknown Bluetooth device")
                        : client.RemoteMachineName;
                    var approval = MessageBox.Show(
                        this,
                        remoteName + AppLocalization.T(" درخواست ارسال فایل دارد. فقط درصورت اعتماد به این دستگاه دریافت را تأیید کنید.", " wants to send a file. Accept only if you trust this device."),
                        AppLocalization.T("Swift Share · درخواست دریافت", "Swift Share · Incoming transfer"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        StatusText.Text = AppLocalization.T("درخواست دریافت از ", "Incoming request from ") + remoteName + AppLocalization.T(" رد شد.", " was rejected.");
                        continue;
                    }

                    StatusText.Text = AppLocalization.T("در حال دریافت و بررسی صحت فایل از ", "Receiving and verifying a file from ") + remoteName + "…";
                    using var stream = client.GetStream();
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(stream, progress, token, _preferences.SaveFolder),
                        token);
                    StatusText.Text = AppLocalization.T("فایل ذخیره و صحت آن تأیید شد: ", "File saved and verified: ") + path;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    StatusText.Text = AppLocalization.T("دریافت این فایل ناموفق بود: ", "This file could not be received: ") + error.Message;
                }
                finally
                {
                    _activeClient = null;
                }
            }
        }
    }

    private static bool TrySecureIncomingBluetoothClient(BluetoothClient client, out string errorMessage)
    {
        try
        {
            // Verify the Windows bond before accepting a transfer. The accepted socket
            // must then enable authentication and link encryption before file data flows.
            var endpoint = client.Client.RemoteEndPoint as BluetoothEndPoint;
            if (endpoint is null)
            {
                errorMessage = AppLocalization.T(
                    "نشانی دستگاه فرستنده قابل بررسی نیست؛ اتصال رد شد.",
                    "The sender address could not be verified; the connection was rejected.");
                return false;
            }

            using (var verifier = new BluetoothClient())
            {
                var isPaired = verifier.PairedDevices.Any(
                    device => device.DeviceAddress == endpoint.Address);
                if (!isPaired)
                {
                    errorMessage = AppLocalization.T(
                        "فقط دستگاه‌های از قبل جفت‌شده اجازهٔ ارسال دارند.",
                        "Only previously paired Bluetooth devices may send files.");
                    return false;
                }
            }

            client.Authenticate = true;
            client.Encrypt = true;
            errorMessage = string.Empty;
            return true;
        }
        catch (Exception exception)
        {
            errorMessage = AppLocalization.T(
                "برقراری اتصال امن Bluetooth ناموفق بود: ",
                "Could not establish an authenticated, encrypted Bluetooth connection: ") +
                exception.Message;
            return false;
        }
    }

    private void StopReceiving()
    {
        _receiveCancellation?.Cancel();
        try { _activeClient?.Close(); } catch { }
        _activeClient = null;
        try { _listener?.Stop(); _listener?.Dispose(); } catch { }
        _listener = null;
        UpdateReceiveButtonText();
        if (IsLoaded) BluetoothStatus.Text = AppLocalization.T("آماده", "Ready");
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
            UpdateTransportUi();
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
        AppDiagnostics.Info("Wi-Fi", $"Discovery completed. Visible={found.Count}; Paired={trusted.Length}");
        var selectedIdBeforeRefresh = (GroupDevicesList.SelectedItem as WifiPeer)?.DeviceId
            ?? (WifiDevicesList.SelectedItem as WifiPeer)?.DeviceId;
        _wifiDevices.Clear();
        foreach (var peer in trusted) _wifiDevices.Add(peer);
        EmptyWifiDevicesText.Visibility = trusted.Length == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        var selectedPeer = _wifiDevices.FirstOrDefault(peer => peer.DeviceId == selectedIdBeforeRefresh)
            ?? _wifiDevices.FirstOrDefault();
        GroupDevicesList.SelectedItem = selectedPeer;
        WifiDevicesList.SelectedItem = selectedPeer;

        GroupSendButton.Visibility = trusted.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        GroupDevicesPanel.Visibility = trusted.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        GroupActionsPanel.Visibility = trusted.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
        if (trusted.Length > 0)
        {
            GroupConnectionStatus.Text = AppLocalization.T("گروه متصل است؛ ارسال و دریافت دوطرفه فعال است.", "Group connected. Two-way sending and receiving are enabled.");
        }
        if (updateStatus)
        {
            WifiStatusText.Text = trusted.Length == 0
                ? AppLocalization.T("ابتدا لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR بالای صفحه را با گوشی اسکن کن؛ دستگاه جفت‌شده خودکار نمایش داده می‌شود.",
                    "Connect the laptop to the phone's hotspot, then scan the QR above once. The paired phone will appear here automatically.")
                : trusted.Length + AppLocalization.T(" دستگاه جفت‌شده روی هات‌اسپات گوشی آماده ارسال است.", " paired device(s) on the phone hotspot ready to send.");
        }
        UpdateSendButtonState();
    }
    private async Task SendWifiAsync()
    {
        var target = WifiDevicesList.SelectedItem as WifiPeer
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

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var pngBytes = new PngByteQRCode(data).GetGraphic(10);
        var bitmap = new BitmapImage();
        using (var stream = new MemoryStream(pngBytes))
        {
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
        }
        bitmap.Freeze();

        WifiQrImage.Source = bitmap;
        GroupQrImage.Source = bitmap;
        GroupQrPanel.Visibility = _showGroupInvitation ? Visibility.Visible : Visibility.Collapsed;
        GroupQrAddress.Text = AppLocalization.T("نشانی میزبان: ", "Host address: ") + address;
        GroupQrInstructions.Text = AppLocalization.T(
            "دستگاه دیگر را به هات‌اسپات یا همین شبکه وصل کنید و QR را با Swift Share اسکن کنید.",
            "Connect the other device to this hotspot or Wi-Fi network, then scan the QR using Swift Share.");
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
        var candidates = new List<(IPAddress Address, bool HasGateway, bool IsWireless)>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            try
            {
                var properties = network.GetIPProperties();
                var hasGateway = properties.GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.Any.Equals(gateway.Address) &&
                    !IPAddress.IsLoopback(gateway.Address));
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

                    candidates.Add((candidate, hasGateway, network.NetworkInterfaceType == NetworkInterfaceType.Wireless80211));
                }
            }
            catch (NetworkInformationException)
            {
                // Skip interfaces that disappear or cannot be queried while the dialog is opened.
            }
        }

        var selected = candidates
            .OrderByDescending(candidate => candidate.Address.ToString().StartsWith("192.168.137.", StringComparison.Ordinal))
            .ThenByDescending(candidate => candidate.IsWireless)
            .ThenByDescending(candidate => candidate.HasGateway)
            .FirstOrDefault();
        return selected.Address ?? throw new InvalidOperationException(
            "No active Wi-Fi IPv4 address was found. Connect the laptop to the phone's direct Wi-Fi hotspot first.");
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

    private async Task EnsureWifiServicesStartedAsync()
    {
        if (_wifiListener is not null) return;
        try
        {
            AppDiagnostics.Info("Wi-Fi", "Starting direct Wi-Fi receive and discovery services.");
            if (_preferences.WifiDeviceId.Length != 32)
                _preferences.WifiDeviceId = Guid.NewGuid().ToString("N");
            _preferences.Save();

            var listener = new TcpListener(IPAddress.Any, WifiTransport.TcpPort);
            listener.Start();
            _wifiListener = listener;
            _wifiCancellation = new CancellationTokenSource();
            _wifiInvitationSecret = RandomNumberGenerator.GetBytes(32);
            _wifiDiscoveryServer = new UdpClient(
                new IPEndPoint(IPAddress.Any, WifiTransport.DiscoveryPort));
            var token = _wifiCancellation.Token;
            var discoveryServer = _wifiDiscoveryServer;
            _wifiDiscoveryTask = WifiTransport.RespondToDiscoveryAsync(
                discoveryServer, Environment.MachineName, _preferences.WifiDeviceId, token);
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
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Wi-Fi", "Could not start Wi-Fi services.", error);
            if (_wifiCancellation?.IsCancellationRequested == true) return;
            WifiStatusText.Text = AppLocalization.T("راه‌اندازی Wi-Fi ناموفق بود: ", "Could not start Wi-Fi: ") + error.Message;
            StopWifiReceiving();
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
                    AppDiagnostics.Info("Wi-Fi", "Incoming peer identity received; validating pairing and secure session.");
                    var storedSecret = WifiPairingStore.GetSecret(identity.DeviceId);
                    var isPaired = storedSecret is not null;
                    var pairingSecret = storedSecret ?? _wifiInvitationSecret?.ToArray()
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
                        if (!isPaired)
                        {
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
        _wifiCancellation?.Cancel();
        try { _activeWifiClient?.Close(); } catch { }
        _activeWifiClient = null;
        try { _wifiListener?.Stop(); } catch { }
        _wifiListener = null;
        try { _wifiDiscoveryServer?.Dispose(); } catch { }
        _wifiDiscoveryServer = null;
        _wifiInvitationSecret = null;
        _wifiAcceptTask = null;
        _wifiDiscoveryTask = null;
        if (IsLoaded && WifiQrPanel is not null)
        {
            WifiQrPanel.Visibility = Visibility.Collapsed;
            WifiQrImage.Source = null;
        }
        UpdateReceiveButtonText();
        if (IsLoaded && WifiStatusText is not null)
            WifiStatusText.Text = AppLocalization.T("دریافت خودکار Wi-Fi خاموش است.", "Automatic Wi-Fi receiving is stopped.");
    }

    private void UpdateReceiveButtonText()
    {
        var active = _preferences.PreferredTransport == "wifi"
            ? _wifiListener is not null
            : _listener is not null;
        ReceiveButton.Content = active
            ? AppLocalization.T("توقف دریافت", "Stop receiving")
            : AppLocalization.T("شروع دریافت", "Start receiving");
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

    private sealed class DeviceItem
    {
        internal DeviceItem(string? name, BluetoothAddress address, bool isPaired)
        {
            Name = string.IsNullOrWhiteSpace(name) ? AppLocalization.T("دستگاه بدون نام", "Unnamed device") : name;
            Address = address;
            AddressText = address.ToString();
            IsPaired = isPaired;
            PairingStatus = isPaired
                ? AppLocalization.T("جفت‌شده", "Paired")
                : AppLocalization.T("ابتدا Pair کنید", "Pair first");
        }
        public string Name { get; }
        public string AddressText { get; }
        public bool IsPaired { get; }
        public string PairingStatus { get; }
        internal BluetoothAddress Address { get; }
    }
}
