using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Windows;

namespace SwiftShare;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceItem> _devices = new();
    private BluetoothListener? _listener;
    private CancellationTokenSource? _receiveCancellation;

    public MainWindow()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _devices;
        Loaded += async (_, _) => await RefreshDevicesAsync();
        Closed += (_, _) => StopReceiving();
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
        StatusText.Text = "در حال اتصال به " + target.Name + "…";
        var progress = new Progress<double>(value => TransferProgress.Value = value * 100);
        try
        {
            await Task.Run(async () =>
            {
                using var client = new BluetoothClient();
                client.Authenticate = true;
                client.Connect(target.Address, TransferProtocol.ServiceUuid);
                using var stream = client.GetStream();
                await TransferProtocol.SendFileAsync(stream, dialog.FileName, progress, CancellationToken.None);
            });
            StatusText.Text = "فایل با موفقیت به " + target.Name + " ارسال و تأیید شد.";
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
            StatusText.Text = "در انتظار اتصال دستگاه جفت‌شده…";
            BluetoothStatus.Text = "آماده دریافت";
            TransferProgress.Value = 0;
            await ReceiveLoopAsync(listener, _receiveCancellation.Token);
        }
        catch (OperationCanceledException) { StatusText.Text = "دریافت متوقف شد."; }
        catch (Exception error)
        {
            StatusText.Text = "شروع دریافت ناموفق بود: " + error.Message;
            MessageBox.Show(this, error.Message, "Swift Share", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { StopReceiving(); }
    }

    private async Task ReceiveLoopAsync(BluetoothListener listener, CancellationToken token)
    {
        var progress = new Progress<double>(value => TransferProgress.Value = value * 100);
        while (!token.IsCancellationRequested)
        {
            using var client = await listener.AcceptBluetoothClientAsync();
            using var stream = client.GetStream();
            StatusText.Text = "در حال دریافت فایل…";
            try
            {
                var path = await TransferProtocol.ReceiveFileAsync(stream, progress, token);
                StatusText.Text = "فایل ذخیره شد: " + path;
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                StatusText.Text = "دریافت این فایل ناموفق بود: " + error.Message;
            }
        }
    }

    private void StopReceiving()
    {
        _receiveCancellation?.Cancel();
        _receiveCancellation?.Dispose();
        _receiveCancellation = null;
        try { _listener?.Stop(); _listener?.Dispose(); } catch { }
        _listener = null;
        ReceiveButton.Content = "شروع دریافت";
        if (IsLoaded) BluetoothStatus.Text = "آماده";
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
