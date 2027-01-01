using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Path = System.IO.Path;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using QRCoder;
using SwiftShare;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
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
using Windows.Foundation;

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
    private readonly DispatcherQueueTimer _chatBlinkTimer;
    private readonly DispatcherQueueTimer _greetingTimer;
    private readonly DispatcherQueueTimer _wifiDiscoveryTimer;
    private readonly DispatcherQueueTimer _disconnectNoticeTimer;
    private static readonly string[] HourlyGreetings =
    {
        "Still up? Take it easy!",
        "Hope your night is peaceful!",
        "Quiet hours, what are you up to!",
        "A new day is getting closer!",
        "Ready for a fresh start!",
        "Good morning!",
        "Rise and shine!",
        "How's your morning going!",
        "Have a wonderful morning!",
        "What's on your agenda today!",
        "Take a little break!",
        "How is your day going!",
        "Enjoy your day!",
        "How's everything going!",
        "What are you working on!",
        "Hope your afternoon is going well!",
        "How has your day been!",
        "Good evening!",
        "How are you doing tonight!",
        "What are you up to this evening!",
        "Time to slow down a little!",
        "How was your day!",
        "Have a peaceful night!",
        "Sweet dreams!"
    };
    private int _lastGreetingHour = -1;
    private bool _isWindowActive = true;
    private bool _updateBlinkPhase;
    private bool _chatBlinkPhase;
    private bool _hasUnreadChatMessages;

    private string[] _pendingWifiFiles = Array.Empty<string>();
    private bool _sendQueuePausedByUser;
    private TcpListener? _wifiListener;
    private UdpClient? _wifiDiscoveryServer;
    private TcpClient? _activeSendWifiClient;
    private readonly ConcurrentDictionary<TcpClient, byte> _incomingWifiClients = new();
    private readonly SemaphoreSlim _incomingTransferSemaphore = new(1, 1);
    private CancellationTokenSource? _wifiCancellation;
    private CancellationTokenSource? _routeRecoveryCts;
    private CancellationTokenSource? _sendCancellation;
    private CancellationTokenSource? _groupActionCancellation;
    private TcpClient? _activeGroupJoinClient;
    private bool _groupActionInProgress;
    private byte[]? _wifiInvitationSecret;
    private string _currentInvitation = "";
    private bool _showGroupInvitation;
    private bool _updateBusy;
    private bool _isDiscovering;
    private bool _startingWifiServices;
    private bool _wifiConnectionRequested;
    private IPAddress? _activeWifiBindAddress;
    private string? _activeWifiInterfaceId;
    private readonly Dictionary<string, RecentWifiPeerObservation> _recentlyConfirmedWifiPeers =
        new(StringComparer.Ordinal);
    private static readonly TimeSpan RecentlyConfirmedWifiPeerLifetime = TimeSpan.FromSeconds(90);

    private sealed record RecentWifiPeerObservation(
        WifiPeer Peer,
        IPAddress LocalAddress,
        DateTime LastSeenUtc);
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
        RootGrid.AddHandler(
            UIElement.PointerPressedEvent,
            new PointerEventHandler(RootGrid_PointerPressed),
            true);
        RootGrid.AddHandler(
            UIElement.PointerMovedEvent,
            new PointerEventHandler(RootGrid_PointerMoved),
            true);
        RootGrid.AddHandler(
            UIElement.PointerReleasedEvent,
            new PointerEventHandler(RootGrid_PointerReleased),
            true);
        var windowId = Win32Interop.GetWindowIdFromWindow(
            WinRT.Interop.WindowNative.GetWindowHandle(this));
        var appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Title = "Swift Share";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "SwiftShare.ico");
        if (File.Exists(iconPath))
            appWindow.SetIcon(iconPath);
        appWindow.Resize(new SizeInt32(1160, 720));
        _preferences = preferences;
        _snowTimer = DispatcherQueue.CreateTimer();
        _snowTimer.Interval = TimeSpan.FromMilliseconds(16);
        _snowTimer.IsRepeating = true;
        _snowTimer.Tick += (_, _) => UpdateSnowEffectFrame();
        Activated += (_, args) =>
        {
            _isWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
            if (!_isWindowActive)
            {
                _snowTimer.Stop();
            }
            else if (ShouldShowSnowfall && SnowOverlayCanvas.ActualWidth > 1)
            {
                _snowLastFrameUtc = DateTime.UtcNow;
                _snowTimer.Start();
            }
        };
        SnowOverlayCanvas.SizeChanged += SnowOverlayCanvas_SizeChanged;
        ConnectionCardBorder.SizeChanged += (_, _) => UpdateSnowVisuals();
        MainContentScrollViewer.SizeChanged += MainContentScrollViewer_SizeChanged;
        AttachAutoHideScrollBar(MainContentScrollViewer, MainContentOverlayScrollBar);
        _preferences.PreferredTransport = "wifi";
        _preferences.Save();

        GroupDevicesList.ItemsSource = _wifiDevices;
        IncomingShareList.ItemsSource = _incomingShares;

        _disconnectNoticeTimer = DispatcherQueue.CreateTimer();
        _disconnectNoticeTimer.Interval = TimeSpan.FromSeconds(6);
        _disconnectNoticeTimer.IsRepeating = false;
        _disconnectNoticeTimer.Tick += (_, _) =>
        {
            _disconnectNoticeTimer.Stop();
            DisconnectNoticePopup.Visibility = Visibility.Collapsed;
        };

        _wifiDiscoveryTimer = DispatcherQueue.CreateTimer();
        _wifiDiscoveryTimer.Interval = TimeSpan.FromSeconds(20);
        _wifiDiscoveryTimer.IsRepeating = true;
        _wifiDiscoveryTimer.Tick += async (_, _) =>
        {
            if (!_preferences.AutoDiscoverDevices || _isDiscovering || _sendCancellation is not null) return;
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
        _chatBlinkTimer = DispatcherQueue.CreateTimer();
        _chatBlinkTimer.Interval = TimeSpan.FromMilliseconds(620);
        _chatBlinkTimer.IsRepeating = true;
        _chatBlinkTimer.Tick += (_, _) =>
        {
            _chatBlinkPhase = !_chatBlinkPhase;
            ChatUnreadHalo.Opacity = !_hasUnreadChatMessages
                ? 0
                : _chatBlinkPhase ? 0.48 : 0.04;
        };
        _greetingTimer = DispatcherQueue.CreateTimer();
        _greetingTimer.Interval = TimeSpan.FromMinutes(1);
        _greetingTimer.IsRepeating = true;
        _greetingTimer.Tick += (_, _) => UpdateHourlyGreeting();
        ApplyLanguageToUi();
        UpdateHourlyGreeting();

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
            AttachSoftButtonInteractions(RootGrid);
            ConfigureSnowEffect(_preferences.SnowEffectEnabled);
            ApplyTransferDetailsVisibility();
            _greetingTimer.Start();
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
            DisposeAutoHideScrollBars();
            NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            _wifiDiscoveryTimer.Stop();
            _updateTimer.Stop();
            _updateBlinkTimer.Stop();
            _chatBlinkTimer.Stop();
            _greetingTimer.Stop();
            _snowTimer.Stop();
            _disconnectNoticeTimer.Stop();
            try { _groupActionCancellation?.Cancel(); } catch { }
            try { _activeGroupJoinClient?.Close(); } catch { }
            ReleaseTransferExecutionStateOnClose();
            _wifiConnectionRequested = false;
            CancelActiveSend();
            StopWifiReceiving();
        };
    }


    private void UpdateHourlyGreeting()
    {
        var hour = DateTime.Now.Hour;
        if (hour == _lastGreetingHour)
            return;

        _lastGreetingHour = hour;
        HourlyGreetingText.Text = HourlyGreetings[hour];
    }

    private void MainContentScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var viewportWidth = e.NewSize.Width;
        if (!double.IsFinite(viewportWidth) || viewportWidth <= 0)
            return;

        MainContentGrid.Width = Math.Min(860d, Math.Max(0d, viewportWidth - 48d));
        UpdateSnowVisuals();
    }

    private void ApplyLanguageToUi()
    {
        var english = AppLocalization.CurrentLanguage == "en";
        RootGrid.FlowDirection = english ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        ToolTipService.SetToolTip(SettingsButton, english ? "Settings" : "تنظیمات");
        ToolTipService.SetToolTip(ChatOpenButton, english ? "Open conversation" : "گفت‌وگو");
        ChatPageTitle.Text = english ? "Conversation" : "گفت‌وگو";
        ChatInputText.PlaceholderText = english ? "Write a message…" : "پیامت را بنویس…";
        ConnectionTitleText.Text = english ? "Direct connection" : "اتصال مستقیم";
        CreateGroupButton.Content = english ? "Create group" : "ایجاد گروه";
        JoinGroupButton.Content = english ? "Join group" : "پیوستن به گروه";
        CancelGroupActionButton.Content = english ? "Cancel connection" : "لغو اتصال";
        DisconnectButton.Content = english ? "Disconnect" : "قطع اتصال";
        DevicesTitleText.Text = english ? "Paired devices" : "دستگاه‌های جفت‌شده";
        EmptyWifiDevicesText.Text = english
            ? "After pairing, the destination device appears here."
            : "پس از جفت‌سازی، دستگاه مقصد اینجا نمایش داده می‌شود.";
        RefreshDevicesButton.Content = english ? "Search again" : "جست‌وجوی دوباره";
        TransferQueueText.Text = english ? "File 1 of 1" : "فایل ۱ از ۱";
        TransferEtaText.Text = "";
        TransferActivityText.Text = "";
        SendButton.Content = english ? "Choose files and send" : "انتخاب فایل و ارسال";
        CancelTransferButton.Content = english ? "Cancel transfer" : "لغو ارسال";
        ConversationTitleText.Text = english ? "Share conversation" : "مکالمهٔ اشتراک‌گذاری";
        ConversationEmptyText.Text = english
            ? "No files received yet."
            : "هنوز فایلی دریافت نشده است.";
        ConversationEmptyText.Visibility = _incomingShares.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        IncomingShareCountText.Text = english ? $"{_incomingShares.Count} files" : $"{_incomingShares.Count} فایل";
        InvitationCopyButton.Content = english ? "Copy invitation" : "کپی کد دعوت";
        RefreshUpdateIndicator();
        GroupConnectionStatus.Text = english
            ? "Ready to connect."
            : "آماده اتصال";
        StatusText.Text = english ? "Waiting for a paired device…" : "در انتظار دستگاه جفت‌شده…";
        WifiStatusText.Text = "";
        if (!string.IsNullOrWhiteSpace(_currentInvitation))
        {
            GroupQrInstructions.Text = english
                ? "Scan this code with Swift Share on the phone."
                : "این کد را با گوشی و برنامه Swift Share اسکن کن.";
        }
        else
        {
            GroupQrInstructions.Text = english
                ? "Connect to the phone hotspot and scan the invitation."
                : "به هات‌اسپات گوشی وصل شو و کد دعوت را اسکن کن.";
        }
    }


}
