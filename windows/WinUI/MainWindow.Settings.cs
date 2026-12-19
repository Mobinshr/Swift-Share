using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media;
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
    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        var language = new ComboBox { Width = 300, MinHeight = 40, FontSize = 13 };
        language.Items.Add("فارسی");
        language.Items.Add("English");
        language.SelectedIndex = _preferences.Language == "en" ? 1 : 0;

        var saveFolder = new TextBox { Text = _preferences.SaveFolder, Width = 390, MinHeight = 40, FontSize = 13, Padding = new Thickness(12, 7, 12, 7) };
        var autoUpdates = new CheckBox
        {
            Content = AppLocalization.T("بررسی خودکار بروزرسانی", "Check for updates automatically"),
            IsChecked = _preferences.AutoCheckUpdates
        };
        var diagnostics = new CheckBox
        {
            Content = AppLocalization.T("ثبت گزارش عیب‌یابی", "Enable diagnostics"),
            IsChecked = _preferences.DiagnosticsEnabled
        };
        var level = new ComboBox { Width = 300, MinHeight = 40, FontSize = 13 };
        level.Items.Add("VERBOSE");
        level.Items.Add("INFO");
        level.Items.Add("WARNING");
        level.Items.Add("ERROR");
        level.SelectedIndex = _preferences.DiagnosticsLevel switch
        {
            "VERBOSE" => 0,
            "WARNING" => 2,
            "ERROR" => 3,
            _ => 1
        };

        var logs = new TextBox
        {
            Text = AppDiagnostics.ReadRecent(80),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            Height = 150,
            MinWidth = 390,
            FontSize = 12,
            Padding = new Thickness(11, 9, 11, 9),
            FontFamily = new FontFamily("Consolas"),
            IsSpellCheckEnabled = false
        };
        var export = new Button
        {
            Content = AppLocalization.T("خروجی گزارش متنی", "Export text report"),
            HorizontalAlignment = HorizontalAlignment.Left,
            MinHeight = 40,
            Padding = new Thickness(15, 8, 15, 8),
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 27, 48, 71)),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 231, 241, 251)),
            BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 54, 83, 111)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };
        export.Click += async (_, _) => await ExportDiagnosticsAsync();

        var reportFeedback = new TextBlock
        {
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 131, 227, 197)),
            FontSize = 12,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
        };
        var copyReport = new Button
        {
            Content = AppLocalization.T("کپی گزارش برای ارسال در چت", "Copy report to paste into chat"),
            HorizontalAlignment = HorizontalAlignment.Left,
            MinHeight = 40,
            Padding = new Thickness(15, 8, 15, 8),
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 27, 48, 71)),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 231, 241, 251)),
            BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 54, 83, 111)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };
        copyReport.Click += (_, _) =>
        {
            var package = new DataPackage();
            package.SetText(AppDiagnostics.BuildReportText());
            Clipboard.SetContent(package);
            reportFeedback.Text = AppLocalization.T(
                "گزارش کپی شد؛ آن را در پیام یا چت جای‌گذاری کن.",
                "Report copied. Paste it into your message or chat.");
        };

        var panel = new StackPanel { Spacing = 13, MinWidth = 420, Margin = new Thickness(4, 2, 4, 4) };
        panel.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("عمومی", "General"),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("زبان برنامه", "App language"), FontSize = 12 });
        panel.Children.Add(language);
        panel.Children.Add(autoUpdates);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("پوشه ذخیره فایل‌ها", "File save folder"), FontSize = 12 });
        panel.Children.Add(saveFolder);
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 44, 69, 94)),
            Margin = new Thickness(0, 3, 0, 2)
        });
        panel.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("عیب‌یابی", "Diagnostics"),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        panel.Children.Add(diagnostics);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("سطح گزارش", "Diagnostic level"), FontSize = 12 });
        panel.Children.Add(level);
        panel.Children.Add(new TextBlock { Text = AppLocalization.T("گزارش‌های اخیر", "Recent diagnostics"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12 });
        panel.Children.Add(logs);
        panel.Children.Add(copyReport);
        panel.Children.Add(reportFeedback);
        panel.Children.Add(export);

        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("تنظیمات Swift Share", "Swift Share settings"),
            Content = new ScrollViewer { Content = panel, MaxHeight = 560, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            PrimaryButtonText = AppLocalization.T("ذخیره", "Save"),
            CloseButtonText = AppLocalization.T("بستن", "Close"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _preferences.Language = language.SelectedIndex == 1 ? "en" : "fa";
        _preferences.AutoCheckUpdates = autoUpdates.IsChecked == true;
        _preferences.DiagnosticsEnabled = diagnostics.IsChecked == true;
        _preferences.DiagnosticsLevel = level.SelectedItem?.ToString() ?? "INFO";
        if (!string.IsNullOrWhiteSpace(saveFolder.Text))
            _preferences.SaveFolder = saveFolder.Text.Trim();
        Directory.CreateDirectory(_preferences.SaveFolder);
        _preferences.Save();
        AppDiagnostics.Configure(_preferences.DiagnosticsEnabled, _preferences.DiagnosticsLevel);
        AppLocalization.Apply(_preferences.Language);
        ApplyLanguageToUi();
        StatusText.Text = AppLocalization.T("تنظیمات ذخیره شد.", "Settings saved.");
    }

    private async Task ExportDiagnosticsAsync()
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = "Swift-Share-diagnostics.txt"
        };
        picker.FileTypeChoices.Add(
            AppLocalization.T("گزارش متنی", "Text report"),
            new List<string> { ".txt" });
        WinRT.Interop.InitializeWithWindow.Initialize(
            picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;
        AppDiagnostics.Export(file.Path);
        StatusText.Text = AppLocalization.T("گزارش عیب‌یابی ذخیره شد.", "Diagnostic report saved.");
    }


}
