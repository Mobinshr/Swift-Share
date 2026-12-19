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

public sealed partial class MainWindow
{
    private void RefreshUpdateIndicator(bool busy = false)
    {
        var english = AppLocalization.CurrentLanguage == "en";
        var update = _availableUpdate;
        UpdateIndicatorGlyph.Text = busy ? "…" : "";
        UpdateIndicatorGlyph.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            Microsoft.UI.ColorHelper.FromArgb(255, 169, 190, 212));
        UpdateIndicatorDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            Microsoft.UI.ColorHelper.FromArgb(255,
                update is null ? (byte)168 : (byte)116,
                update is null ? (byte)184 : (byte)229,
                update is null ? (byte)204 : (byte)194));
        UpdateIndicatorDot.Opacity = busy ? 0 : update is null ? 0.78 : 1;
        if (update is null)
        {
            UpdateIndicatorHalo.Opacity = 0;
            _updateBlinkTimer.Stop();
            _updateBlinkPhase = false;
        }
        else
        {
            _updateBlinkTimer.Start();
            UpdateIndicatorHalo.Opacity = 0.42;
        }

        ToolTipService.SetToolTip(
            UpdateIndicatorButton,
            busy
                ? (english ? "Checking or installing update…" : "در حال بررسی یا نصب به‌روزرسانی…")
                : update is null
                    ? (english ? "Check for updates" : "بررسی به‌روزرسانی")
                    : (english ? "Update available: " : "نسخه جدید موجود است: ") + update.Version);
    }

    private async void UpdateIndicator_Click(object sender, RoutedEventArgs e) =>
        await CheckUpdatesAsync(showPrompt: true);

    private async Task CheckUpdatesAsync(bool showPrompt)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        UpdateIndicatorButton.IsEnabled = false;
        RefreshUpdateIndicator(busy: true);
        try
        {
            if (_availableUpdate is null)
            {
                var update = await UpdateManager.CheckForUpdateAsync(
                    UpdateManager.CurrentVersion, UpdateManager.IsInstalled);
                _preferences.LastUpdateCheckUtc = DateTime.UtcNow;
                _preferences.UpdateAvailable = update is not null;
                _preferences.Save();
                _availableUpdate = update;
            }

            _updateAvailable = _availableUpdate is not null;
            if (_availableUpdate is null)
            {
                RefreshUpdateIndicator();
                if (showPrompt)
                    await ShowMessageAsync(
                        AppLocalization.T("برنامه به‌روز است · نسخه ", "App is up to date · version ") +
                        UpdateManager.CurrentVersion,
                        AppLocalization.T("به‌روزرسانی", "Updates"));
                return;
            }

            RefreshUpdateIndicator();
            if (showPrompt)
                await ShowUpdatePromptAsync(_availableUpdate);
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update check failed.", error);
            RefreshUpdateIndicator();
            if (showPrompt)
                await ShowMessageAsync(error.Message, AppLocalization.T("خطای به‌روزرسانی", "Update error"));
        }
        finally
        {
            _updateBusy = false;
            UpdateIndicatorButton.IsEnabled = true;
            RefreshUpdateIndicator();
        }
    }

    private CancellationTokenSource? _updateDownloadCancellation;

    private void ShowUpdateProgress(AppUpdate update)
    {
        var english = AppLocalization.CurrentLanguage == "en";
        UpdateProgressTitleText.Text = english ? "Updating Swift Share" : "به‌روزرسانی Swift Share";
        UpdateProgressVersionText.Text = english
            ? $"Current {UpdateManager.CurrentVersion}  →  New {update.Version}"
            : $"نسخه فعلی {UpdateManager.CurrentVersion}  ←  نسخه جدید {update.Version}";
        UpdateProgressStatusText.Text = english ? "Preparing secure download…" : "در حال آماده‌سازی دانلود امن…";
        UpdateProgressStageText.Text = english ? "SECURE DOWNLOAD" : "دانلود امن";
        UpdateProgressHintText.Text = english
            ? "The package is verified with SHA-256 before installation."
            : "پیش از نصب، صحت فایل با بررسی SHA-256 تأیید می‌شود.";
        UpdateProgressCancelButton.Content = english ? "Cancel download" : "لغو دانلود";
        UpdateProgressCancelButton.IsEnabled = true;
        UpdateProgressCancelButton.Visibility = Visibility.Visible;
        UpdateDownloadProgressBar.Value = 0;
        UpdateProgressPercentText.Text = "0%";
        UpdateProgressOverlay.Visibility = Visibility.Visible;
    }

    private void UpdateDownloadProgress(double value)
    {
        if (UpdateProgressOverlay.Visibility != Visibility.Visible) return;
        var english = AppLocalization.CurrentLanguage == "en";
        var percent = Math.Clamp((int)Math.Round(value * 100), 0, 100);
        UpdateDownloadProgressBar.Value = percent;
        UpdateProgressPercentText.Text = percent.ToString() + "%";
        UpdateProgressStatusText.Text = percent >= 100
            ? (english ? "The package was downloaded and verified." : "فایل دریافت و صحت آن تأیید شد.")
            : (english ? "Downloading the installation package…" : "در حال دریافت فایل نصب…");
        UpdateProgressStageText.Text = percent >= 100
            ? (english ? "VERIFIED" : "تأیید شد")
            : (english ? "DOWNLOADING" : "در حال دانلود");
        UpdateProgressHintText.Text = percent >= 100
            ? (english ? "Preparing the installer…" : "در حال آماده‌سازی نصب‌کننده…")
            : (english ? "Please keep Swift Share open until the download finishes." : "تا پایان دانلود، برنامه Swift Share را باز نگه دار.");
    }

    private void CancelUpdateDownload_Click(object sender, RoutedEventArgs e)
    {
        var cancellation = _updateDownloadCancellation;
        if (cancellation is null || cancellation.IsCancellationRequested) return;

        var english = AppLocalization.CurrentLanguage == "en";
        UpdateProgressCancelButton.IsEnabled = false;
        UpdateProgressStatusText.Text = english ? "Stopping download…" : "در حال توقف دانلود…";
        UpdateProgressHintText.Text = english
            ? "The incomplete temporary file will be removed."
            : "فایل موقت ناقص به‌صورت خودکار پاک می‌شود.";
        cancellation.Cancel();
    }

    private async Task ShowUpdatePromptAsync(AppUpdate update)
    {
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("نسخه فعلی: ", "Installed version: ") +
                UpdateManager.CurrentVersion + "    " +
                AppLocalization.T("نسخه جدید: ", "New version: ") + update.Version,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("تغییرات این نسخه", "What's changed"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        content.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(update.Notes)
                ? AppLocalization.T("یادداشت تغییری ثبت نشده است.", "No release notes were provided.")
                : update.Notes,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            MaxHeight = 260
        });
        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("نسخه جدید Swift Share", "Swift Share update"),
            Content = new ScrollViewer { Content = content, MaxHeight = 360 },
            PrimaryButtonText = AppLocalization.T("دانلود و نصب", "Download and install"),
            CloseButtonText = AppLocalization.T("بعداً", "Later"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _updateBusy = true;
        UpdateIndicatorButton.IsEnabled = false;
        RefreshUpdateIndicator(busy: true);
        CancellationTokenSource? cancellation = null;
        try
        {
            cancellation = new CancellationTokenSource();
            _updateDownloadCancellation = cancellation;
            ShowUpdateProgress(update);
            await Task.Yield();

            var progress = new Progress<double>(value =>
                DispatcherQueue.TryEnqueue(() => UpdateDownloadProgress(value)));
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(
                update, installer, progress, cancellation.Token);

            UpdateDownloadProgress(1);
            UpdateProgressCancelButton.IsEnabled = false;
            await Task.Delay(220);
            UpdateProgressStatusText.Text = AppLocalization.T(
                "در حال اجرای نصب‌کننده…", "Launching installer…");
            UpdateProgressStageText.Text = AppLocalization.T("نصب", "INSTALL");
            await Task.Delay(120);
            UpdateManager.LaunchWindowsInstallerUpdater(installer);
            Application.Current.Exit();
        }
        catch (OperationCanceledException) when (cancellation?.IsCancellationRequested == true)
        {
            AppDiagnostics.Info("Updates", "The user cancelled the Windows update download.");
            _availableUpdate = update;
            _preferences.UpdateAvailable = true;
            _preferences.Save();
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update installation failed.", error);
            UpdateProgressOverlay.Visibility = Visibility.Collapsed;
            _availableUpdate = null;
            _preferences.UpdateAvailable = false;
            _preferences.Save();
            await ShowMessageAsync(
                AppLocalization.T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message,
                AppLocalization.T("خطای بروزرسانی", "Update error"));
        }
        finally
        {
            _updateDownloadCancellation = null;
            cancellation?.Dispose();
            UpdateProgressOverlay.Visibility = Visibility.Collapsed;
            _updateBusy = false;
            UpdateIndicatorButton.IsEnabled = true;
            RefreshUpdateIndicator();
        }
    }
}
