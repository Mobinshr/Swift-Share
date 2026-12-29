using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.System.Display;

namespace SwiftShare.WinUI;

public sealed partial class MainWindow
{
    private readonly HashSet<Button> _softAnimatedButtons = new();
    private DisplayRequest? _displayRequest;
    private int _activeFileTransferCount;
    private bool _displayRequestActive;

    private void AttachSoftButtonInteractions(DependencyObject root)
    {
        if (root is Button button)
            AttachSoftButtonInteraction(button);

        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
            AttachSoftButtonInteractions(VisualTreeHelper.GetChild(root, index));
    }

    private void AttachSoftButtonInteraction(Button button)
    {
        if (!_softAnimatedButtons.Add(button))
            return;

        var scale = new ScaleTransform();
        button.RenderTransform = scale;
        button.RenderTransformOrigin = new Point(0.5, 0.5);

        button.PointerPressed += (_, _) =>
        {
            if (_preferences.UiAnimationsEnabled && button.IsEnabled)
                AnimateButtonScale(scale, 0.975d);
        };
        button.PointerReleased += (_, _) => AnimateButtonScale(scale, 1d);
        button.PointerCanceled += (_, _) => AnimateButtonScale(scale, 1d);
        button.PointerCaptureLost += (_, _) => AnimateButtonScale(scale, 1d);
    }

    private static void AnimateButtonScale(ScaleTransform transform, double target)
    {
        var storyboard = new Storyboard();
        var duration = new Duration(TimeSpan.FromMilliseconds(125));
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        var scaleX = new DoubleAnimation
        {
            To = target,
            Duration = duration,
            EasingFunction = easing,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(scaleX, transform);
        Storyboard.SetTargetProperty(scaleX, "ScaleX");

        var scaleY = new DoubleAnimation
        {
            To = target,
            Duration = duration,
            EasingFunction = easing,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(scaleY, transform);
        Storyboard.SetTargetProperty(scaleY, "ScaleY");

        storyboard.Children.Add(scaleX);
        storyboard.Children.Add(scaleY);
        storyboard.Begin();
    }

    private Task ChangeTransferDisplayAwakeAsync(bool begin)
    {
        return RunOnUiThreadAsync(() =>
        {
            _activeFileTransferCount = begin
                ? _activeFileTransferCount + 1
                : Math.Max(0, _activeFileTransferCount - 1);
            RefreshTransferDisplayRequest();
        });
    }

    private Task RunOnUiThreadAsync(Action action)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            action();
            return Task.CompletedTask;
        }

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                action();
                completion.TrySetResult(true);
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
        }))
        {
            completion.TrySetResult(false);
        }

        return completion.Task;
    }

    private void RefreshTransferDisplayRequest()
    {
        var shouldKeepAwake =
            _preferences.KeepDisplayAwakeDuringTransfer &&
            _activeFileTransferCount > 0;

        if (shouldKeepAwake && !_displayRequestActive)
        {
            try
            {
                _displayRequest ??= new DisplayRequest();
                _displayRequest.RequestActive();
                _displayRequestActive = true;
                AppDiagnostics.Info("Power", "Display-awake request activated for an active file transfer.");
            }
            catch (Exception error)
            {
                AppDiagnostics.Warning("Power", "Could not activate the display-awake request: " + error.Message);
            }

            return;
        }

        if (!shouldKeepAwake && _displayRequestActive)
        {
            try
            {
                _displayRequest?.RequestRelease();
                AppDiagnostics.Info("Power", "Display-awake request released after file transfer activity ended.");
            }
            catch (Exception error)
            {
                AppDiagnostics.Warning("Power", "Could not release the display-awake request: " + error.Message);
            }
            finally
            {
                _displayRequestActive = false;
            }
        }
    }

    private void ReleaseTransferDisplayRequestOnClose()
    {
        _activeFileTransferCount = 0;
        if (!_displayRequestActive)
            return;

        try
        {
            _displayRequest?.RequestRelease();
        }
        catch (Exception error)
        {
            AppDiagnostics.Warning("Power", "Could not release the display-awake request during shutdown: " + error.Message);
        }
        finally
        {
            _displayRequestActive = false;
        }
    }
}
