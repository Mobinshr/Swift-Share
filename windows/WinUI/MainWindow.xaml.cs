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
    private readonly DispatcherQueueTimer _wifiDiscoveryTimer;
    private readonly DispatcherQueueTimer _snowTimer;
    private readonly List<SnowflakeVisual> _snowflakes = new();
    private readonly Random _snowRandom = new();
    private Border? _snowBase;
    private Ellipse? _snowball;
    private double _snowDepth;
    private double _snowballSize;
    private Point _snowballCenter;
    private bool _snowPointerCaptured;
    private uint _snowPointerId;
    private Point _lastSnowPoint;
    private bool _updateBlinkPhase;
    private bool _chatBlinkPhase;
    private bool _hasUnreadChatMessages;
    private bool? _mainContentUsesCompactLayout;

    private sealed class SnowflakeVisual
    {
        public Ellipse Shape { get; set; } = new();
        public double NormalizedX { get; set; }
        public double Y { get; set; }
        public double Speed { get; set; }
    }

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
        _snowTimer.Interval = TimeSpan.FromMilliseconds(75);
        _snowTimer.IsRepeating = true;
        _snowTimer.Tick += (_, _) => UpdateSnowEffectFrame();
        SnowOverlayCanvas.SizeChanged += SnowOverlayCanvas_SizeChanged;
        MainContentScrollViewer.SizeChanged += MainContentScrollViewer_SizeChanged;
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
            AttachSoftButtonInteractions(RootGrid);
            ConfigureSnowEffect(_preferences.SnowEffectEnabled);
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
            _chatBlinkTimer.Stop();
            _snowTimer.Stop();
            ReleaseTransferExecutionStateOnClose();
            _wifiConnectionRequested = false;
            CancelActiveSend();
            StopWifiReceiving();
        };
    }


    private void ConfigureSnowEffect(bool enabled)
    {
        if (!enabled)
        {
            _snowTimer.Stop();
            SnowOverlayCanvas.Visibility = Visibility.Collapsed;
            SnowOverlayCanvas.Children.Clear();
            _snowflakes.Clear();
            _snowBase = null;
            _snowball = null;
            _snowDepth = 0;
            _snowballSize = 0;
            _snowPointerCaptured = false;
            return;
        }

        SnowOverlayCanvas.Visibility = Visibility.Visible;
        EnsureSnowVisuals();
        if (SnowOverlayCanvas.ActualWidth > 1)
            _snowTimer.Start();
    }

    private void EnsureSnowVisuals()
    {
        if (!_preferences.SnowEffectEnabled || SnowOverlayCanvas.ActualWidth <= 1 ||
            SnowOverlayCanvas.ActualHeight <= 1)
            return;

        if (_snowBase is null)
        {
            _snowBase = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(242, 240, 248, 255)),
                CornerRadius = new CornerRadius(12, 12, 2, 2),
                IsHitTestVisible = false
            };
            SnowOverlayCanvas.Children.Add(_snowBase);
        }

        while (_snowflakes.Count < 16)
        {
            var radius = 2.0 + _snowRandom.NextDouble() * 2.0;
            var flake = new SnowflakeVisual
            {
                Shape = new Ellipse
                {
                    Width = radius,
                    Height = radius,
                    Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(205, 255, 255, 255)),
                    IsHitTestVisible = false
                },
                NormalizedX = _snowRandom.NextDouble(),
                Y = _snowRandom.NextDouble() * SnowOverlayCanvas.ActualHeight,
                Speed = 0.7 + _snowRandom.NextDouble() * 1.5
            };
            _snowflakes.Add(flake);
            SnowOverlayCanvas.Children.Add(flake.Shape);
        }

        if (_snowball is null)
        {
            _snowball = new Ellipse
            {
                Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(250, 247, 252, 255)),
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(190, 255, 255, 255)),
                StrokeThickness = 1,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            SnowOverlayCanvas.Children.Add(_snowball);
        }

        UpdateSnowVisuals();
    }

    private void UpdateSnowEffectFrame()
    {
        if (!_preferences.SnowEffectEnabled)
            return;

        EnsureSnowVisuals();
        var width = SnowOverlayCanvas.ActualWidth;
        var height = SnowOverlayCanvas.ActualHeight;
        if (width <= 1 || height <= 1)
            return;

        _snowDepth = Math.Min(18, _snowDepth + 0.024);
        foreach (var flake in _snowflakes)
        {
            flake.Y += flake.Speed;
            if (flake.Y > height)
            {
                flake.Y = -_snowRandom.NextDouble() * height * 0.22;
                flake.NormalizedX = _snowRandom.NextDouble();
            }
            Canvas.SetLeft(flake.Shape, Math.Clamp(flake.NormalizedX * width, 0, Math.Max(0, width - flake.Shape.Width)));
            Canvas.SetTop(flake.Shape, flake.Y);
        }

        UpdateSnowVisuals();
    }

    private void UpdateSnowVisuals()
    {
        var width = SnowOverlayCanvas.ActualWidth;
        var height = SnowOverlayCanvas.ActualHeight;
        if (width <= 1 || height <= 1)
            return;

        if (_snowBase is not null)
        {
            _snowBase.Width = width;
            _snowBase.Height = _snowDepth;
            Canvas.SetLeft(_snowBase, 0);
            Canvas.SetTop(_snowBase, height - _snowDepth);
        }

        if (_snowball is not null && _snowball.Visibility == Visibility.Visible)
        {
            var diameter = Math.Max(8, _snowballSize);
            _snowball.Width = diameter;
            _snowball.Height = diameter;
            Canvas.SetLeft(_snowball, Math.Clamp(_snowballCenter.X - diameter / 2, 0, Math.Max(0, width - diameter)));
            Canvas.SetTop(_snowball, Math.Clamp(_snowballCenter.Y - diameter / 2, 0, Math.Max(0, height - diameter)));
        }
    }

    private void SnowOverlayCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled)
            return;
        EnsureSnowVisuals();
        UpdateSnowVisuals();
        if (SnowOverlayCanvas.ActualWidth > 1)
            _snowTimer.Start();
    }

    private void SnowOverlayCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled)
            return;

        _snowPointerId = e.Pointer.PointerId;
        _lastSnowPoint = e.GetCurrentPoint(SnowOverlayCanvas).Position;
        _snowPointerCaptured = SnowOverlayCanvas.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void SnowOverlayCanvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured || e.Pointer.PointerId != _snowPointerId)
            return;

        var position = e.GetCurrentPoint(SnowOverlayCanvas).Position;
        var deltaX = position.X - _lastSnowPoint.X;
        var deltaY = position.Y - _lastSnowPoint.Y;
        if (Math.Abs(deltaX) > Math.Abs(deltaY) * 1.2 && Math.Abs(deltaX) > 1)
        {
            _snowballSize = Math.Min(34, _snowballSize + Math.Abs(deltaX) * 0.065);
            _snowballCenter = position;
            if (_snowball is not null)
                _snowball.Visibility = Visibility.Visible;
            _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaX) * 0.025);
        }
        else if (deltaY < -1 || Math.Abs(deltaY) > Math.Abs(deltaX) * 1.2)
        {
            _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaY) * 0.18);
            _snowballSize = 0;
            if (_snowball is not null)
                _snowball.Visibility = Visibility.Collapsed;
        }

        _lastSnowPoint = position;
        UpdateSnowVisuals();
        e.Handled = true;
    }

    private void SnowOverlayCanvas_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured || e.Pointer.PointerId != _snowPointerId)
            return;
        _snowPointerCaptured = false;
        SnowOverlayCanvas.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void MainContentScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Base the breakpoint on the stable viewport, not the content grid whose
        // own column changes can alter its measured width and cause layout oscillation.
        var viewportWidth = e.NewSize.Width;
        if (!double.IsFinite(viewportWidth) || viewportWidth <= 0)
            return;

        var contentWidth = Math.Min(1220d, Math.Max(0d, viewportWidth - 52d));
        MainContentGrid.Width = contentWidth;

        var compact = contentWidth < 920d;
        if (_mainContentUsesCompactLayout == compact)
            return;

        _mainContentUsesCompactLayout = compact;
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
        ToolTipService.SetToolTip(SettingsButton, english ? "Settings" : "تنظیمات");
        ToolTipService.SetToolTip(ChatOpenButton, english ? "Open conversation" : "گفت‌وگو");
        ChatPageTitle.Text = english ? "Conversation" : "گفت‌وگو";
        ChatInputText.PlaceholderText = english ? "Write a message…" : "پیامت را بنویس…";
        ConnectionTitleText.Text = english ? "Direct connection" : "اتصال مستقیم";
        TransferStateLabelText.Text = english ? "Transfer status" : "وضعیت انتقال";
        EncryptedBadgeText.Text = english ? "Unencrypted" : "بدون رمزنگاری";
        CreateGroupButton.Content = english ? "Create group" : "ایجاد گروه";
        JoinGroupButton.Content = english ? "Join group" : "پیوستن به گروه";
        DevicesTitleText.Text = english ? "Paired devices" : "دستگاه‌های جفت‌شده";
        EmptyWifiDevicesText.Text = english
            ? "After pairing, the destination device appears here."
            : "پس از جفت‌سازی، دستگاه مقصد اینجا نمایش داده می‌شود.";
        RefreshDevicesButton.Content = english ? "Search again" : "جست‌وجوی دوباره";
        TransferTitleText.Text = english ? "File transfer" : "انتقال فایل";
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
        SecurityTitleText.Text = english ? "Connection warning" : "هشدار امنیت اتصال";
        SecurityDetailsText.Text = english
            ? "Wi-Fi traffic is unencrypted. Use a private hotspot only."
            : "انتقال Wi-Fi رمزنگاری نمی‌شود؛ فقط از هات‌اسپات خصوصی استفاده کن.";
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
