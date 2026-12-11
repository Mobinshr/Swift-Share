using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace SwiftShare;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceItem> _devices = new();
    private readonly ObservableCollection<DeviceItem> _pairedDevices = new();
    private readonly ObservableCollection<WifiPeer> _wifiDevices = new();
    private readonly AppPreferences _preferences = AppPreferences.Load();
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeWifiClient;
    private CancellationTokenSource? _wifiCancellation;
    private BluetoothListener? _listener;
    private BluetoothClient? _activeClient;
    private CancellationTokenSource? _receiveCancellation;
    private AppUpdate? _availableUpdate;
    private bool _updateBusy;
    private string _updateStatus = "";
    private string _updateButtonText = "";
    private SettingsWindow? _settingsWindow;
    private UpdateWindow? _updateWindow;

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
        };
        Closed += (_, _) => { StopReceiving(); StopWifiReceiving(); };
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
                var nearby = client.DiscoverDevices(255)
                    .Where(device => !device.Authenticated && !device.Remembered)
                    .Where(device => !pairedAddresses.Contains(device.DeviceAddress))
                    .Select(device => new DeviceItem(device.DeviceName, device.DeviceAddress, isPaired: false))
                    .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToArray();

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
                ? AppLocalization.T("دستگاه بلوتوث تازه‌ای پیدا نشد.", "No new Bluetooth devices found.")
                : results.Nearby.Length + AppLocalization.T(" دستگاه نزدیک پیدا شد.", " nearby device(s) found.");
            StatusText.Text = results.Nearby.Length == 0
                ? AppLocalization.T("دستگاه‌های Pairشده در بخش تاریخچه نگهداری می‌شوند.", "Previously paired devices are kept in the history section.")
                : AppLocalization.T("برای ارسال به دستگاه جدید، ابتدا آن را در تنظیمات ویندوز Pair کنید.", "Pair a new device in Windows Settings before sending to it.");
            UpdateSendButtonState();
        }
        catch (Exception error)
        {
            BluetoothStatus.Text = AppLocalization.T("وضعیت نامشخص", "Status unavailable");
            StatusText.Text = AppLocalization.T("جست‌وجوی دستگاه‌ها ناموفق بود: ", "Device discovery failed: ") + error.Message;
        }
    }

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
        SendButton.IsEnabled = _preferences.PreferredTransport == "wifi"
            ? WifiDevicesList.SelectedItem is WifiPeer
            : PairedDevicesList.SelectedItem is DeviceItem;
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
        _preferences.PreferredTransport = transport == "bluetooth" ? "bluetooth" : "wifi";
        _preferences.Save();
        UpdateTransportUi();
        StatusText.Text = _preferences.PreferredTransport == "wifi"
            ? AppLocalization.T("روش انتقال Wi-Fi انتخاب شد.", "Wi-Fi transfer selected.")
            : AppLocalization.T("روش انتقال Bluetooth انتخاب شد.", "Bluetooth transfer selected.");
    }

    private void WifiMode_Click(object sender, RoutedEventArgs e) => SetPreferredTransport("wifi");

    private void BluetoothMode_Click(object sender, RoutedEventArgs e) => SetPreferredTransport("bluetooth");

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (_preferences.PreferredTransport == "wifi")
            await SendWifiAsync();
        else
            await SendBluetoothAsync();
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
            Title = AppLocalization.T("انتخاب فایل برای ارسال", "Choose a file to send"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        SendButton.IsEnabled = false;
        TransferProgress.Value = 0;
        StatusText.Text = AppLocalization.T("در حال اتصال امن به ", "Connecting securely to ") + target.Name + "…";
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
        try
        {
            await Task.Run(async () =>
            {
                using var client = new BluetoothClient
                {
                    Authenticate = true,
                    Encrypt = true
                };
                client.Connect(target.Address, TransferProtocol.ServiceUuid);
                using var stream = client.GetStream();
                await TransferProtocol.SendFileAsync(stream, dialog.FileName, progress, CancellationToken.None);
            });
            StatusText.Text = AppLocalization.T("فایل با موفقیت ارسال شد و صحت آن در مقصد تأیید شد.", "File sent successfully and verified by the receiver.");
        }
        catch (Exception error)
        {
            StatusText.Text = AppLocalization.T("ارسال ناموفق بود: ", "Send failed: ") + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            UpdateSendButtonState();
        }
    }

    private async void Receive_Click(object sender, RoutedEventArgs e)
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
            ReceiveButton.Content = AppLocalization.T("توقف دریافت", "Stop receiving");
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

    private void StopReceiving()
    {
        _receiveCancellation?.Cancel();
        try { _activeClient?.Close(); } catch { }
        _activeClient = null;
        try { _listener?.Stop(); _listener?.Dispose(); } catch { }
        _listener = null;
        ReceiveButton.Content = AppLocalization.T("شروع دریافت", "Start receiving");
        if (IsLoaded) BluetoothStatus.Text = AppLocalization.T("آماده", "Ready");
    }

    private void UpdateDefaultSendButtonText()
    {
        DefaultSendButton.Content = _preferences.PreferredTransport == "wifi"
            ? AppLocalization.T("ارسال با Wi-Fi", "Send over Wi-Fi")
            : AppLocalization.T("ارسال با Bluetooth", "Send over Bluetooth");
    }

    private void DefaultSend_Click(object sender, RoutedEventArgs e)
    {
        if (_preferences.PreferredTransport == "wifi")
            WifiSend_Click(sender, e);
        else
            Send_Click(sender, e);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_preferences, UpdateManager.CurrentVersion)
        {
            Owner = this
        };
        _settingsWindow = dialog;
        dialog.SetUpdateState(_updateStatus, _updateButtonText, _updateBusy);
        dialog.CheckUpdatesRequested += async (_, _) => await CheckUpdatesAsync();

        try
        {
            if (dialog.ShowDialog() != true) return;
            AppLocalization.Apply(_preferences.Language);
            UpdateDefaultSendButtonText();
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

    private async void WifiSend_Click(object sender, RoutedEventArgs e)
    {
        if (WifiDevicesList.SelectedItem is not WifiPeer target)
        {
            WifiStatusText.Text = AppLocalization.T("ابتدا یک دستگاه Wi-Fi را انتخاب کنید.", "Select a Wi-Fi device first.");
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = AppLocalization.T("انتخاب فایل برای ارسال از طریق Wi-Fi", "Choose a file to send over Wi-Fi"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        WifiSendButton.IsEnabled = false;
        TransferProgress.Value = 0;
        WifiStatusText.Text = AppLocalization.T("در حال اتصال به ", "Connecting to ") + target.Name + "…";
        var progress = new ProgressUpdateThrottle(
            new Progress<double>(value => TransferProgress.Value = value * 100));
        try
        {
            await Task.Run(async () =>
            {
                using var client = new TcpClient();
                await client.ConnectAsync(target.Address, target.Port);
                using var stream = client.GetStream();
                await TransferProtocol.SendFileAsync(
                    stream, dialog.FileName, progress, CancellationToken.None);
            });
            WifiStatusText.Text = AppLocalization.T("فایل با Wi-Fi ارسال شد و مقصد صحت آن را تأیید کرد.", "File sent over Wi-Fi and verified by the receiver.");
            StatusText.Text = AppLocalization.T("ارسال Wi-Fi کامل شد: ", "Wi-Fi transfer completed: ") + Path.GetFileName(dialog.FileName);
        }
        catch (Exception error)
        {
            WifiStatusText.Text = AppLocalization.T("ارسال Wi-Fi ناموفق بود: ", "Wi-Fi send failed: ") + error.Message;
            MessageBox.Show(this, error.Message, AppLocalization.T("ارسال Wi-Fi", "Wi-Fi send"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            WifiSendButton.IsEnabled = true;
        }
    }

    private async void WifiReceive_Click(object sender, RoutedEventArgs e)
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

            WifiReceiveButton.Content = AppLocalization.T("توقف دریافت Wi-Fi", "Stop Wi-Fi receiving");
            WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi فعال است؛ اکنون از دستگاه مقابل جست‌وجو را بزنید.", "Wi-Fi receiving is active. Discover this device from the other device.");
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
                    var approval = MessageBox.Show(
                        this,
                        remote + AppLocalization.T(" درخواست ارسال فایل دارد. فقط در صورت اعتماد به این دستگاه دریافت را تأیید کنید.", " wants to send a file. Accept only if you trust this device."),
                        AppLocalization.T("درخواست دریافت Wi-Fi", "Incoming Wi-Fi transfer"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        WifiStatusText.Text = AppLocalization.T("درخواست دریافت از ", "Incoming request from ") + remote + AppLocalization.T(" رد شد.", " was rejected.");
                        continue;
                    }

                    WifiStatusText.Text = AppLocalization.T("در حال دریافت و بررسی فایل از طریق Wi-Fi…", "Receiving and verifying file over Wi-Fi…");
                    using var stream = client.GetStream();
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(stream, progress, token, _preferences.SaveFolder), token);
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
        WifiReceiveButton.Content = AppLocalization.T("شروع دریافت Wi-Fi", "Start Wi-Fi receiving");
        if (IsLoaded && WifiStatusText is not null)
            WifiStatusText.Text = AppLocalization.T("دریافت Wi-Fi آماده شروع است.", "Wi-Fi receiving is ready to start.");
    }

    private void RefreshSettingsUpdateUi(bool busy, double? progress = null)
    {
        if (_settingsWindow is { IsLoaded: true } window)
            window.SetUpdateState(_updateStatus, _updateButtonText, busy, progress);
    }

    private async Task CheckUpdatesAsync()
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

                var update = await UpdateManager.CheckForUpdateAsync(UpdateManager.CurrentVersion, UpdateManager.IsInstalled);
                if (update is null)
                {
                    _updateStatus = AppLocalization.T("برنامه به‌روز است · نسخه ", "App is up to date · version ") + UpdateManager.CurrentVersion;
                    _updateButtonText = AppLocalization.T("بررسی به‌روزرسانی", "Check for updates");
                    return;
                }

                _availableUpdate = update;
                if (update.IsMigration)
                {
                    _updateStatus = AppLocalization.T(
                        "نسخه نصب‌شونده Swift Share آماده است. با نصب آن، بروزرسانی‌های بعدی بدون جایگزینی مستقیم فایل Portable انجام می‌شوند.",
                        "The standard Swift Share installer is ready. Installing it moves the app out of portable mode and enables reliable future updates.");
                    _updateButtonText = AppLocalization.T("نصب نسخه استاندارد", "Install standard edition");
                }
                else
                {
                    _updateStatus = AppLocalization.T("نسخه ", "Version ") + update.Version
                        + AppLocalization.T(" موجود است. ", " is available. ") + update.Notes;
                    _updateButtonText = AppLocalization.T("دانلود و نصب نسخه ", "Download and install v") + update.Version;
                }
                return;
            }

            var updateVersion = _availableUpdate.Version;
            _updateStatus = AppLocalization.T("در حال دانلود و بررسی صحت فایل نسخه ", "Downloading and verifying v")
                + updateVersion + "…";
            _updateButtonText = AppLocalization.T("در حال دریافت…", "Downloading…");
            RefreshSettingsUpdateUi(busy: true, progress: 0d);

            var progress = new Progress<double>(value =>
            {
                if (_availableUpdate?.Version != updateVersion) return;
                _updateStatus = AppLocalization.T("دانلود و بررسی صحت فایل: ", "Downloading and verifying: ")
                    + (value * 100).ToString("0") + "%";
                RefreshSettingsUpdateUi(busy: true, progress: value);
            });
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(_availableUpdate, installer, progress);

            _updateStatus = AppLocalization.T("دانلود و بررسی صحت کامل شد؛ در حال آماده‌سازی نصب…", "Download verified; preparing installation…");
            RefreshSettingsUpdateUi(busy: true, progress: 1d);
            if (_availableUpdate.IsInstaller)
                UpdateManager.LaunchWindowsInstallerUpdater(installer);
            else
                UpdateManager.LaunchWindowsUpdater(installer);
            Application.Current.Shutdown();
        }
        catch (Exception error)
        {
            _updateStatus = AppLocalization.T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message;
            _availableUpdate = null;
            _updateButtonText = AppLocalization.T("تلاش دوباره برای به‌روزرسانی", "Retry update");
        }
        finally
        {
            _updateBusy = false;
            RefreshSettingsUpdateUi(busy: false);
        }
    }

    private sealed class DeviceItem
    {
        internal DeviceItem(string? name, BluetoothAddress address)
        {
            Name = string.IsNullOrWhiteSpace(name) ? AppLocalization.T("دستگاه بدون نام", "Unnamed device") : name;
            Address = address;
            AddressText = address.ToString();
        }
        public string Name { get; }
        public string AddressText { get; }
        internal BluetoothAddress Address { get; }
    }
}
