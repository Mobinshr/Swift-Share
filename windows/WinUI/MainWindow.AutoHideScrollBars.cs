using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace SwiftShare.WinUI;

public sealed partial class MainWindow
{
    private const double AutoHideScrollBarIdleSeconds = 10d;
    private const double AutoHideScrollBarChangeThreshold = 0.5d;
    private readonly Dictionary<ScrollBar, AutoHideScrollBarState> _autoHideScrollBars = new();

    private sealed class AutoHideScrollBarState
    {
        internal AutoHideScrollBarState(ScrollViewer viewer, ScrollBar scrollBar, DispatcherQueueTimer timer)
        {
            Viewer = viewer;
            ScrollBar = scrollBar;
            HideTimer = timer;
            LastOffset = viewer.VerticalOffset;
        }

        internal ScrollViewer Viewer { get; }
        internal ScrollBar ScrollBar { get; }
        internal DispatcherQueueTimer HideTimer { get; }
        internal Storyboard? FadeStoryboard { get; set; }
        internal double LastOffset { get; set; }
        internal bool IsSynchronizing { get; set; }
    }

    private void AttachAutoHideScrollBar(ScrollViewer viewer, ScrollBar scrollBar)
    {
        if (_autoHideScrollBars.ContainsKey(scrollBar))
            return;

        viewer.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        viewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        viewer.VerticalScrollMode = ScrollMode.Enabled;
        viewer.HorizontalScrollMode = ScrollMode.Disabled;

        scrollBar.Orientation = Orientation.Vertical;
        scrollBar.HorizontalAlignment = HorizontalAlignment.Right;
        scrollBar.VerticalAlignment = VerticalAlignment.Stretch;
        scrollBar.Width = 10;
        scrollBar.MinWidth = 10;
        scrollBar.Background = new SolidColorBrush(ColorHelper.FromArgb(150, 16, 34, 52));
        scrollBar.Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 136, 216, 255));
        scrollBar.BorderThickness = new Thickness(0);
        scrollBar.IsTabStop = false;
        scrollBar.IsDirectionReversed = true;
        scrollBar.Visibility = Visibility.Visible;
        scrollBar.Opacity = 0;

        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(AutoHideScrollBarIdleSeconds);
        timer.IsRepeating = false;

        var state = new AutoHideScrollBarState(viewer, scrollBar, timer);
        _autoHideScrollBars.Add(scrollBar, state);

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            FadeScrollBar(state, 0);
        };

        scrollBar.PointerEntered += (_, _) => RevealScrollBar(state);
        scrollBar.PointerMoved += (_, _) => RevealScrollBar(state);
        scrollBar.PointerPressed += (_, _) => RevealScrollBar(state);
        scrollBar.PointerReleased += (_, _) => RestartScrollBarHideTimer(state);
        scrollBar.PointerExited += (_, _) => RestartScrollBarHideTimer(state);
        scrollBar.PointerCaptureLost += (_, _) => RestartScrollBarHideTimer(state);
        scrollBar.ValueChanged += (_, args) =>
        {
            if (state.IsSynchronizing || !scrollBar.IsEnabled)
                return;

            RevealScrollBar(state);
            viewer.ChangeView(null, args.NewValue, null, true);
        };

        viewer.ViewChanged += (_, _) =>
        {
            var currentOffset = viewer.VerticalOffset;
            var moved = Math.Abs(currentOffset - state.LastOffset) > AutoHideScrollBarChangeThreshold;
            state.LastOffset = currentOffset;
            SynchronizeAutoHideScrollBar(state);
            if (moved)
                RevealScrollBar(state);
        };
        viewer.SizeChanged += (_, _) => SynchronizeAutoHideScrollBar(state);
        viewer.Loaded += (_, _) => SynchronizeAutoHideScrollBar(state);
        viewer.PointerWheelChanged += (_, _) => RevealScrollBar(state);

        SynchronizeAutoHideScrollBar(state);
    }

    private static void SynchronizeAutoHideScrollBar(AutoHideScrollBarState state)
    {
        var viewer = state.Viewer;
        var scrollBar = state.ScrollBar;
        var maximum = Math.Max(0, viewer.ScrollableHeight);
        var canScroll = maximum > AutoHideScrollBarChangeThreshold && viewer.ViewportHeight > 0;

        state.IsSynchronizing = true;
        scrollBar.Minimum = 0;
        scrollBar.Maximum = maximum;
        scrollBar.ViewportSize = Math.Max(0, viewer.ViewportHeight);
        scrollBar.SmallChange = 42;
        scrollBar.LargeChange = Math.Max(42, viewer.ViewportHeight * 0.88);
        scrollBar.IsEnabled = canScroll;
        scrollBar.IsHitTestVisible = canScroll;
        scrollBar.Value = Math.Clamp(viewer.VerticalOffset, 0, maximum);
        state.IsSynchronizing = false;

        if (!canScroll)
        {
            state.HideTimer.Stop();
            FadeScrollBar(state, 0);
        }
    }

    private static void RestartScrollBarHideTimer(AutoHideScrollBarState state)
    {
        if (!state.ScrollBar.IsEnabled)
            return;

        state.HideTimer.Stop();
        state.HideTimer.Start();
    }

    private static void RevealScrollBar(AutoHideScrollBarState state)
    {
        if (!state.ScrollBar.IsEnabled)
            return;

        FadeScrollBar(state, 1);
        RestartScrollBarHideTimer(state);
    }

    private static void FadeScrollBar(AutoHideScrollBarState state, double opacity)
    {
        state.FadeStoryboard?.Stop();

        var animation = new DoubleAnimation
        {
            To = opacity,
            Duration = new Duration(TimeSpan.FromMilliseconds(220)),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(animation, state.ScrollBar);
        Storyboard.SetTargetProperty(animation, "Opacity");

        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        state.FadeStoryboard = storyboard;
        storyboard.Begin();
    }

    private void DetachAutoHideScrollBar(ScrollBar scrollBar)
    {
        if (!_autoHideScrollBars.Remove(scrollBar, out var state))
            return;

        state.HideTimer.Stop();
        state.FadeStoryboard?.Stop();
    }

    private void DisposeAutoHideScrollBars()
    {
        foreach (var state in _autoHideScrollBars.Values)
        {
            state.HideTimer.Stop();
            state.FadeStoryboard?.Stop();
        }
        _autoHideScrollBars.Clear();
    }
}
