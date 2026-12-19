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
        try
        {
            var progress = new Progress<double>(value =>
                DispatcherQueue.TryEnqueue(() =>
                    ToolTipService.SetToolTip(
                        UpdateIndicatorButton,
                        AppLocalization.T("در حال دریافت: ", "Downloading: ") +
                        (value * 100).ToString("0") + "%")));
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Swift Share", "Updates");
            var installer = Path.Combine(folder, "SwiftShare-update.exe");
            await UpdateManager.DownloadVerifiedAsync(update, installer, progress);
            UpdateManager.LaunchWindowsInstallerUpdater(installer);
            Application.Current.Exit();
        }
        catch (Exception error)
        {
            AppDiagnostics.Error("Updates", "Update installation failed.", error);
            _availableUpdate = null;
            _preferences.UpdateAvailable = false;
            _preferences.Save();
            await ShowMessageAsync(
                AppLocalization.T("به‌روزرسانی ناموفق بود: ", "Update failed: ") + error.Message,
                AppLocalization.T("خطای بروزرسانی", "Update error"));
        }
        finally
        {
            _updateBusy = false;
            UpdateIndicatorButton.IsEnabled = true;
            RefreshUpdateIndicator();
        }
    }
}
