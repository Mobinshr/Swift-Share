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

internal sealed record SharedFileMessage(string Name, string Kind, string Details, string Glyph, string Path);

public sealed partial class MainWindow : Window
{
    private readonly ObservableCollection<WifiPeer> _wifiDevices = new();
    private readonly ObservableCollection<SharedFileMessage> _incomingShares = new();
    private readonly List<ChatConversationMessage> _chatMessages = new();
    private readonly AppPreferences _preferences;
    private readonly DispatcherQueueTimer _updateTimer;
    private readonly DispatcherQueueTimer _updateBlinkTimer;
    private readonly DispatcherQueueTimer _wifiDiscoveryTimer;
    private bool _updateBlinkPhase;

    private string[] _pendingWifiFiles = Array.Empty<string>();
    private bool _sendQueuePausedByUser;
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeWifiClient;
    private TcpClient? _activeSendWifiClient;
    private CancellationTokenSource? _wifiCancellation;
    private CancellationTokenSource? _routeRecoveryCts;
    private CancellationTokenSource? _sendCancellation;
    private byte[]? _wifiInvitationSecret;
    private string _currentInvitation = "";
    private bool _showGroupInvitation;
    private bool _updateBusy;
    private bool _isDiscovering;
    private bool _startingWifiServices;
    private bool _wifiConnectionRequested;
    private IPAddress? _activeWifiBindAddress;
    private string? _activeWifiInterfaceId;
    private bool _isStarted;
    private bool _updateAvailable;
    private bool _chatSending;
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
        appWindow.Resize(new SizeInt32(1160, 720));
        _preferences = preferences;
        MainContentGrid.SizeChanged += MainContentGrid_SizeChanged;
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();

        GroupDevicesList.ItemsSource = _wifiDevices;
        IncomingShareList.ItemsSource = _incomingShares;
        VersionText.Text = "v" + UpdateManager.CurrentVersion;

        _wifiDiscoveryTimer = DispatcherQueue.CreateTimer();
        _wifiDiscoveryTimer.Interval = TimeSpan.FromSeconds(20);
        _wifiDiscoveryTimer.IsRepeating = true;
        _wifiDiscoveryTimer.Tick += async (_, _) =>
        {
            if (_isDiscovering || _sendCancellation is not null) return;
            if (WifiServiceActivationPolicy.ShouldDiscoverPeers(
                    _wifiConnectionRequested, AreWifiServicesReady))
            {
                await DiscoverPairedWifiPeersAsync(updateStatus: false);
            }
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
            _wifiConnectionRequested = false;
            CancelActiveSend();
            StopWifiReceiving();
        };
    }

    private void MainContentGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 920;
        if (compact)
        {
            MainContentGrid.RowSpacing = 20;
            MainContentGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            MainContentGrid.ColumnDefinitions[1].Width = new GridLength(0);
            MainContentGrid.ColumnSpacing = 0;
            Grid.SetColumn(TransferPanel, 0);
            Grid.SetRow(TransferPanel, 1);
            Grid.SetColumn(ConversationPanel, 0);
            Grid.SetColumnSpan(ConversationPanel, 1);
            Grid.SetRow(ConversationPanel, 2);
        }
        else
        {
            MainContentGrid.RowSpacing = 18;
            MainContentGrid.ColumnDefinitions[0].Width = new GridLength(1.12, GridUnitType.Star);
            MainContentGrid.ColumnDefinitions[1].Width = new GridLength(0.88, GridUnitType.Star);
            MainContentGrid.ColumnSpacing = 20;
            Grid.SetColumn(TransferPanel, 1);
            Grid.SetRow(TransferPanel, 0);
            Grid.SetColumn(ConversationPanel, 0);
            Grid.SetColumnSpan(ConversationPanel, 2);
            Grid.SetRow(ConversationPanel, 1);
        }
    }

    private void ApplyLanguageToUi()
    {
        var english = AppLocalization.CurrentLanguage == "en";
        RootGrid.FlowDirection = english ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        HeaderTagline.Text = english ? "DIRECT • PRIVATE • FAST" : "مستقیم • خصوصی • سریع";
        ToolTipService.SetToolTip(SettingsButton, english ? "Settings" : "تنظیمات");
        ToolTipService.SetToolTip(ChatOpenButton, english ? "Open conversation" : "گفت‌وگو");
        ChatPageTitle.Text = english ? "Conversation" : "گفت‌وگو";
        ChatInputText.PlaceholderText = english ? "Write a message…" : "پیامت را بنویس…";
        ChatSendButton.Content = english ? "Send" : "ارسال";
        ChatStatusText.Text = english
            ? "Messages are exchanged only between paired devices."
            : "پیام‌ها فقط بین دستگاه‌های جفت‌شده ردوبدل می‌شوند.";
        ChatAttachButton.Content = "📎";
        ConnectionTitleText.Text = english ? "Direct connection" : "اتصال مستقیم";
        ConnectionSubtitleText.Text = english
            ? "Connect the phone and PC through the phone's Wi-Fi hotspot."
            : "گوشی و رایانه را از طریق هات‌اسپات گوشی به هم وصل کن.";
        ConnectionHintText.Text = english
            ? "The phone must host the Wi-Fi hotspot for transfers."
            : "برای اتصال، ابتدا گوشی باید هات‌اسپات را میزبانی کند.";
        DevicesSubtitleText.Text = english
            ? "Trusted devices for sending and receiving"
            : "دستگاه‌های مورداعتماد برای ارسال و دریافت";
        TransferStateLabelText.Text = english ? "Transfer status" : "وضعیت انتقال";
        EncryptedBadgeText.Text = english ? "Unencrypted" : "بدون رمزنگاری";
        SecuritySubtitleText.Text = english
            ? "Current transport protection"
            : "وضعیت رمزنگاری مسیر انتقال";
        CreateGroupButton.Content = english ? "Create group" : "ایجاد گروه";
        JoinGroupButton.Content = english ? "Join group" : "پیوستن به گروه";
        DevicesTitleText.Text = english ? "Paired devices" : "دستگاه‌های جفت‌شده";
        EmptyWifiDevicesText.Text = english
            ? "After pairing, the destination device appears here."
            : "پس از جفت‌سازی، دستگاه مقصد اینجا نمایش داده می‌شود.";
        RefreshDevicesButton.Content = english ? "Search again" : "جست‌وجوی دوباره";
        TransferTitleText.Text = english ? "File transfer" : "انتقال فایل";
        TransferSubtitleText.Text = english
            ? "Direct TCP transfers without network encryption."
            : "ارسال مستقیم TCP بین دستگاه‌های جفت‌شده، بدون رمزنگاری شبکه.";
        SendButton.Content = english ? "Choose files and send" : "انتخاب فایل و ارسال";
        CancelTransferButton.Content = english ? "Cancel transfer" : "لغو ارسال";
        ConversationTitleText.Text = english ? "Share conversation" : "مکالمهٔ اشتراک‌گذاری";
        ConversationSubtitleText.Text = english
            ? "Files received from the connected device appear here. Select a file to open it."
            : "فایل‌هایی که دستگاه مقابل می‌فرستد اینجا نمایش داده می‌شوند؛ برای بازکردن، روی فایل بزن.";
        ConversationEmptyText.Text = english
            ? "No files received yet. Incoming files will appear here as messages."
            : "هنوز فایلی دریافت نشده است. پس از ارسال طرف مقابل، پیام فایل اینجا ظاهر می‌شود.";
        ConversationEmptyText.Visibility = _incomingShares.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        IncomingShareCountText.Text = english ? $"{_incomingShares.Count} files" : $"{_incomingShares.Count} فایل";
        SecurityTitleText.Text = english ? "Connection warning" : "هشدار امنیت اتصال";
        SecurityDetailsText.Text = english
            ? "Wi-Fi filenames and file contents are sent in plaintext. Other devices on the hotspot may inspect or alter the traffic. Pairing records are also stored unencrypted locally. Use only a private hotspot and do not send sensitive files."
            : "نام و محتوای فایل‌ها روی Wi-Fi بدون رمزنگاری ارسال می‌شود. دستگاه‌های دیگر روی هات‌اسپات ممکن است ترافیک را ببینند یا تغییر دهند. اطلاعات جفت‌شده نیز روی دستگاه رمزنگاری نمی‌شود؛ فقط از هات‌اسپات خصوصی استفاده کن و فایل حساس نفرست.";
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


}
