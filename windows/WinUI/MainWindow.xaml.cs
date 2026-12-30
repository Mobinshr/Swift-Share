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
    private readonly DispatcherQueueTimer _snowTimer;
    private readonly List<SnowflakeVisual> _snowflakes = new();
    private readonly List<SnowBurstVisual> _snowBurstParticles = new();
    private readonly List<SnowballVisual> _snowballs = new();
    private readonly Random _snowRandom = new();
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
    private Polygon? _snowBase;
    private SnowballVisual? _buildingSnowball;
    private SnowballVisual? _heldSnowball;
    private readonly double[] _snowProfile = new double[SnowfallPhysics.ProfileSegments];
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

    private sealed class SnowflakeVisual
    {
        public FrameworkElement Shape { get; set; } = new Grid();
        public double Depth { get; set; } = 1d;
        public RotateTransform Rotation { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
        public double Speed { get; set; }
        public double Wind { get; set; }
        public double DriftPhase { get; set; }
        public double GustAmplitude { get; set; }
        public double GustFrequency { get; set; }
        public double VerticalFlutter { get; set; }
        public double Opacity { get; set; } = 1d;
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
        public Grid Shape { get; set; } = new();
        public Ellipse ContactShadow { get; set; } = new();
        public Ellipse Shadow { get; set; } = new();
        public Ellipse Shade { get; set; } = new();
        public Ellipse Highlight { get; set; } = new();
        public List<Ellipse> TextureFlecks { get; set; } = new();
        public List<Ellipse> TextureGlints { get; set; } = new();
        public RotateTransform Rotation { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
        public double Radius { get; set; }
        public double SnowMass { get; set; }
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public double AngularVelocity { get; set; }
        public double RotationDegrees { get; set; }
        public double TopReturnDelaySeconds { get; set; }
        public bool HasExitedTop { get; set; }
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


    private bool ShouldShowSnowfall =>
        _preferences.SnowEffectEnabled &&
        !_wifiDevices.Any(peer => peer.IsReachableForSending);

    private Rect ConnectionSnowBounds
    {
        get
        {
            try
            {
                if (ConnectionCardBorder.ActualWidth > 1 && SnowOverlayCanvas.ActualWidth > 1)
                {
                    var topLeft = ConnectionCardBorder.TransformToVisual(SnowOverlayCanvas)
                        .TransformPoint(new Point(0, 0));
                    return new Rect(topLeft.X, topLeft.Y,
                        ConnectionCardBorder.ActualWidth, ConnectionCardBorder.ActualHeight);
                }
            }
            catch
            {
                // Initial layout can briefly make the transform unavailable.
            }

            return new Rect(0, 0, 0, 0);
        }
    }

    private double SnowGroundY
    {
        get
        {
            try
            {
                if (SnowPileAnchor.ActualHeight > 0 && SnowOverlayCanvas.ActualHeight > 1)
                {
                    var point = SnowPileAnchor.TransformToVisual(SnowOverlayCanvas)
                        .TransformPoint(new Point(0, SnowPileAnchor.ActualHeight));
                    return Math.Clamp(point.Y, 0, SnowOverlayCanvas.ActualHeight);
                }
            }
            catch
            {
                // During initial layout, keep the pile at a safe fallback position.
            }

            return Math.Max(0, ConnectionSnowBounds.Y);
        }
    }

    private double SnowGroundYAt(double x)
    {
        var bounds = ConnectionSnowBounds;
        return SnowfallPhysics.RoundedGroundY(
            SnowGroundY, x, bounds.X, bounds.Width, 24d);
    }

    private void ClearSnowEffectState()
    {
        _snowTimer.Stop();
        SnowOverlayCanvas.Visibility = Visibility.Collapsed;
        SnowOverlayCanvas.Children.Clear();
        _snowflakes.Clear();
        _snowBurstParticles.Clear();
        _snowballs.Clear();
        _snowBase = null;
        Array.Clear(_snowProfile, 0, _snowProfile.Length);
        _snowflakesInitialized = false;
        _snowPointerCaptured = false;
        _snowGestureMode = SnowGestureMode.None;
        _hasLastSnowHoverPoint = false;
        _buildingSnowball = null;
        _heldSnowball = null;
    }

    private void ConfigureSnowEffect(bool enabled)
    {
        if (!enabled)
        {
            ClearSnowEffectState();
            return;
        }

        UpdateSnowEffectVisibility();
    }

    private void UpdateSnowEffectVisibility()
    {
        if (!ShouldShowSnowfall)
        {
            FadeOutSnowEffect();
            return;
        }

        _snowFade?.Stop();
        _snowFade = null;
        SnowOverlayCanvas.Opacity = 1;
        SnowOverlayCanvas.Visibility = Visibility.Visible;
        EnsureSnowVisuals();
        if (_isWindowActive && SnowOverlayCanvas.ActualWidth > 1)
        {
            _snowLastFrameUtc = DateTime.UtcNow;
            _snowTimer.Start();
        }
    }

    private Microsoft.UI.Xaml.Media.Animation.Storyboard? _snowFade;

    private void FadeOutSnowEffect()
    {
        if (_snowFade is not null)
            return;
        if (SnowOverlayCanvas.Visibility != Visibility.Visible || SnowOverlayCanvas.Children.Count == 0)
        {
            ClearSnowEffectState();
            return;
        }

        _snowTimer.Stop();
        var animation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(600))
        };
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, SnowOverlayCanvas);
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Opacity");
        var fade = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
        fade.Children.Add(animation);
        fade.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_snowFade, fade))
                return;
            _snowFade = null;
            ClearSnowEffectState();
            fade.Stop();
            SnowOverlayCanvas.Opacity = 1;
        };
        _snowFade = fade;
        fade.Begin();
    }

    private void UpdateHourlyGreeting()
    {
        var hour = DateTime.Now.Hour;
        if (hour == _lastGreetingHour)
            return;

        _lastGreetingHour = hour;
        HourlyGreetingText.Text = HourlyGreetings[hour];
    }

    // One Path element per flake; all arms live in a single geometry.
    private static FrameworkElement CreateSnowflakeGlyph(double size, out RotateTransform rotation)
    {
        var center = size * 0.5d;
        var armLength = size * 0.39d;
        var brush = new SolidColorBrush(Windows.UI.Color.FromArgb(238, 255, 255, 255));
        var geometry = new GeometryGroup();

        void AddLine(double x1, double y1, double x2, double y2) =>
            geometry.Children.Add(new LineGeometry
            {
                StartPoint = new Point(x1, y1),
                EndPoint = new Point(x2, y2)
            });

        for (var arm = 0; arm < 6; arm++)
        {
            var angle = arm * Math.PI / 3d;
            var dx = Math.Cos(angle);
            var dy = Math.Sin(angle);
            AddLine(center, center, center + dx * armLength, center + dy * armLength);

            foreach (var fraction in new[] { 0.58d, 0.82d })
            {
                var branchX = center + dx * armLength * fraction;
                var branchY = center + dy * armLength * fraction;
                var branchLength = size * (fraction < 0.7d ? 0.17d : 0.13d);
                foreach (var side in new[] { -Math.PI / 3d, Math.PI / 3d })
                {
                    AddLine(branchX, branchY,
                        branchX + Math.Cos(angle + side) * branchLength,
                        branchY + Math.Sin(angle + side) * branchLength);
                }
            }
        }

        var dot = Math.Max(0.7d, size * 0.07d);
        geometry.Children.Add(new EllipseGeometry
        {
            Center = new Point(center, center), RadiusX = dot, RadiusY = dot
        });

        rotation = new RotateTransform { CenterX = center, CenterY = center };
        return new Microsoft.UI.Xaml.Shapes.Path
        {
            Width = size,
            Height = size,
            Data = geometry,
            Stroke = brush,
            Fill = brush,
            StrokeThickness = Math.Max(0.8d, size * 0.075d),
            IsHitTestVisible = false,
            RenderTransform = rotation
        };
    }

    private static LinearGradientBrush CreateSnowPileBrush()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(255, 255, 255, 255), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(248, 230, 241, 255), Offset = 0.6 });
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(242, 180, 201, 236), Offset = 1 });
        return brush;
    }

    private void EnsureSnowVisuals()
    {
        if (!ShouldShowSnowfall || SnowOverlayCanvas.ActualWidth <= 1 ||
            SnowOverlayCanvas.ActualHeight <= 1)
            return;

        if (_snowBase is null)
        {
            _snowBase = new Polygon
            {
                Fill = CreateSnowPileBrush(),
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(230, 255, 255, 255)),
                StrokeThickness = 1,
                IsHitTestVisible = false
            };
            SnowOverlayCanvas.Children.Add(_snowBase);
        }

        while (_snowflakes.Count < 110)
        {
            var depth = _snowRandom.NextDouble();
            var size = 4.0d + depth * depth * 8.0d;
            var shape = CreateSnowflakeGlyph(size, out var rotation);
            var flake = new SnowflakeVisual
            {
                Shape = shape,
                Rotation = rotation,
                X = _snowRandom.NextDouble() * SnowOverlayCanvas.ActualWidth,
                Depth = 0.4d + depth * 0.6d,
                Y = 0,
                Speed = 20.0 + depth * 56.0,
                Wind = (_snowRandom.NextDouble() - 0.5) * 28.0,
                DriftPhase = _snowRandom.NextDouble() * Math.PI * 2,
                GustAmplitude = 3.5 + _snowRandom.NextDouble() * 8.5,
                GustFrequency = 0.55 + _snowRandom.NextDouble() * 1.15,
                VerticalFlutter = 1.2 + _snowRandom.NextDouble() * 3.8,
                Opacity = 0.76 + _snowRandom.NextDouble() * 0.24
            };
            _snowflakes.Add(flake);
            SnowOverlayCanvas.Children.Add(flake.Shape);
        }

        UpdateSnowVisuals();
    }

    private void UpdateSnowEffectFrame()
    {
        if (!ShouldShowSnowfall)
            return;

        EnsureSnowVisuals();
        var width = SnowOverlayCanvas.ActualWidth;
        var height = SnowOverlayCanvas.ActualHeight;
        var snowBounds = ConnectionSnowBounds;
        if (width <= 1 || height <= 1 || snowBounds.Width <= 1)
            return;

        var now = DateTime.UtcNow;
        var deltaSeconds = _snowLastFrameUtc == default
            ? 1d / 60d
            : Math.Clamp((now - _snowLastFrameUtc).TotalSeconds, 0.001, 0.05);
        _snowLastFrameUtc = now;
        var groundY = SnowGroundY;
        if (!_snowflakesInitialized)
        {
            for (var index = 0; index < _snowflakes.Count; index++)
            {
                var flake = _snowflakes[index];
                flake.Y = SnowfallPhysics.StaggeredSnowflakeSpawnY(
                    index, _snowflakes.Count, height);
                flake.X = _snowRandom.NextDouble() * width;
            }
            _snowflakesInitialized = true;
        }

        var sideFadeDistance = 76d;
        foreach (var flake in _snowflakes)
        {
            var elapsedSeconds = now.TimeOfDay.TotalSeconds;
            var phase = elapsedSeconds * 1.65d + flake.DriftPhase;
            var sway = Math.Sin(phase) * 10d;
            var gust = Math.Sin(elapsedSeconds * flake.GustFrequency + flake.DriftPhase * 1.73d) *
                flake.GustAmplitude;
            var flutter = Math.Sin(elapsedSeconds * 2.45d + flake.DriftPhase * 1.31d) *
                flake.VerticalFlutter;
            var previousX = flake.X;
            var previousY = flake.Y;
            flake.X += (flake.Wind + gust + sway * 0.12d) * deltaSeconds;
            flake.Rotation.Angle += (12d + flake.Wind * 0.18d) * deltaSeconds;
            if (flake.X + flake.Shape.Width < 0)
                flake.X = width;
            else if (flake.X > width)
                flake.X = -flake.Shape.Width;

            flake.Y += (flake.Speed + flutter) * deltaSeconds;
            var centerX = flake.X + flake.Shape.Width / 2d;
            var segment = SnowfallPhysics.SegmentIndex(centerX, snowBounds.X, snowBounds.Width);
            if (segment.HasValue)
            {
                var localDepth = SnowfallPhysics.DepthAt(_snowProfile, segment.Value);
                var localGroundY = SnowfallPhysics.RoundedGroundY(
                    groundY, centerX, snowBounds.X, snowBounds.Width, 24d);
                var localSurfaceY = SnowfallPhysics.SurfaceY(localGroundY, localDepth);
                flake.Opacity = Math.Clamp(0.84 + Math.Sin(now.TimeOfDay.TotalSeconds * 0.42 + flake.DriftPhase) * 0.10, 0.70, 0.96);
                var landingFraction = SnowfallPhysics.LandingFraction(
                    previousY, flake.Y, flake.Shape.Height / 2d, localSurfaceY);
                if (landingFraction.HasValue)
                {
                    var impactCenterX = previousX + (flake.X - previousX) * landingFraction.Value +
                        flake.Shape.Width * 0.5d;
                    var impactSegment = SnowfallPhysics.SegmentIndex(
                        impactCenterX, snowBounds.X, snowBounds.Width);
                    var depositedSnow = (0.18 + flake.Shape.Width * 0.055 +
                        _snowRandom.NextDouble() * 0.16) * 0.5;
                    SnowfallPhysics.AccumulateAt(_snowProfile, impactSegment ?? segment.Value, depositedSnow, 42);
                    flake.Y = -(12 + _snowRandom.NextDouble() * 48);
                    flake.X = _snowRandom.NextDouble() * width;
                    flake.Opacity = 1d;
                }
            }
            else
            {
                flake.Opacity = SnowfallPhysics.EdgeFadeAlpha(
                    flake.Y + flake.Shape.Height / 2d, height, sideFadeDistance);
            }

            if (flake.Y >= height)
            {
                flake.Y = -(14 + _snowRandom.NextDouble() * 54);
                flake.X = _snowRandom.NextDouble() * width;
                flake.Opacity = 1d;
            }

            Canvas.SetLeft(flake.Shape, Math.Clamp(
                flake.X, -flake.Shape.Width,
                Math.Max(-flake.Shape.Width, width)));
            Canvas.SetTop(flake.Shape, flake.Y);
            flake.Shape.Opacity = flake.Opacity * flake.Depth;
        }

        foreach (var ball in _snowballs.ToArray())
        {
            if (ball.IsOnSnowPile && !ball.IsFlying)
            {
                var localGroundY = SnowfallPhysics.RoundedGroundY(
                    groundY, ball.X, snowBounds.X, snowBounds.Width, 24d);
                var currentSurfaceY = SnowfallPhysics.SurfaceYAt(
                    localGroundY, _snowProfile, ball.X, snowBounds.X, snowBounds.Width);
                ball.Y = currentSurfaceY - ball.Radius;
            }

            if (!ball.IsFlying)
                continue;

            if (ball.TopReturnDelaySeconds > 0)
            {
                ball.TopReturnDelaySeconds = Math.Max(0, ball.TopReturnDelaySeconds - deltaSeconds);
                if (ball.TopReturnDelaySeconds <= 0)
                    ball.Y = -ball.Radius + 1;
                ball.RotationDegrees += ball.AngularVelocity * deltaSeconds * 180d / Math.PI;
                continue;
            }

            var previousX = ball.X;
            var previousY = ball.Y;
            var nextX = previousX + ball.VelocityX * deltaSeconds;
            var nextY = previousY + ball.VelocityY * deltaSeconds;
            var airDrag = Math.Exp(-0.035d * deltaSeconds);
            var nextVelocityX = ball.VelocityX * airDrag;
            var nextVelocityY = ball.VelocityY + 1_600d * deltaSeconds;
            ball.AngularVelocity = nextVelocityX / Math.Max(ball.Radius, 5d) * 0.72d;
            ball.RotationDegrees += ball.AngularVelocity * deltaSeconds * 180d / Math.PI;

            if (SnowfallPhysics.HasExitedHorizontally(nextX, ball.Radius, width))
            {
                _snowballs.Remove(ball);
                SnowOverlayCanvas.Children.Remove(ball.Shape);
                SnowOverlayCanvas.Children.Remove(ball.ContactShadow);
                continue;
            }

            var predictedSurfaceY = SnowfallPhysics.SurfaceYAt(
                snowBounds.Y, _snowProfile, nextX, snowBounds.X, snowBounds.Width);
            var impactX = SnowfallPhysics.CardTopImpactX(
                previousX, previousY, nextX, nextY, ball.Radius,
                snowBounds.X, predictedSurfaceY, snowBounds.Right);
            if (impactX.HasValue && nextVelocityY > 0)
            {
                var impactY = SnowfallPhysics.SurfaceYAt(
                    snowBounds.Y, _snowProfile, impactX.Value, snowBounds.X, snowBounds.Width) - ball.Radius;
                ball.X = impactX.Value;
                ball.Y = impactY;
                SnowfallPhysics.DepositSnowMassAt(
                    _snowProfile,
                    impactX.Value,
                    snowBounds.X,
                    snowBounds.Width,
                    ball.SnowMass,
                    42d,
                    ball.Radius);
                ScatterSnowballAt(ball, new Point(ball.X, ball.Y + ball.Radius * 0.6));
                UpdateSnowVisuals();
                continue;
            }

            if (!ball.HasExitedTop && ball.VelocityY < -280 && nextY + ball.Radius < -2)
            {
                var returnVelocity = SnowfallPhysics.ReturnVelocityAtTop(nextVelocityX, nextVelocityY);
                ball.X = nextX;
                ball.Y = -ball.Radius - 8;
                ball.VelocityX = returnVelocity.X;
                ball.VelocityY = returnVelocity.Y;
                ball.HasExitedTop = true;
                ball.TopReturnDelaySeconds = 0.16;
                ball.AngularVelocity = -ball.AngularVelocity * 0.82;
                continue;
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
        SnowOverlayCanvas.Children.Remove(ball.ContactShadow);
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
            var snowBounds = ConnectionSnowBounds;
            if (snowBounds.Width > 1)
            {
                var groundY = SnowGroundY;
                var points = new PointCollection();
                const int smoothing = 3;
                var steps = (_snowProfile.Length - 1) * smoothing;
                var bottom = new List<Point>(steps + 1);
                double Sample(int index) => _snowProfile[Math.Clamp(index, 0, _snowProfile.Length - 1)];
                for (var step = 0; step <= steps; step++)
                {
                    var index = step / smoothing;
                    var t = (step % smoothing) / (double)smoothing;
                    var p0 = Sample(index - 1);
                    var p1 = Sample(index);
                    var p2 = Sample(index + 1);
                    var p3 = Sample(index + 2);
                    // Catmull-Rom keeps the drift surface rounded between profile samples.
                    var depth = Math.Max(0d, 0.5d * (2 * p1 + (p2 - p0) * t +
                        (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                        (3 * p1 - p0 - 3 * p2 + p3) * t * t * t));
                    var x = snowBounds.X + snowBounds.Width * step / Math.Max(1, steps);
                    var localGroundY = SnowfallPhysics.RoundedGroundY(
                        groundY, x, snowBounds.X, snowBounds.Width, 24d);
                    points.Add(new Point(x, localGroundY - depth));
                    bottom.Add(new Point(x, localGroundY + 2d));
                }
                for (var step = bottom.Count - 1; step >= 0; step--)
                    points.Add(bottom[step]);
                _snowBase.Points = points;
            }
        }

        foreach (var ball in _snowballs)
        {
            var diameter = Math.Max(10, ball.Radius * 2);
            ball.Shape.Width = diameter;
            ball.Shape.Height = diameter;
            ball.Shape.Visibility = Visibility.Visible;
            ball.ContactShadow.Width = diameter * 1.65;
            ball.ContactShadow.Height = diameter * 0.40;
            ball.ContactShadow.Opacity = ball.Radius >= 6 && ball.IsOnSnowPile && !ball.IsFlying ? 0.22 : 0;
            Canvas.SetLeft(ball.ContactShadow, ball.X - ball.ContactShadow.Width * 0.5);
            Canvas.SetTop(ball.ContactShadow, ball.Y + ball.Radius * 0.82);
            Canvas.SetLeft(ball.Shape, Math.Clamp(ball.X - ball.Radius, 0, Math.Max(0, width - diameter)));
            Canvas.SetTop(ball.Shape, ball.Y - ball.Radius);
            ball.Rotation.CenterX = diameter * 0.5;
            ball.Rotation.CenterY = diameter * 0.5;
            ball.Rotation.Angle = ball.RotationDegrees;
            ball.Shadow.Width = diameter * 0.96;
            ball.Shadow.Height = diameter * 0.86;
            ball.Shadow.Margin = new Thickness(diameter * 0.04, diameter * 0.08, 0, 0);
            ball.Shade.Width = diameter * 0.70;
            ball.Shade.Height = diameter * 0.34;
            ball.Highlight.Width = diameter * 0.25;
            ball.Highlight.Height = diameter * 0.16;
            ball.Highlight.Margin = new Thickness(diameter * 0.20, diameter * 0.16, 0, 0);
            for (var index = 0; index < ball.TextureFlecks.Count; index++)
            {
                var spot = SnowfallPhysics.SnowballTextureSpotAt(index, ball.TextureFlecks.Count);
                var centerX = diameter * (0.5 + spot.X * 0.5);
                var centerY = diameter * (0.5 + spot.Y * 0.5);
                var fleck = ball.TextureFlecks[index];
                fleck.Width = Math.Max(0.9, diameter * spot.Size * 2.5);
                fleck.Height = Math.Max(0.7, diameter * spot.Size * 1.64);
                fleck.Margin = new Thickness(
                    centerX - fleck.Width * 0.5,
                    centerY - fleck.Height * 0.5,
                    0,
                    0);
                fleck.Opacity = spot.Opacity;

                var glint = ball.TextureGlints[index];
                glint.Width = Math.Max(0.55, fleck.Width * 0.42);
                glint.Height = Math.Max(0.45, fleck.Height * 0.42);
                glint.Margin = new Thickness(
                    centerX - glint.Width * 0.78,
                    centerY - glint.Height * 0.82,
                    0,
                    0);
                glint.Opacity = 0.58;
            }
        }
    }

    private void SnowOverlayCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!ShouldShowSnowfall)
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
        var shape = new Grid { IsHitTestVisible = false };
        var contactShadow = new Ellipse
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(58, 79, 107, 124)),
            IsHitTestVisible = false
        };
        var body = new Ellipse
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 238, 247, 252)),
            Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(235, 255, 255, 255)),
            StrokeThickness = 1
        };
        var shade = new Ellipse
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(92, 113, 143, 160)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Width = 36,
            Height = 18
        };
        var highlight = new Ellipse
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(220, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Width = 15,
            Height = 10,
            Margin = new Thickness(10, 8, 0, 0)
        };
        var shadow = new Ellipse
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(72, 81, 110, 128)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var flecks = new List<Ellipse>();
        var glints = new List<Ellipse>();
        shape.Children.Add(shadow);
        shape.Children.Add(body);
        shape.Children.Add(shade);
        shape.Children.Add(highlight);
        for (var index = 0; index < 20; index++)
        {
            var fleck = new Ellipse
            {
                Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(108, 132, 164, 183)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            var glint = new Ellipse
            {
                Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(154, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            flecks.Add(fleck);
            glints.Add(glint);
            shape.Children.Add(fleck);
            shape.Children.Add(glint);
        }

        var rotation = new RotateTransform();
        shape.RenderTransform = rotation;
        var ball = new SnowballVisual
        {
            Shape = shape,
            ContactShadow = contactShadow,
            Shadow = shadow,
            Shade = shade,
            Highlight = highlight,
            TextureFlecks = flecks,
            TextureGlints = glints,
            Rotation = rotation
        };
        SnowOverlayCanvas.Children.Add(ball.ContactShadow);
        SnowOverlayCanvas.Children.Add(ball.Shape);
        _snowballs.Add(ball);
        return ball;
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!ShouldShowSnowfall || _snowPointerCaptured)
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
            var groundY = SnowGroundYAt(position.X);
            var snowBounds = ConnectionSnowBounds;
            var localDepth = SnowfallPhysics.DepthAtX(
                _snowProfile, position.X, snowBounds.X, snowBounds.Width);
            var snowSurfaceY = SnowfallPhysics.SurfaceY(groundY, localDepth);
            var snowTouchZone = snowSurfaceY - Math.Max(localDepth, 8) - 25;
            if (position.X < snowBounds.X || position.X > snowBounds.X + snowBounds.Width ||
                position.Y < snowTouchZone || position.Y > groundY + 12)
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
        if (!ShouldShowSnowfall)
            return;

        var pointerPoint = e.GetCurrentPoint(RootGrid);
        if (!_snowPointerCaptured)
        {
            var properties = pointerPoint.Properties;
            var isMouseHover = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse &&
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
            else if (totalY < -70 && Math.Abs(totalY) > Math.Abs(totalX) * 1.15)
                _snowGestureMode = SnowGestureMode.Clearing;
        }

        switch (_snowGestureMode)
        {
            case SnowGestureMode.Rolling:
                _buildingSnowball ??= CreateSnowballVisual();
                _buildingSnowball.IsOnSnowPile = true;
                var snowBounds = ConnectionSnowBounds;
                var rollingX = Math.Clamp(
                    position.X, snowBounds.X, snowBounds.X + snowBounds.Width);
                var scoop = SnowfallPhysics.ScoopAtDetailed(
                    _snowProfile,
                    rollingX,
                    snowBounds.X,
                    snowBounds.Width,
                    _buildingSnowball.Radius,
                    Math.Abs(deltaX));
                _buildingSnowball.SnowMass += scoop.RemovedMass;
                _buildingSnowball.Radius = Math.Min(
                    32, _buildingSnowball.Radius + scoop.RemovedDepth * 0.55);
                _buildingSnowball.X = Math.Clamp(
                    rollingX,
                    snowBounds.X + _buildingSnowball.Radius,
                    Math.Max(snowBounds.X + _buildingSnowball.Radius,
                        snowBounds.X + snowBounds.Width - _buildingSnowball.Radius));
                var rollingGroundY = SnowGroundYAt(_buildingSnowball.X);
                _buildingSnowball.Y = SnowfallPhysics.SurfaceYAt(
                    rollingGroundY, _snowProfile, _buildingSnowball.X,
                    snowBounds.X, snowBounds.Width) - _buildingSnowball.Radius;
                break;

            case SnowGestureMode.Clearing:
                Array.Clear(_snowProfile, 0, _snowProfile.Length);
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
        var snowBounds = ConnectionSnowBounds;
        var localDepth = SnowfallPhysics.DepthAtX(
            _snowProfile, position.X, snowBounds.X, snowBounds.Width);
        if (snowBounds.Width <= 1 || localDepth <= 0.01)
        {
            _hasLastSnowHoverPoint = false;
            return;
        }

        var groundY = SnowGroundYAt(position.X);
        var surfaceY = SnowfallPhysics.SurfaceY(groundY, localDepth);
        const double brushRadius = 28;
        var isOverSnow = position.X >= snowBounds.X && position.X <= snowBounds.X + snowBounds.Width &&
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
                var segment = SnowfallPhysics.SegmentIndex(
                    position.X, snowBounds.X, snowBounds.Width);
                if (segment.HasValue)
                    SnowfallPhysics.EraseAt(_snowProfile, segment.Value, distance * 0.20);

                // Hover brushing only carves the snowdrift. Keep interactive snowballs intact:
                // the released ball is usually still directly under the cursor at this moment.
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
            if (_buildingSnowball is not null)
            {
                var retainedRadius = SnowfallPhysics.RetainedSnowballRadius(
                    _buildingSnowball.Radius, _buildingSnowball.SnowMass, 6d);
                if (!retainedRadius.HasValue)
                {
                    _snowballs.Remove(_buildingSnowball);
                    SnowOverlayCanvas.Children.Remove(_buildingSnowball.Shape);
                    SnowOverlayCanvas.Children.Remove(_buildingSnowball.ContactShadow);
                }
                else
                {
                    _buildingSnowball.Radius = retainedRadius.Value;
                    var elapsed = Math.Max(0.04, (DateTime.UtcNow - _snowGestureStartedUtc).TotalSeconds);
                    var averageVelocityX = (_snowGestureLatestPoint.X - _snowGestureStart.X) / elapsed;
                    var averageVelocityY = (_snowGestureLatestPoint.Y - _snowGestureStart.Y) / elapsed;
                    var velocityX = (_snowPointerVelocity.X * 0.62 + averageVelocityX * 0.38) * 0.92;
                    var velocityY = (_snowPointerVelocity.Y * 0.62 + averageVelocityY * 0.38) * 0.92;
                    var speed = Math.Sqrt(velocityX * velocityX + velocityY * velocityY);
                    if (speed > 320)
                    {
                        _buildingSnowball.VelocityX = Math.Clamp(velocityX, -2_800, 2_800);
                        _buildingSnowball.VelocityY = SnowfallPhysics.UpwardExitVelocity(
                            _buildingSnowball.Y, _buildingSnowball.Radius,
                            Math.Clamp(velocityY, -2_800, 2_800), 1_600);
                        _buildingSnowball.AngularVelocity =
                            _buildingSnowball.VelocityX / Math.Max(_buildingSnowball.Radius, 5) * 0.82;
                        _buildingSnowball.IsOnSnowPile = false;
                        _buildingSnowball.IsFlying = true;
                    }
                    else
                    {
                        _buildingSnowball.VelocityX = 0;
                        _buildingSnowball.VelocityY = 0;
                        _buildingSnowball.AngularVelocity = 0;
                        _buildingSnowball.IsFlying = false;
                        _buildingSnowball.IsOnSnowPile = true;
                    }
                }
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
            if (speed > 300)
            {
                _heldSnowball.VelocityX = Math.Clamp(velocityX, -2_800, 2_800);
                _heldSnowball.VelocityY = SnowfallPhysics.UpwardExitVelocity(
                    _heldSnowball.Y, _heldSnowball.Radius,
                    Math.Clamp(velocityY, -2_800, 2_800), 1_600);
                _heldSnowball.AngularVelocity =
                    _heldSnowball.VelocityX / Math.Max(_heldSnowball.Radius, 5) * 0.82;
                _heldSnowball.IsOnSnowPile = false;
                _heldSnowball.IsFlying = true;
            }
            else
            {
                _heldSnowball.VelocityX = 0;
                _heldSnowball.VelocityY = 0;
                _heldSnowball.AngularVelocity = 0;
                _heldSnowball.IsFlying = false;
                _heldSnowball.IsOnSnowPile = true;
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
        {
            _heldSnowball.VelocityX = 0;
            _heldSnowball.VelocityY = 0;
            _heldSnowball.AngularVelocity = 0;
            _heldSnowball.IsFlying = false;
            _heldSnowball.IsOnSnowPile = true;
        }
        if (_buildingSnowball is not null)
        {
            var retainedRadius = SnowfallPhysics.RetainedSnowballRadius(
                _buildingSnowball.Radius, _buildingSnowball.SnowMass, 6d);
            if (retainedRadius.HasValue)
            {
                _buildingSnowball.Radius = retainedRadius.Value;
                _buildingSnowball.IsFlying = false;
                _buildingSnowball.IsOnSnowPile = true;
            }
            else
            {
                _snowballs.Remove(_buildingSnowball);
                SnowOverlayCanvas.Children.Remove(_buildingSnowball.Shape);
                SnowOverlayCanvas.Children.Remove(_buildingSnowball.ContactShadow);
            }
        }
        _heldSnowball = null;
        _buildingSnowball = null;
        _snowPointerCaptured = false;
        _snowGestureMode = SnowGestureMode.None;
        UpdateSnowVisuals();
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
