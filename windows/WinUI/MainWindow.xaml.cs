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
    private readonly Random _snowRandom = new();
    private Border? _snowBase;
    private Ellipse? _snowball;
    private double _snowDepth;
    private double _snowballSize;
    private Point _snowballCenter;
    private bool _snowPointerCaptured;
    private uint _snowPointerId;
    private Point _lastSnowPoint;
    private Point _snowGestureStart;
    private Point _snowHoldOffset;
    private Point _snowGestureLatestPoint;
    private Point _snowPointerVelocity;
    private DateTime _snowGestureStartedUtc;
    private DateTime _snowLastMoveUtc;
    private DateTime _snowLastFrameUtc;
    private SnowGestureMode _snowGestureMode;
    private bool _snowballInFlight;
    private bool _isWindowActive = true;
    private double _snowballVelocityX;
    private double _snowballVelocityY;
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


    private double SnowGroundY => Math.Max(12, SnowOverlayCanvas.ActualHeight - 10);

    private void ConfigureSnowEffect(bool enabled)
    {
        if (!enabled)
        {
            _snowTimer.Stop();
            SnowOverlayCanvas.Visibility = Visibility.Collapsed;
            SnowOverlayCanvas.Children.Clear();
            _snowflakes.Clear();
            _snowBurstParticles.Clear();
            _snowBase = null;
            _snowball = null;
            _snowDepth = 0;
            _snowballSize = 0;
            _snowballInFlight = false;
            _snowballVelocityX = 0;
            _snowballVelocityY = 0;
            _snowPointerCaptured = false;
            _snowGestureMode = SnowGestureMode.None;
            return;
        }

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
                Y = _snowRandom.NextDouble() * SnowGroundY,
                Speed = 14.0 + _snowRandom.NextDouble() * 12.0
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

        var now = DateTime.UtcNow;
        var deltaSeconds = _snowLastFrameUtc == default
            ? 1d / 30d
            : Math.Clamp((now - _snowLastFrameUtc).TotalSeconds, 0.016, 0.08);
        _snowLastFrameUtc = now;
        var groundY = SnowGroundY;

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

        if (_snowballInFlight && _snowball is not null && _snowball.Visibility == Visibility.Visible)
        {
            var radius = Math.Max(5, _snowballSize / 2);
            var nextX = _snowballCenter.X + _snowballVelocityX * deltaSeconds;
            var nextY = _snowballCenter.Y + _snowballVelocityY * deltaSeconds;
            var nextVelocityX = _snowballVelocityX;
            var nextVelocityY = _snowballVelocityY + 1_700 * deltaSeconds;

            if (nextX - radius < 0)
            {
                nextX = radius;
                nextVelocityX = Math.Abs(nextVelocityX) * 0.58;
            }
            else if (nextX + radius > width)
            {
                nextX = width - radius;
                nextVelocityX = -Math.Abs(nextVelocityX) * 0.58;
            }

            if (nextY - radius < 2)
            {
                nextY = radius + 2;
                nextVelocityY = Math.Abs(nextVelocityY) * 0.56;
            }

            var snowSurfaceY = SnowfallPhysics.SurfaceY(groundY, _snowDepth);
            if (SnowfallPhysics.HasLanded(nextY, radius, snowSurfaceY) && nextVelocityY > 0)
            {
                _snowballCenter = new Point(
                    Math.Clamp(nextX, radius, Math.Max(radius, width - radius)),
                    snowSurfaceY - radius);
                ScatterSnowballOnCard(radius, snowSurfaceY);
            }
            else
            {
                _snowballCenter = new Point(nextX, nextY);
                _snowballVelocityX = nextVelocityX;
                _snowballVelocityY = nextVelocityY;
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

    private void ScatterSnowballOnCard(double radius, double impactSurfaceY)
    {
        if (_snowball is not null)
            _snowball.Visibility = Visibility.Collapsed;

        _snowballInFlight = false;
        _snowballVelocityX = 0;
        _snowballVelocityY = 0;
        _snowDepth = SnowfallPhysics.Accumulate(_snowDepth, radius * 0.24, 22);

        var impactX = _snowballCenter.X;
        var impactY = impactSurfaceY - 2;
        const int particleCount = 16;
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
                X = impactX,
                Y = impactY,
                VelocityX = Math.Cos(angle) * speed,
                VelocityY = Math.Sin(angle) * speed - 95,
                Life = 0.62
            };
            _snowBurstParticles.Add(particle);
            SnowOverlayCanvas.Children.Add(particle.Shape);
        }

        _snowballSize = 0;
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

        if (_snowball is not null && _snowball.Visibility == Visibility.Visible)
        {
            var diameter = Math.Max(10, _snowballSize);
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
        if (_isWindowActive && SnowOverlayCanvas.ActualWidth > 1)
        {
            _snowLastFrameUtc = DateTime.UtcNow;
            _snowTimer.Start();
        }
    }

    private void SnowOverlayCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!_preferences.SnowEffectEnabled || _snowballInFlight)
            return;

        var position = e.GetCurrentPoint(SnowOverlayCanvas).Position;
        var radius = Math.Max(5, _snowballSize / 2);
        var canPickUpSnowball = _snowball is not null &&
            _snowball.Visibility == Visibility.Visible &&
            _snowballSize >= 12 &&
            Math.Sqrt(Math.Pow(position.X - _snowballCenter.X, 2) + Math.Pow(position.Y - _snowballCenter.Y, 2)) <= radius + 15;

        if (canPickUpSnowball)
        {
            _snowGestureMode = SnowGestureMode.Holding;
            _snowHoldOffset = new Point(_snowballCenter.X - position.X, _snowballCenter.Y - position.Y);
        }
        else
        {
            var groundY = SnowGroundY;
            var snowTouchZone = groundY - Math.Max(_snowDepth, 8) - 25;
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
        _snowPointerCaptured = SnowOverlayCanvas.CapturePointer(e.Pointer);
        if (!_snowPointerCaptured)
            _snowGestureMode = SnowGestureMode.None;
        e.Handled = _snowPointerCaptured;
    }

    private void SnowOverlayCanvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured || e.Pointer.PointerId != _snowPointerId)
            return;

        var position = e.GetCurrentPoint(SnowOverlayCanvas).Position;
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
                _snowballInFlight = false;
                _snowballSize = Math.Min(64, _snowballSize + Math.Abs(deltaX) * 0.16);
                _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaX) * 0.035);
                var rollingSurfaceY = SnowfallPhysics.SurfaceY(SnowGroundY, _snowDepth);
                _snowballCenter = new Point(
                    Math.Clamp(position.X, _snowballSize / 2, Math.Max(_snowballSize / 2, SnowOverlayCanvas.ActualWidth - _snowballSize / 2)),
                    rollingSurfaceY - _snowballSize / 2);
                if (_snowball is not null)
                    _snowball.Visibility = _snowballSize >= 8 ? Visibility.Visible : Visibility.Collapsed;
                _snowballVelocityX = 0;
                _snowballVelocityY = 0;
                break;

            case SnowGestureMode.Clearing:
                _snowDepth = Math.Max(0, _snowDepth - Math.Abs(deltaY) * 0.2);
                _snowballSize = 0;
                _snowballInFlight = false;
                if (_snowball is not null)
                    _snowball.Visibility = Visibility.Collapsed;
                break;

            case SnowGestureMode.Holding:
                var radius = Math.Max(5, _snowballSize / 2);
                var holdingSurfaceY = SnowfallPhysics.SurfaceY(SnowGroundY, _snowDepth);
                _snowballCenter = new Point(
                    Math.Clamp(position.X + _snowHoldOffset.X, radius, Math.Max(radius, SnowOverlayCanvas.ActualWidth - radius)),
                    Math.Clamp(position.Y + _snowHoldOffset.Y, radius + 2, Math.Max(radius + 2, holdingSurfaceY - radius)));
                break;
        }

        _lastSnowPoint = position;
        UpdateSnowVisuals();
        e.Handled = true;
    }

    private void SnowOverlayCanvas_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_snowPointerCaptured || e.Pointer.PointerId != _snowPointerId)
            return;

        if (_snowGestureMode == SnowGestureMode.Holding && _snowballSize >= 12)
        {
            var elapsed = Math.Max(0.04, (DateTime.UtcNow - _snowGestureStartedUtc).TotalSeconds);
            var averageVelocityX = (_snowGestureLatestPoint.X - _snowGestureStart.X) / elapsed;
            var averageVelocityY = (_snowGestureLatestPoint.Y - _snowGestureStart.Y) / elapsed;
            var velocityX = (_snowPointerVelocity.X * 0.62 + averageVelocityX * 0.38) * 0.82;
            var velocityY = (_snowPointerVelocity.Y * 0.62 + averageVelocityY * 0.38) * 0.82;
            var speed = Math.Sqrt(velocityX * velocityX + velocityY * velocityY);
            if (speed > 285)
            {
                _snowballVelocityX = Math.Clamp(velocityX, -1_700, 1_700);
                _snowballVelocityY = Math.Clamp(velocityY, -1_700, 1_700);
                _snowballInFlight = true;
            }
            else
            {
                _snowballCenter = new Point(_snowballCenter.X, SnowfallPhysics.SurfaceY(SnowGroundY, _snowDepth) - _snowballSize / 2);
            }
        }

        _snowPointerCaptured = false;
        _snowGestureMode = SnowGestureMode.None;
        SnowOverlayCanvas.ReleasePointerCapture(e.Pointer);
        UpdateSnowVisuals();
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
