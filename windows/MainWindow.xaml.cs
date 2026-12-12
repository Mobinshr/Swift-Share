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
using System.Windows;
using System.Windows.Controls;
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
    private BluetoothListener? _listener;
    private BluetoothClient? _activeClient;
    private CancellationTokenSource? _receiveCancellation;
    private CancellationTokenSource? _sendCancellation;
    private volatile TcpClient? _activeSendWifiClient;
    private volatile BluetoothClient? _activeSendBluetoothClient;
    private AppUpdate? _availableUpdate;
    private bool _updateBusy;
    private string _updateStatus = "";
    private string _updateButtonText = "";
    private SettingsWindow? _settingsWindow;
    private UpdateWindow? _updateWindow;
    private readonly DispatcherTimer _updateTimer = new()
    {
        Interval = TimeSpan.FromHours(6)
    };

    public MainWindow()
    {
        InitializeComponent();
        FlowDirection = _preferences.Language == "fa"
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
        DevicesList.ItemsSource = _devices;
        PairedDevicesList.ItemsSource = _pairedDevices;
        WifiDevicesList.ItemsSource = _wifiDevices;
        _updateStatus = AppLocalization.T("نسخه فعلی: ", "Current version: ") + UpdateManager.CurrentVersion;
        _updateButtonText = AppLocalization.T("بررسی به‌روزرسانی", "Check for updates");
        Loaded += async (_, _) =>
        {
            UpdateTransportUi();
            await RefreshDevicesAsync();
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
            _updateTimer.Stop();
            CancelActiveSend();
            StopReceiving();
            StopWifiReceiving();
        };
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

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
        StatusText.Text = _preferences.PreferredTransport == "wifi"
            ? AppLocalization.T("روش انتقال Wi-Fi انتخاب شد.", "Wi-Fi transfer selected.")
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
            await ReceiveWifiAsync();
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

    private async void WifiDiscover_Click(object sender, RoutedEventArgs e)
    {
        WifiDiscoverButton.IsEnabled = false;
        WifiStatusText.Text = AppLocalization.T("در حال جست‌وجوی دستگاه‌های حاضر در شبکه…", "Discovering devices on the network…");
        try
        {
            var found = await WifiTransport.DiscoverAsync(
                TimeSpan.FromSeconds(3), CancellationToken.None);
            _wifiDevices.Clear();
            foreach (var peer in found) _wifiDevices.Add(peer);
            EmptyWifiDevicesText.Visibility = found.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            WifiStatusText.Text = found.Count == 0
                ? AppLocalization.T("دستگاهی پیدا نشد؛ دریافت Wi-Fi را در دستگاه مقصد روشن کنید و هر دو را به یک شبکه وصل کنید.", "No device found. Enable Wi-Fi receiving on the destination and connect both devices to the same network.")
                : found.Count + AppLocalization.T(" دستگاه در شبکه پیدا شد.", " device(s) found on the network.");
            UpdateSendButtonState();
        }
        catch (Exception error)
        {
            WifiStatusText.Text = AppLocalization.T("جست‌وجوی Wi-Fi ناموفق بود: ", "Wi-Fi discovery failed: ") + error.Message;
        }
        finally
        {
            WifiDiscoverButton.IsEnabled = true;
        }
    }

    private async Task SendWifiAsync()
    {
        var target = WifiDevicesList.SelectedItem as WifiPeer;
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
                    "فایل‌ها انتخاب شدند و در صف انتظارند؛ دریافت Wi-Fi را در گوشی مقصد روشن کنید، جست‌وجو کنید و دستگاه را انتخاب کنید.",
                    "Files are selected and queued. Start Wi-Fi receiving on the phone, discover it, and select the device.");
                StatusText.Text = AppLocalization.T("فایل‌ها تا انتخاب دستگاه مقصد در صف می‌مانند.", "Files will stay queued until a destination is selected.");
                return;
            }
        }

        if (target is null)
        {
            WifiStatusText.Text = AppLocalization.T(
                "فایل‌ها در صف هستند؛ ابتدا دستگاه مقصد را جست‌وجو و انتخاب کنید.",
                "Files are queued. Discover and select a destination first.");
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
                    using var secureSession = await Task.Run(
                        () => SecureWifiSession.Establish(networkStream, initiator: true), token);
                    var verification = MessageBox.Show(
                        this,
                        AppLocalization.T(
                            "کد امنیتی زیر را با کدی که روی دستگاه دریافت‌کننده نمایش داده شده مقایسه کنید. فقط اگر هر هشت رقم دقیقاً یکسان است ادامه دهید.\\n\\nکد امنیتی: ",
                            "Compare this code with the code shown on the receiving device. Continue only when all eight digits match exactly.\\n\\nVerification code: ") +
                        secureSession.VerificationCode,
                        AppLocalization.T("تأیید اتصال امن Wi-Fi", "Verify secure Wi-Fi connection"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (verification != MessageBoxResult.Yes)
                    {
                        WifiStatusText.Text = AppLocalization.T(
                            "تأیید کد لغو شد؛ هیچ فایلی ارسال نشد.",
                            "Code verification was cancelled. No file was sent.");
                        return;
                    }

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
        var payload = WifiTransport.CreateConnectionInvitation(Environment.MachineName, address);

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
        WifiQrTitle.Text = AppLocalization.T(
            "برای اتصال گوشی، این کد را با Swift Share اسکن کنید.",
            "Scan this code with Swift Share on your phone.");
        WifiQrInstructions.Text = AppLocalization.T(
            "گوشی و رایانه باید به یک شبکه Wi-Fi وصل باشند. پس از اسکن، فایل را در گوشی انتخاب و ارسال کنید.",
            "Both devices must use the same Wi-Fi network. After scanning, select files on your phone and send them.");
        WifiQrAddress.Text = AppLocalization.T("نشانی رایانه: ", "Computer address: ") + address;
        WifiQrPanel.Visibility = Visibility.Visible;
    }

    private static IPAddress GetPreferredLocalIpv4Address()
    {
        var candidates = new List<(IPAddress Address, bool HasGateway, int TypePriority)>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType is not (NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet))
                continue;

            try
            {
                var properties = network.GetIPProperties();
                var hasGateway = properties.GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.Any.Equals(gateway.Address) &&
                    !IPAddress.IsLoopback(gateway.Address));
                var typePriority = network.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1;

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

                    candidates.Add((candidate, hasGateway, typePriority));
                }
            }
            catch (NetworkInformationException)
            {
                // Skip interfaces that disappear or cannot be queried while the dialog is opened.
            }
        }

        var selected = candidates
            .OrderByDescending(candidate => candidate.HasGateway)
            .ThenBy(candidate => candidate.TypePriority)
            .FirstOrDefault();
        return selected.Address ?? throw new InvalidOperationException(
            "No active Wi-Fi or Ethernet IPv4 address was found. Connect the computer to the same Wi-Fi network as the phone.");
    }

    private async Task ReceiveWifiAsync()
    {
        if (_wifiListener is not null)
        {
            StopWifiReceiving();
            WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi متوقف شد.", "Wi-Fi receiving stopped.");
            return;
        }

        try
        {
            var listener = new TcpListener(IPAddress.Any, WifiTransport.TcpPort);
            listener.Start();
            _wifiListener = listener;
            _wifiCancellation = new CancellationTokenSource();
            _wifiDiscoveryServer = new UdpClient(
                new IPEndPoint(IPAddress.Any, WifiTransport.DiscoveryPort));
            var token = _wifiCancellation.Token;
            var discoveryServer = _wifiDiscoveryServer;
            _ = WifiTransport.RespondToDiscoveryAsync(
                discoveryServer, Environment.MachineName, token);

            UpdateReceiveButtonText();
            string receivingMessage;
            try
            {
                ShowWifiConnectionQr();
                receivingMessage = AppLocalization.T(
                    "دریافت Wi-Fi فعال است؛ کد QR را با گوشی اسکن کنید.",
                    "Wi-Fi receiving is active. Scan the QR code with your phone.");
            }
            catch (Exception qrError)
            {
                WifiQrPanel.Visibility = Visibility.Collapsed;
                receivingMessage = AppLocalization.T(
                    "دریافت فعال است، اما ساخت QR ممکن نشد: ",
                    "Receiving is active, but the QR code could not be created: ") + qrError.Message;
            }
            WifiStatusText.Text = receivingMessage;
            StatusText.Text = AppLocalization.T("در انتظار اتصال Wi-Fi…", "Waiting for a Wi-Fi connection…");
            TransferProgress.Value = 0;
            await ReceiveWifiLoopAsync(listener, token);
        }
        catch (OperationCanceledException) when (_wifiCancellation?.IsCancellationRequested == true)
        {
            WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi متوقف شد.", "Wi-Fi receiving stopped.");
        }
        catch (Exception error)
        {
            if (_wifiCancellation?.IsCancellationRequested == true)
                WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi متوقف شد.", "Wi-Fi receiving stopped.");
            else
            {
                WifiStatusText.Text = AppLocalization.T("شروع دریافت Wi-Fi ناموفق بود: ", "Could not start Wi-Fi receiving: ") + error.Message;
                MessageBox.Show(this, error.Message, AppLocalization.T("دریافت Wi-Fi", "Wi-Fi receiving"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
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
                    using var secureSession = await Task.Run(
                        () => SecureWifiSession.Establish(networkStream, initiator: false), token);
                    var approval = MessageBox.Show(
                        this,
                        remote + AppLocalization.T(
                            " درخواست ارسال فایل دارد. کد زیر را با کد نمایش‌داده‌شده در دستگاه فرستنده مقایسه کنید. فقط در صورت یکسان بودن دقیق هر هشت رقم، دریافت را تأیید کنید.\\n\\nکد امنیتی: ",
                            " wants to send a file. Compare this code with the one displayed on the sender. Accept only if all eight digits match exactly.\\n\\nVerification code: ") +
                        secureSession.VerificationCode,
                        AppLocalization.T("درخواست امن دریافت Wi-Fi", "Secure incoming Wi-Fi transfer"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        WifiStatusText.Text = AppLocalization.T("درخواست امن دریافت از ", "Secure incoming request from ") + remote + AppLocalization.T(" رد شد.", " was rejected.");
                        continue;
                    }

                    WifiStatusText.Text = AppLocalization.T("در حال دریافت و بررسی فایل رمزنگاری‌شده از طریق Wi-Fi…", "Receiving and verifying the encrypted Wi-Fi file…");
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(secureSession.Stream, progress, token, _preferences.SaveFolder), token);
                    WifiStatusText.Text = AppLocalization.T("فایل دریافت و صحت آن تأیید شد: ", "File received and verified: ") + Path.GetFileName(path);
                    StatusText.Text = AppLocalization.T("دریافت Wi-Fi کامل شد.", "Wi-Fi receiving completed.");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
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
        if (IsLoaded && WifiQrPanel is not null)
        {
            WifiQrPanel.Visibility = Visibility.Collapsed;
            WifiQrImage.Source = null;
        }
        UpdateReceiveButtonText();
        if (IsLoaded && WifiStatusText is not null)
            WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi آماده شروع است.", "Wi-Fi receiving is ready to start.");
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

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is not null)
            await ShowUpdatePromptAsync(_availableUpdate, this);
        else
            await CheckUpdatesAsync(showPrompt: true);
    }

    private void RefreshSettingsUpdateUi(bool busy, double? progress = null)
    {
        if (_settingsWindow is { IsLoaded: true } window)
            window.SetUpdateState(_updateStatus, _updateButtonText, busy, progress);
        if (_updateWindow is { IsLoaded: true } updateWindow)
            updateWindow.SetUpdateState(_updateStatus, busy, progress);
        UpdateButton.Content = _updateBusy
            ? AppLocalization.T("در حال بررسی…", "Checking…")
            : _availableUpdate is null
                ? AppLocalization.T("به‌روزرسانی", "Updates")
                : AppLocalization.T("نسخه جدید", "Update available");
    }

    private async Task CheckUpdatesAsync(bool showPrompt)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        _updateButtonText = AppLocalization.T("در حال بررسی…", "Checking…");
        RefreshSettingsUpdateUi(busy: true);

        try
        {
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
