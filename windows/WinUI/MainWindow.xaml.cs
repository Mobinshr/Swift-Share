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
    private readonly List<SnowBurstVisual> _snowBurstParticles = new();
    private readonly List<SnowballVisual> _snowballs = new();
    private readonly Random _snowRandom = new();
    private Border? _snowBase;
    private SnowballVisual? _buildingSnowball;
    private SnowballVisual? _heldSnowball;
    private double _snowDepth;
    private bool _snowPointerCaptured;
    private uint _snowPointerId;
    private Point _lastSnowPoint;
    private Point _lastSnowHoverPoint;
    private bool _hasLastSnowHoverPoint;
    private Point _snowGestureStart;
    private Point _snowHoldOffset;
    private Point _snowGestureLatestPoint;
    private Point _snowPointerVelocity;
    private DateTime _snowGestureStartedUtc;
    private DateTime _snowLastMoveUtc;
    private DateTime _snowLastFrameUtc;
    private bool _snowflakesInitialized;
    private SnowGestureMode _snowGestureMode;
    private bool _isWindowActive = true;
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

    private enum SnowGestureMode
    {
        None,
        Pending,
        Rolling,
        Clearing,
        Holding
    }

    private sealed class SnowBurstVisual
    {
        public Ellipse Shape { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public double Life { get; set; }
    }

    private sealed class SnowballVisual
    {
        public Ellipse Shape { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
        public double Radius { get; set; }
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public bool IsFlying { get; set; }
        public bool IsOnSnowPile { get; set; }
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
        _snowTimer.Interval = TimeSpan.FromMilliseconds(33);
        _snowTimer.IsRepeating = true;
        _snowTimer.Tick += (_, _) => UpdateSnowEffectFrame();
        Activated += (_, args) =>
        {
            _isWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
            if (!_isWindowActive)
            {
                _snowTimer.Stop();
            }
            else if (_preferences.SnowEffectEnabled && SnowOverlayCanvas.ActualWidth > 1)
            {
                _snowLastFrameUtc = DateTime.UtcNow;
                _snowTimer.Start();
            }
        };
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


    private double SnowGroundY
    {
        get
        {
            try
            {
                if (SnowPileAnchor.ActualHeight > 1 && SnowOverlayCanvas.ActualHeight > 1)
                {
                    var anchorPoint = SnowPileAnchor.TransformToVisual(SnowOverlayCanvas)
                        .TransformPoint(new Point(0, SnowPileAnchor.ActualHeight - 10));
                    return Math.Clamp(anchorPoint.Y, 12, Math.Max(12, SnowOverlayCanvas.ActualHeight - 10));
                }
            }
            catch
            {
                // During initial layout, keep the pile at a safe fallback position.
            }
            return Math.Max(12, SnowOverlayCanvas.ActualHeight - 120);
        }
    }

    private void ConfigureSnowEffect(bool enabled)
    {
        if (!enabled)
        {
            _snowTimer.Stop();
            SnowOverlayCanvas.Visibility = Visibility.Collapsed;
            SnowPileAnchor.Height = 0;
            SnowPileAnchor.Margin = new Thickness(0);
            SnowOverlayCanvas.Children.Clear();
            _snowflakes.Clear();
            _snowBurstParticles.Clear();
            _snowballs.Clear();
            _snowBase = null;
            _snowDepth = 0;
            _snowflakesInitialized = false;
            _snowPointerCaptured = false;
            _snowGestureMode = SnowGestureMode.None;
            _hasLastSnowHoverPoint = false;
            _buildingSnowball = null;
            _heldSnowball = null;
            return;
        }

        SnowPileAnchor.Height = 118;
        SnowPileAnchor.Margin = new Thickness(0, 0, 0, -10);
        SnowOverlayCanvas.Visibility = Visibility.Visible;
        EnsureSnowVisuals();
        if (_isWindowActive && SnowOverlayCanvas.ActualWidth > 1)
        {
            _snowLastFrameUtc = DateTime.UtcNow;
            _snowTimer.Start();
        }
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
                Y = 0,
                Speed = 14.0 + _snowRandom.NextDouble() * 12.0
            };
            _snowflakes.Add(flake);
            SnowOverlayCanvas.Children.Add(flake.Shape);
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

        var now = DateTime.UtcNow;
        var deltaSeconds = _snowLastFrameUtc == default
            ? 1d / 30d
            : Math.Clamp((now - _snowLastFrameUtc).TotalSeconds, 0.016, 0.08);
        _snowLastFrameUtc = now;
        var groundY = SnowGroundY;
        if (!_snowflakesInitialized)
        {
            foreach (var flake in _snowflakes)
                flake.Y = _snowRandom.NextDouble() * groundY;
            _snowflakesInitialized = true;
        }

        foreach (var flake in _snowflakes)
        {
            flake.Y += flake.Speed * deltaSeconds;
            var snowSurfaceY = SnowfallPhysics.SurfaceY(groundY, _snowDepth);
            if (SnowfallPhysics.HasLanded(flake.Y, flake.Shape.Height, snowSurfaceY))
            {
                var depositedSnow = 0.28 + _snowRandom.NextDouble() * 0.18;
                _snowDepth = SnowfallPhysics.Accumulate(_snowDepth, depositedSnow, 22);
                flake.Y = -_snowRandom.NextDouble() * height * 0.18;
                flake.NormalizedX = _snowRandom.NextDouble();
            }
            Canvas.SetLeft(flake.Shape, Math.Clamp(flake.NormalizedX * width, 0, Math.Max(0, width - flake.Shape.Width)));
            Canvas.SetTop(flake.Shape, flake.Y);
        }

        foreach (var ball in _snowballs.ToArray())
        {
            if (ball.IsOnSnowPile && !ball.IsFlying)
            {
                var currentSurfaceY = SnowfallPhysics.SurfaceY(groundY, _snowDepth);
                ball.Y = currentSurfaceY - ball.Radius;
            }

            if (!ball.IsFlying)
                continue;

            var nextX = ball.X + ball.VelocityX * deltaSeconds;
            var nextY = ball.Y + ball.VelocityY * deltaSeconds;
            var nextVelocityX = ball.VelocityX;
            var nextVelocityY = ball.VelocityY + 1_700 * deltaSeconds;

            if (nextX - ball.Radius < 0)
            {
                nextX = ball.Radius;
                nextVelocityX = Math.Abs(nextVelocityX) * 0.58;
            }
            else if (nextX + ball.Radius > width)
            {
                nextX = width - ball.Radius;
                nextVelocityX = -Math.Abs(nextVelocityX) * 0.58;
            }

            if (nextY - ball.Radius < 2)
            {
                nextY = ball.Radius + 2;
                nextVelocityY = Math.Abs(nextVelocityY) * 0.56;
            }

            if (SnowfallPhysics.HasLanded(nextY, ball.Radius, height - 4) && nextVelocityY > 0)
            {
                ball.X = Math.Clamp(nextX, ball.Radius, Math.Max(ball.Radius, width - ball.Radius));
                ball.Y = height - ball.Radius - 2;
                ScatterSnowballAt(ball, new Point(ball.X, ball.Y));
            }
            else
            {
                ball.X = nextX;
                ball.Y = nextY;
                ball.VelocityX = nextVelocityX;
                ball.VelocityY = nextVelocityY;
            }
        }

        for (var index = _snowBurstParticles.Count - 1; index >= 0; index--)
        {
            var particle = _snowBurstParticles[index];
            particle.VelocityY += 980 * deltaSeconds;
            particle.X += particle.VelocityX * deltaSeconds;
            particle.Y += particle.VelocityY * deltaSeconds;
            particle.Life -= deltaSeconds;
            if (particle.Life <= 0)
            {
                SnowOverlayCanvas.Children.Remove(particle.Shape);
                _snowBurstParticles.RemoveAt(index);
            }
            else
            {
                Canvas.SetLeft(particle.Shape, particle.X);
                Canvas.SetTop(particle.Shape, particle.Y);
                particle.Shape.Opacity = Math.Clamp(particle.Life / 0.62, 0, 1);
            }
        }

        UpdateSnowVisuals();
    }

    private void ScatterSnowballAt(SnowballVisual ball, Point impact)
    {
        _snowballs.Remove(ball);
        SnowOverlayCanvas.Children.Remove(ball.Shape);
        if (ReferenceEquals(_buildingSnowball, ball))
            _buildingSnowball = null;
        if (ReferenceEquals(_heldSnowball, ball))
            _heldSnowball = null;

        const int particleCount = 18;
        for (var index = 0; index < particleCount; index++)
        {
            var angle = Math.PI * 2 * index / particleCount;
            var speed = 155 + _snowRandom.NextDouble() * 235;
            var diameter = 3 + _snowRandom.NextDouble() * 3.2;
            var particle = new SnowBurstVisual
            {
                Shape = new Ellipse
                {
                    Width = diameter,
                    Height = diameter,
                    Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(240, 255, 255, 255)),
                    IsHitTestVisible = false
                },
                X = impact.X,
                Y = impact.Y,
                VelocityX = Math.Cos(angle) * speed,
                VelocityY = Math.Sin(angle) * speed - 95,
                Life = 0.62
            };
            _snowBurstParticles.Add(particle);
            SnowOverlayCanvas.Children.Add(particle.Shape);
        }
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
            Canvas.SetTop(_snowBase, SnowGroundY - _snowDepth);
        }

        foreach (var ball in _snowballs)
        {
            var diameter = Math.Max(10, ball.Radius * 2);
            ball.Shape.Width = diameter;
            ball.Shape.Height = diameter;
            ball.Shape.Visibility = Visibility.Visible;
            Canvas.SetLeft(ball.Shape, Math.Clamp(ball.X - ball.Radius, 0, Math.Max(0, width - diameter)));
            Canvas.SetTop(ball.Shape, Math.Clamp(ball.Y - ball.Radius, 0, Math.Max(0, height - diameter)));
        }
    }

    private void SnowOverlayCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled)
            return;
        EnsureSnowVisuals();
        UpdateSnowVisuals();
        if (_isWindowActive && SnowOverlayCanvas.ActualWidth > 1)
        {
            _snowLastFrameUtc = DateTime.UtcNow;
            _snowTimer.Start();
        }
    }

    private SnowballVisual CreateSnowballVisual()
    {
        var ball = new SnowballVisual
        {
            Shape = new Ellipse
            {
                Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(250, 247, 252, 255)),
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(190, 255, 255, 255)),
                StrokeThickness = 1,
                IsHitTestVisible = false
            }
        };
        SnowOverlayCanvas.Children.Add(ball.Shape);
        _snowballs.Add(ball);
        return ball;
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled || _snowPointerCaptured)
            return;

        _hasLastSnowHoverPoint = false;
        var position = e.GetCurrentPoint(RootGrid).Position;
        var pickedBall = _snowballs.LastOrDefault(ball =>
            !ball.IsFlying &&
            Math.Sqrt(Math.Pow(position.X - ball.X, 2) + Math.Pow(position.Y - ball.Y, 2)) <= ball.Radius + 15);

        if (pickedBall is not null)
        {
            _heldSnowball = pickedBall;
            _heldSnowball.IsOnSnowPile = false;
            _snowGestureMode = SnowGestureMode.Holding;
            _snowHoldOffset = new Point(_heldSnowball.X - position.X, _heldSnowball.Y - position.Y);
        }
        else
        {
            var groundY = SnowGroundY;
            var snowSurfaceY = SnowfallPhysics.SurfaceY(groundY, _snowDepth);
            var snowTouchZone = snowSurfaceY - Math.Max(_snowDepth, 8) - 25;
            if (position.Y < snowTouchZone || position.Y > groundY + 12)
                return;
            _snowGestureMode = SnowGestureMode.Pending;
        }

        _snowPointerId = e.Pointer.PointerId;
        _snowGestureStart = position;
        _snowGestureLatestPoint = position;
        _lastSnowPoint = position;
        _snowPointerVelocity = new Point(0, 0);
        _snowGestureStartedUtc = DateTime.UtcNow;
        _snowLastMoveUtc = _snowGestureStartedUtc;
        _snowPointerCaptured = RootGrid.CapturePointer(e.Pointer);
        if (!_snowPointerCaptured)
        {
            _snowGestureMode = SnowGestureMode.None;
            _heldSnowball = null;
            return;
        }

        e.Handled = true;
        UpdateSnowVisuals();
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled)
            return;

        var pointerPoint = e.GetCurrentPoint(RootGrid);
        if (!_snowPointerCaptured)
        {
            var properties = pointerPoint.Properties;
            var isMouseHover = e.Pointer.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse &&
                !properties.IsInContact &&
                !properties.IsLeftButtonPressed &&
                !properties.IsRightButtonPressed &&
                !properties.IsMiddleButtonPressed &&
                !properties.IsXButton1Pressed &&
                !properties.IsXButton2Pressed;

            if (isMouseHover)
                EraseSnowUnderMouse(pointerPoint.Position);
            else
                _hasLastSnowHoverPoint = false;

            return;
        }

        if (e.Pointer.PointerId != _snowPointerId)
            return;

        var position = pointerPoint.Position;
        var now = DateTime.UtcNow;
        var elapsed = Math.Clamp((now - _snowLastMoveUtc).TotalSeconds, 0.008, 0.12);
        var deltaX = position.X - _lastSnowPoint.X;
        var deltaY = position.Y - _lastSnowPoint.Y;
        var sampleVelocityX = deltaX / elapsed;
        var sampleVelocityY = deltaY / elapsed;
        _snowPointerVelocity = new Point(
            _snowPointerVelocity.X * 0.42 + sampleVelocityX * 0.58,
            _snowPointerVelocity.Y * 0.42 + sampleVelocityY * 0.58);
        _snowLastMoveUtc = now;
        _snowGestureLatestPoint = position;

        var totalX = position.X - _snowGestureStart.X;
        var totalY = position.Y - _snowGestureStart.Y;
        if (_snowGestureMode == SnowGestureMode.Pending)
        {
            if (Math.Abs(totalX) > 7 && Math.Abs(totalX) > Math.Abs(totalY) * 1.15)
                _snowGestureMode = SnowGestureMode.Rolling;
            else if (totalY < -7 && Math.Abs(totalY) > Math.Abs(totalX) * 1.15)
                _snowGestureMode = SnowGestureMode.Clearing;
        }

        switch (_snowGestureMode)
        {
            case SnowGestureMode.Rolling:
                _buildingSnowball ??= CreateSnowballVisual();
                _buildingSnowball.Radius = Math.Min(32, _buildingSnowball.Radius + Math.Abs(deltaX) * 0.16);
                _buildingSnowball.IsOnSnowPile = true;
                _buildingSnowball.X = Math.Clamp(
                    position.X,
                    _buildingSnowball.Radius,
                    Math.Max(_buildingSnowball.Radius, SnowOverlayCanvas.ActualWidth - _buildingSnowball.Radius));
                _buildingSnowball.Y = SnowfallPhysics.SurfaceY(SnowGroundY, _snowDepth) - _buildingSnowball.Radius;
                _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaX) * 0.035);
                break;

            case SnowGestureMode.Clearing:
                _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaY) * 0.2);
                foreach (var ball in _snowballs.Where(ball => !ball.IsFlying && !ReferenceEquals(ball, _heldSnowball)).ToArray())
                {
                    _snowballs.Remove(ball);
                    SnowOverlayCanvas.Children.Remove(ball.Shape);
                }
                _buildingSnowball = null;
                break;

            case SnowGestureMode.Holding:
                if (_heldSnowball is not null)
                {
                    var ball = _heldSnowball;
                    ball.X = Math.Clamp(
                        position.X + _snowHoldOffset.X,
                        ball.Radius,
                        Math.Max(ball.Radius, SnowOverlayCanvas.ActualWidth - ball.Radius));
                    ball.Y = Math.Clamp(
                        position.Y + _snowHoldOffset.Y,
                        ball.Radius + 2,
                        Math.Max(ball.Radius + 2, SnowOverlayCanvas.ActualHeight - ball.Radius - 2));
                }
                break;
        }

        _lastSnowPoint = position;
        UpdateSnowVisuals();
        e.Handled = true;
    }

    private void EraseSnowUnderMouse(Point position)
    {
        var width = SnowOverlayCanvas.ActualWidth;
        if (width <= 1 || _snowDepth <= 0.01)
        {
            _hasLastSnowHoverPoint = false;
            return;
        }

        var groundY = SnowGroundY;
        var surfaceY = SnowfallPhysics.SurfaceY(groundY, _snowDepth);
        const double brushRadius = 28;
        var isOverSnow = position.X >= 0 && position.X <= width &&
            position.Y >= surfaceY - brushRadius &&
            position.Y <= groundY + 10;

        if (!isOverSnow)
        {
            _hasLastSnowHoverPoint = false;
            return;
        }

        if (_hasLastSnowHoverPoint)
        {
            var deltaX = position.X - _lastSnowHoverPoint.X;
            var deltaY = position.Y - _lastSnowHoverPoint.Y;
            var distance = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
            if (distance > 0.5)
            {
                _snowDepth = SnowfallPhysics.Erase(_snowDepth, distance, 0.20);

                foreach (var ball in _snowballs.Where(ball =>
                    !ball.IsFlying &&
                    Math.Sqrt(
                        Math.Pow(position.X - ball.X, 2) +
                        Math.Pow(position.Y - ball.Y, 2)) <= ball.Radius + 16).ToArray())
                {
                    _snowballs.Remove(ball);
                    SnowOverlayCanvas.Children.Remove(ball.Shape);
                }

                UpdateSnowVisuals();
            }
        }

        _lastSnowHoverPoint = position;
        _hasLastSnowHoverPoint = true;
    }

    private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured || e.Pointer.PointerId != _snowPointerId)
            return;

        if (_snowGestureMode == SnowGestureMode.Rolling)
        {
            if (_buildingSnowball is not null && _buildingSnowball.Radius < 6)
            {
                _snowballs.Remove(_buildingSnowball);
                SnowOverlayCanvas.Children.Remove(_buildingSnowball.Shape);
            }
            _buildingSnowball = null;
        }
        else if (_snowGestureMode == SnowGestureMode.Holding && _heldSnowball is not null)
        {
            var elapsed = Math.Max(0.04, (DateTime.UtcNow - _snowGestureStartedUtc).TotalSeconds);
            var averageVelocityX = (_snowGestureLatestPoint.X - _snowGestureStart.X) / elapsed;
            var averageVelocityY = (_snowGestureLatestPoint.Y - _snowGestureStart.Y) / elapsed;
            var velocityX = (_snowPointerVelocity.X * 0.62 + averageVelocityX * 0.38) * 0.82;
            var velocityY = (_snowPointerVelocity.Y * 0.62 + averageVelocityY * 0.38) * 0.82;
            var speed = Math.Sqrt(velocityX * velocityX + velocityY * velocityY);
            if (speed > 285)
            {
                _heldSnowball.VelocityX = Math.Clamp(velocityX, -1_700, 1_700);
                _heldSnowball.VelocityY = Math.Clamp(velocityY, -1_700, 1_700);
                _heldSnowball.IsFlying = true;
            }
            else
            {
                ScatterSnowballAt(_heldSnowball, new Point(_heldSnowball.X, _heldSnowball.Y));
            }
        }

        _heldSnowball = null;
        _snowPointerCaptured = false;
        _snowGestureMode = SnowGestureMode.None;
        _hasLastSnowHoverPoint = false;
        RootGrid.ReleasePointerCapture(e.Pointer);
        UpdateSnowVisuals();
        e.Handled = true;
    }

    private void RootGrid_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured)
            return;

        if (_heldSnowball is not null)
            _heldSnowball.IsFlying = false;
        if (_buildingSnowball is not null && _buildingSnowball.Radius < 6)
        {
            _snowballs.Remove(_buildingSnowball);
            SnowOverlayCanvas.Children.Remove(_buildingSnowball.Shape);
        }
        _heldSnowball = null;
        _buildingSnowball = null;
        _snowPointerCaptured = false;
        _snowGestureMode = SnowGestureMode.None;
        UpdateSnowVisuals();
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
