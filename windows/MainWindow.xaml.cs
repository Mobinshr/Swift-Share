using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace SwiftShare;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceItem> _devices = new();
    private BluetoothListener? _listener;
    private BluetoothClient? _activeClient;
    private CancellationTokenSource? _receiveCancellation;
    private AppUpdate? _availableUpdate;
    private bool _updateBusy;

    public MainWindow()
    {
        InitializeComponent();
        FlowDirection = AppSettings.Current.Language == "fa"
            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        DevicesList.ItemsSource = _devices;
        Loaded += async (_, _) =>
        {
            AppVersionText.Text = T("Swift Share · نسخه ", "Swift Share · v") + UpdateManager.CurrentVersion;
            UpdateStatusText.Text = T("نسخه فعلی: ", "Current version: ") + UpdateManager.CurrentVersion;
            ReceiveFolderHintText.Text = T("محل ذخیره: ", "Save location: ") + AppSettings.Current.SaveFolder;
            await RefreshDevicesAsync();
            if (AppSettings.Current.AutoCheckUpdates)
                CheckUpdates_Click(this, new RoutedEventArgs());
        };
        Closed += (_, _) => StopReceiving();
    }

    private static string T(string fa, string en) => AppSettings.Current.Language == "en" ? en : fa;

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var settings = new SettingsWindow { Owner = this };
        settings.ShowDialog();
        FlowDirection = AppSettings.Current.Language == "fa"
            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (AppSettings.Current.Language == "en")
            AppVersionText.Text = "Swift Share · v" + UpdateManager.CurrentVersion;
        else
            AppVersionText.Text = "Swift Share · نسخه " + UpdateManager.CurrentVersion;
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e) => await RefreshDevicesAsync();

    private async Task RefreshDevicesAsync()
    {
        BluetoothStatus.Text = T("در حال خواندن دستگاه‌های جفت‌شده…", "Loading paired devices…");
        StatusText.Text = T("در حال بررسی دستگاه‌های بلوتوث…", "Checking Bluetooth devices…");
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
            BluetoothStatus.Text = found.Length == 0 ? T("دستگاه جفت‌شده‌ای وجود ندارد.", "No paired devices found.") : found.Length + " دستگاه جفت‌شده";
            StatusText.Text = found.Length == 0
                ? T("ابتدا گوشی و رایانه را از تنظیمات بلوتوث Pair کنید.", "Pair your phone and PC in Bluetooth settings first.")
                : T("بلوتوث آماده است. یک دستگاه را برای ارسال انتخاب کنید.", "Bluetooth is ready. Select a device to send a file.");
        }
        catch (Exception error)
        {
            BluetoothStatus.Text = T("وضعیت نامشخص", "Status unavailable");
            StatusText.Text = "خواندن دستگاه‌ها ناموفق بود: " + error.Message;
        }
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesList.SelectedItem is not DeviceItem target)
        {
            StatusText.Text = T("ابتدا یک دستگاه جفت‌شده را انتخاب کنید.", "Select a paired device first.");
            return;
        }
        var dialog = new OpenFileDialog { Title = T("انتخاب فایل برای ارسال", "Choose a file to send"), CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;

        SendButton.IsEnabled = false;
        TransferProgress.Value = 0;
        StatusText.Text = T("در حال اتصال امن به ", "Connecting securely to ") + target.Name + "…";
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
            StatusText.Text = T("فایل با موفقیت ارسال شد و صحت آن در مقصد تأیید شد.", "File sent successfully and verified by the receiver.");
        }
        catch (Exception error)
        {
            StatusText.Text = T("ارسال ناموفق بود: ", "Send failed: ") + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SendButton.IsEnabled = true; }
    }

    private async void Receive_Click(object sender, RoutedEventArgs e)
    {
        if (_listener is not null)
        {
            StopReceiving();
            StatusText.Text = T("دریافت متوقف شد.", "Receiving stopped.");
            return;
        }
        try
        {
            var listener = new BluetoothListener(TransferProtocol.ServiceUuid) { ServiceName = "Swift Share" };
            listener.Start();
            _listener = listener;
            _receiveCancellation = new CancellationTokenSource();
            ReceiveButton.Content = T("توقف دریافت", "Stop receiving");
            StatusText.Text = "در انتظار اتصال امن دستگاه جفت‌شده…";
            BluetoothStatus.Text = T("آماده دریافت", "Ready to receive");
            TransferProgress.Value = 0;
            await ReceiveLoopAsync(listener, _receiveCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = T("دریافت متوقف شد.", "Receiving stopped.");
        }
        catch (Exception error)
        {
            if (_receiveCancellation?.IsCancellationRequested == true)
                StatusText.Text = T("دریافت متوقف شد.", "Receiving stopped.");
            else
            {
                StatusText.Text = T("شروع دریافت ناموفق بود: ", "Could not start receiving: ") + error.Message;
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
                        StatusText.Text = T("درخواست دریافت از ", "Incoming request from ") + remoteName + T(" رد شد.", " was rejected.");
                        continue;
                    }

                    StatusText.Text = T("در حال دریافت و بررسی صحت فایل از ", "Receiving and verifying a file from ") + remoteName + "…";
                    using var stream = client.GetStream();
                    var path = await Task.Run(
                        () => TransferProtocol.ReceiveFileAsync(stream, progress, token, AppSettings.Current.SaveFolder),
                        token);
                    StatusText.Text = T("فایل ذخیره و صحت آن تأیید شد: ", "File saved and verified: ") + path;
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
        ReceiveButton.Content = T("شروع دریافت", "Start receiving");
        if (IsLoaded) BluetoothStatus.Text = T("آماده", "Ready");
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
                UpdateStatusText.Text = T("در حال بررسی نسخه جدید در گیت‌هاب…", "Checking GitHub for updates…");
                var update = await UpdateManager.CheckForUpdateAsync(UpdateManager.CurrentVersion);
                if (update is null)
                {
                    UpdateStatusText.Text = T("برنامه به‌روز است · نسخه ", "App is up to date · version ") + UpdateManager.CurrentVersion;
                    UpdateButton.Content = T("بررسی به‌روزرسانی", "Check for updates");
                    return;
                }

                _availableUpdate = update;
                UpdateStatusText.Text = T("نسخه ", "Version ") + update.Version + T(" موجود است. ", " is available. ") + update.Notes;
                UpdateButton.Content = T("دانلود و نصب نسخه ", "Download and install v") + update.Version;
                return;
            }

            UpdateStatusText.Text = T("در حال دانلود و بررسی صحت فایل نسخه ", "Downloading and verifying v") + _availableUpdate.Version + "…";
            var updateVersion = _availableUpdate.Version;
            var isDownloading = true;
            var progress = new Progress<double>(value =>
            {
                if (isDownloading && _availableUpdate?.Version == updateVersion)
                    UpdateStatusText.Text = T("دانلود و بررسی صحت فایل: ", "Downloading and verifying: ") + (value * 100).ToString("0") + "%";
            });
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(_availableUpdate, installer, progress);
            isDownloading = false;

            UpdateStatusText.Text = T("دانلود و بررسی صحت کامل شد؛ در حال آماده‌سازی نصب…", "Download verified; preparing installation…");
            UpdateManager.LaunchWindowsUpdater(installer);
            Application.Current.Shutdown();
        }
        catch (Exception error)
        {
            UpdateStatusText.Text = T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message;
            _availableUpdate = null;
            UpdateButton.Content = T("تلاش دوباره برای به‌روزرسانی", "Retry update");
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
