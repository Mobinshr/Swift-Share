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

namespace SwiftShare;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceItem> _devices = new();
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

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _devices;
        WifiDevicesList.ItemsSource = _wifiDevices;
        Loaded += async (_, _) =>
        {
            AppVersionText.Text = "v" + UpdateManager.CurrentVersion;
            UpdateStatusText.Text = "نسخه فعلی: " + UpdateManager.CurrentVersion;
            UpdateDefaultSendButtonText();
            await RefreshDevicesAsync();
            if (_preferences.AutoCheckUpdates)
                CheckUpdates_Click(this, new RoutedEventArgs());
            if (_preferences.AutoCheckUpdates)
                CheckUpdates_Click(this, new RoutedEventArgs());
        };
        Closed += (_, _) => { StopReceiving(); StopWifiReceiving(); };
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async Task RefreshDevicesAsync()
    {
        BluetoothStatus.Text = "در حال خواندن دستگاه‌های جفت‌شده…";
        StatusText.Text = "در حال بررسی دستگاه‌های بلوتوث…";
        try
        {
            var found = await Task.Run(() =>
            {
                using var client = new BluetoothClient();
                return client.PairedDevices
                    .Select(device => new DeviceItem(device.DeviceName, device.DeviceAddress))
                    .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToArray();
            });
            _devices.Clear();
            foreach (var device in found) _devices.Add(device);
            EmptyDevicesText.Visibility = found.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            BluetoothStatus.Text = found.Length == 0 ? "دستگاه جفت‌شده‌ای وجود ندارد." : found.Length + " دستگاه جفت‌شده";
            StatusText.Text = found.Length == 0
                ? "ابتدا گوشی و رایانه را از تنظیمات بلوتوث Pair کنید."
                : "بلوتوث آماده است. یک دستگاه را برای ارسال انتخاب کنید.";
        }
        catch (Exception error)
        {
            BluetoothStatus.Text = "وضعیت نامشخص";
            StatusText.Text = "خواندن دستگاه‌ها ناموفق بود: " + error.Message;
        }
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesList.SelectedItem is not DeviceItem target)
        {
            StatusText.Text = "ابتدا یک دستگاه جفت‌شده را انتخاب کنید.";
            return;
        }
        var dialog = new OpenFileDialog { Title = "انتخاب فایل برای ارسال", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;

        SendButton.IsEnabled = false;
        TransferProgress.Value = 0;
        StatusText.Text = "در حال اتصال امن به " + target.Name + "…";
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
            StatusText.Text = "فایل با موفقیت ارسال شد و صحت آن در مقصد تأیید شد.";
        }
        catch (Exception error)
        {
            StatusText.Text = "ارسال ناموفق بود: " + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SendButton.IsEnabled = true; }
    }

    private async void Receive_Click(object sender, RoutedEventArgs e)
    {
        if (_listener is not null)
        {
            StopReceiving();
            StatusText.Text = "دریافت متوقف شد.";
            return;
        }
        try
        {
            var listener = new BluetoothListener(TransferProtocol.ServiceUuid) { ServiceName = "Swift Share" };
            listener.Start();
            _listener = listener;
            _receiveCancellation = new CancellationTokenSource();
            ReceiveButton.Content = "توقف دریافت";
            StatusText.Text = "در انتظار اتصال امن دستگاه جفت‌شده…";
            BluetoothStatus.Text = "آماده دریافت";
            TransferProgress.Value = 0;
            await ReceiveLoopAsync(listener, _receiveCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "دریافت متوقف شد.";
        }
        catch (Exception error)
        {
            if (_receiveCancellation?.IsCancellationRequested == true)
                StatusText.Text = "دریافت متوقف شد.";
            else
            {
                StatusText.Text = "شروع دریافت ناموفق بود: " + error.Message;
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
                        ? "دستگاه بلوتوث ناشناس"
                        : client.RemoteMachineName;
                    var approval = MessageBox.Show(
                        this,
                        remoteName + " درخواست ارسال فایل دارد. فقط درصورت اعتماد به این دستگاه دریافت را تأیید کنید.",
                        "Swift Share · درخواست دریافت",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        StatusText.Text = "درخواست دریافت از " + remoteName + " رد شد.";
                        continue;
                    }

                    StatusText.Text = "در حال دریافت و بررسی صحت فایل از " + remoteName + "…";
                    using var stream = client.GetStream();
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(stream, progress, token, _preferences.SaveFolder),
                        token);
                    StatusText.Text = "فایل ذخیره و صحت آن تأیید شد: " + path;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    StatusText.Text = "دریافت این فایل ناموفق بود: " + error.Message;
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
        ReceiveButton.Content = "شروع دریافت";
        if (IsLoaded) BluetoothStatus.Text = "آماده";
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
        if (dialog.ShowDialog() != true) return;
        AppLocalization.Apply(_preferences.Language);
        UpdateDefaultSendButtonText();
        StatusText.Text = AppLocalization.T("تنظیمات ذخیره شد.", "Settings saved.");
    }

    private async void WifiDiscover_Click(object sender, RoutedEventArgs e)
    {
        WifiDiscoverButton.IsEnabled = false;
        WifiStatusText.Text = "در حال جست‌وجوی دستگاه‌های حاضر در شبکه…";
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
                ? "دستگاهی پیدا نشد؛ دریافت Wi-Fi را در دستگاه مقصد روشن کنید و هر دو را به یک شبکه وصل کنید."
                : found.Count + " دستگاه در شبکه پیدا شد.";
        }
        catch (Exception error)
        {
            WifiStatusText.Text = "جست‌وجوی Wi-Fi ناموفق بود: " + error.Message;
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
            WifiStatusText.Text = "ابتدا یک دستگاه Wi-Fi را انتخاب کنید.";
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل برای ارسال از طریق Wi-Fi",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        WifiSendButton.IsEnabled = false;
        TransferProgress.Value = 0;
        WifiStatusText.Text = "در حال اتصال به " + target.Name + "…";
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
            WifiStatusText.Text = "فایل با Wi-Fi ارسال شد و مقصد صحت آن را تأیید کرد.";
            StatusText.Text = "ارسال Wi-Fi کامل شد: " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception error)
        {
            WifiStatusText.Text = "ارسال Wi-Fi ناموفق بود: " + error.Message;
            MessageBox.Show(this, error.Message, "ارسال Wi-Fi",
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
            WifiStatusText.Text = "دریافت Wi-Fi متوقف شد.";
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

            WifiReceiveButton.Content = "توقف دریافت Wi-Fi";
            WifiStatusText.Text = "دریافت Wi-Fi فعال است؛ اکنون از دستگاه مقابل جست‌وجو را بزنید.";
            StatusText.Text = "در انتظار اتصال Wi-Fi…";
            TransferProgress.Value = 0;
            await ReceiveWifiLoopAsync(listener, token);
        }
        catch (OperationCanceledException) when (_wifiCancellation?.IsCancellationRequested == true)
        {
            WifiStatusText.Text = "دریافت Wi-Fi متوقف شد.";
        }
        catch (Exception error)
        {
            if (_wifiCancellation?.IsCancellationRequested == true)
                WifiStatusText.Text = "دریافت Wi-Fi متوقف شد.";
            else
            {
                WifiStatusText.Text = "شروع دریافت Wi-Fi ناموفق بود: " + error.Message;
                MessageBox.Show(this, error.Message, "دریافت Wi-Fi",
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
                    var remote = client.Client.RemoteEndPoint?.ToString() ?? "دستگاه شبکه";
                    var approval = MessageBox.Show(
                        this,
                        remote + " درخواست ارسال فایل دارد. فقط در صورت اعتماد به این دستگاه دریافت را تأیید کنید.",
                        "درخواست دریافت Wi-Fi",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (approval != MessageBoxResult.Yes)
                    {
                        WifiStatusText.Text = "درخواست دریافت از " + remote + " رد شد.";
                        continue;
                    }

                    WifiStatusText.Text = "در حال دریافت و بررسی فایل از طریق Wi-Fi…";
                    using var stream = client.GetStream();
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(stream, progress, token, _preferences.SaveFolder), token);
                    WifiStatusText.Text = "فایل دریافت و صحت آن تأیید شد: " + Path.GetFileName(path);
                    StatusText.Text = "دریافت Wi-Fi کامل شد.";
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    WifiStatusText.Text = "دریافت فایل ناموفق بود: " + error.Message;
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
        WifiReceiveButton.Content = "شروع دریافت Wi-Fi";
        if (IsLoaded && WifiStatusText is not null)
            WifiStatusText.Text = "دریافت Wi-Fi آماده شروع است.";
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        UpdateButton.IsEnabled = false;
        try
        {
            if (_availableUpdate is null)
            {
                UpdateStatusText.Text = "در حال بررسی نسخه جدید در گیت‌هاب…";
                var update = await UpdateManager.CheckForUpdateAsync(UpdateManager.CurrentVersion);
                if (update is null)
                {
                    UpdateStatusText.Text = "برنامه به‌روز است · نسخه " + UpdateManager.CurrentVersion;
                    UpdateButton.Content = "بررسی به‌روزرسانی";
                    return;
                }

                _availableUpdate = update;
                UpdateStatusText.Text = "نسخه " + update.Version + " موجود است. " + update.Notes;
                UpdateButton.Content = "دانلود و نصب نسخه " + update.Version;
                return;
            }

            UpdateStatusText.Text = "در حال دانلود و بررسی صحت فایل نسخه " + _availableUpdate.Version + "…";
            var updateVersion = _availableUpdate.Version;
            var isDownloading = true;
            var progress = new Progress<double>(value =>
            {
                if (isDownloading && _availableUpdate?.Version == updateVersion)
                    UpdateStatusText.Text = "دانلود و بررسی صحت فایل: " + (value * 100).ToString("0") + "%";
            });
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(_availableUpdate, installer, progress);
            isDownloading = false;

            UpdateStatusText.Text = "دانلود و بررسی صحت کامل شد؛ در حال آماده‌سازی نصب…";
            UpdateManager.LaunchWindowsUpdater(installer);
            Application.Current.Shutdown();
        }
        catch (Exception error)
        {
            UpdateStatusText.Text = "به‌روزرسانی ناموفق بود: " + error.Message;
            _availableUpdate = null;
            UpdateButton.Content = "تلاش دوباره برای به‌روزرسانی";
        }
        finally
        {
            _updateBusy = false;
            UpdateButton.IsEnabled = true;
        }
    }

    private sealed class DeviceItem
    {
        internal DeviceItem(string? name, BluetoothAddress address)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "دستگاه بدون نام" : name;
            Address = address;
            AddressText = address.ToString();
        }
        public string Name { get; }
        public string AddressText { get; }
        internal BluetoothAddress Address { get; }
    }
}
