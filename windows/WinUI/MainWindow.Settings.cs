using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        var english = AppLocalization.CurrentLanguage == "en";
        var flowDirection = english ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        var textAlignment = english ? TextAlignment.Left : TextAlignment.Right;

        var language = new ComboBox
        {
            Width = 300,
            MinHeight = 40,
            FontSize = 13,
            FlowDirection = flowDirection
        };
        language.Items.Add("فارسی");
        language.Items.Add("انگلیسی");
        language.SelectedIndex = _preferences.Language == "en" ? 1 : 0;

        var saveFolder = new TextBox
        {
            Text = _preferences.SaveFolder,
            Width = 390,
            MinHeight = 40,
            FontSize = 13,
            Padding = new Thickness(12, 7, 12, 7),
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Left
        };
        var autoUpdates = new CheckBox
        {
            Content = AppLocalization.T("بررسی خودکار به‌روزرسانی", "Check for updates automatically"),
            IsChecked = _preferences.AutoCheckUpdates,
            FlowDirection = flowDirection
        };
        var uiAnimations = new CheckBox
        {
            Content = AppLocalization.T("بازخورد نرم دکمه‌ها", "Soft button press animations"),
            IsChecked = _preferences.UiAnimationsEnabled,
            FlowDirection = flowDirection
        };
        var keepDisplayAwake = new CheckBox
        {
            Content = AppLocalization.T("روشن ماندن صفحه هنگام انتقال فایل", "Keep display awake during file transfers"),
            IsChecked = _preferences.KeepDisplayAwakeDuringTransfer,
            FlowDirection = flowDirection
        };
        var snowEffect = new CheckBox
        {
            Content = AppLocalization.T("بارش برف تعاملی", "Interactive snowfall"),
            IsChecked = _preferences.SnowEffectEnabled,
            FlowDirection = flowDirection
        };
        var snowEffectHint = new TextBlock
        {
            Text = AppLocalization.T(
                "هرچقدر می‌خواهی گلوله بساز؛ آن را به هر قسمت برنامه بکش و با حرکت سریع پرتاب کن یا آرام رها کن تا همان‌جا پخش شود. با کشیدن رو به بالا برف را پاک کن؛ در ویندوز فقط نشانگر ماوس را بدون کلیک روی برف حرکت بده تا پاک شود.",
                "Build as many snowballs as you like. Drag one anywhere across the app, then flick to throw it or release gently to make it burst at that spot. Swipe upward to clear the pile; on Windows, simply move the mouse over the snow without clicking to brush it away."),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 145, 167, 192)),
            FontSize = 11,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            TextAlignment = textAlignment,
            FlowDirection = flowDirection
        };
        var diagnostics = new CheckBox
        {
            Content = AppLocalization.T("ثبت گزارش عیب‌یابی", "Enable diagnostic logging"),
            IsChecked = _preferences.DiagnosticsEnabled,
            FlowDirection = flowDirection
        };
        var level = new ComboBox
        {
            Width = 300,
            MinHeight = 40,
            FontSize = 13,
            FlowDirection = flowDirection
        };
        level.Items.Add(AppLocalization.T("جزئیات کامل", "Verbose"));
        level.Items.Add(AppLocalization.T("اطلاعات", "Information"));
        level.Items.Add(AppLocalization.T("هشدار", "Warning"));
        level.Items.Add(AppLocalization.T("خطا", "Error"));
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
            IsSpellCheckEnabled = false,
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Left
        };
        var reportFeedback = new TextBlock
        {
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 131, 227, 197)),
            FontSize = 12,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            TextAlignment = textAlignment
        };

        Button MakeActionButton(string label) => new()
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 40,
            Padding = new Thickness(15, 8, 15, 8),
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 27, 48, 71)),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 231, 241, 251)),
            BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 54, 83, 111)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };

        var copyReport = MakeActionButton(AppLocalization.T("کپی گزارش", "Copy report"));
        copyReport.Click += (_, _) =>
        {
            var package = new DataPackage();
            package.SetText(AppDiagnostics.BuildReportText());
            Clipboard.SetContent(package);
            reportFeedback.Text = AppLocalization.T("گزارش کپی شد.", "Diagnostic report copied.");
        };

        var export = MakeActionButton(AppLocalization.T("خروجی گزارش متنی", "Export text report"));
        export.Click += async (_, _) => await ExportDiagnosticsAsync();

        var deleteLogs = MakeActionButton(AppLocalization.T("حذف", "Delete"));
        deleteLogs.Click += (_, _) =>
        {
            AppDiagnostics.Clear();
            logs.Text = string.Empty;
            reportFeedback.Text = AppLocalization.T("گزارش‌های عیب‌یابی حذف شدند.", "Diagnostic logs were deleted.");
        };

        var diagnosticsContent = new StackPanel
        {
            Spacing = 11,
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        diagnosticsContent.Children.Add(diagnostics);
        diagnosticsContent.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("سطح گزارش", "Log level"),
            FontSize = 12,
            TextAlignment = textAlignment
        });
        diagnosticsContent.Children.Add(level);
        diagnosticsContent.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("گزارش‌های اخیر", "Recent logs"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 12,
            TextAlignment = textAlignment
        });
        diagnosticsContent.Children.Add(logs);
        diagnosticsContent.Children.Add(copyReport);
        diagnosticsContent.Children.Add(export);
        diagnosticsContent.Children.Add(deleteLogs);
        diagnosticsContent.Children.Add(reportFeedback);

        var diagnosticsExpander = new Expander
        {
            Header = AppLocalization.T("عیب‌یابی", "Diagnostics"),
            IsExpanded = false,
            Content = diagnosticsContent,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var panel = new StackPanel
        {
            Spacing = 13,
            MinWidth = 420,
            Margin = new Thickness(4, 2, 4, 4),
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        void AddHeading(string fa, string en) => panel.Children.Add(new TextBlock
        {
            Text = AppLocalization.T(fa, en),
            TextAlignment = textAlignment,
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        AddHeading("عمومی", "General");
        panel.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("زبان برنامه", "App language"),
            FontSize = 12,
            TextAlignment = textAlignment
        });
        panel.Children.Add(language);
        panel.Children.Add(autoUpdates);
        panel.Children.Add(new TextBlock
        {
            Text = AppLocalization.T("پوشهٔ ذخیرهٔ فایل‌ها", "File save folder"),
            FontSize = 12,
            TextAlignment = textAlignment
        });
        panel.Children.Add(saveFolder);
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 44, 69, 94)),
            Margin = new Thickness(0, 3, 0, 2)
        });
        AddHeading("تجربهٔ کاربری و نمایش", "Interaction and display");
        panel.Children.Add(uiAnimations);
        panel.Children.Add(keepDisplayAwake);
        panel.Children.Add(snowEffect);
        panel.Children.Add(snowEffectHint);
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 44, 69, 94)),
            Margin = new Thickness(0, 3, 0, 2)
        });
        AddHeading("دربارهٔ برنامه", "About");
        var versionRow = new Grid { ColumnSpacing = 12 };
        versionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        versionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var versionLabel = new TextBlock
        {
            Text = AppLocalization.T("نسخهٔ نصب‌شده", "Installed version"),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 200, 216, 233)),
            VerticalAlignment = VerticalAlignment.Center
        };
        var installedVersion = new TextBlock
        {
            Text = "v" + UpdateManager.CurrentVersion,
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 131, 227, 197)),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight
        };
        Grid.SetColumn(installedVersion, 1);
        versionRow.Children.Add(versionLabel);
        versionRow.Children.Add(installedVersion);
        panel.Children.Add(new Border
        {
            Padding = new Thickness(13, 10, 13, 10),
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 18, 36, 58)),
            BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 43, 69, 97)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = versionRow
        });
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 44, 69, 94)),
            Margin = new Thickness(0, 3, 0, 2)
        });
        panel.Children.Add(diagnosticsExpander);

        AttachSoftButtonInteraction(copyReport);
        AttachSoftButtonInteraction(export);
        AttachSoftButtonInteraction(deleteLogs);

        var dialog = new ContentDialog
        {
            Title = AppLocalization.T("تنظیمات", "Settings"),
            FlowDirection = flowDirection,
            Content = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 560,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                FlowDirection = flowDirection
            },
            PrimaryButtonText = AppLocalization.T("ذخیره", "Save"),
            CloseButtonText = AppLocalization.T("بستن", "Close"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _preferences.Language = language.SelectedIndex == 1 ? "en" : "fa";
        _preferences.AutoCheckUpdates = autoUpdates.IsChecked == true;
        _preferences.UiAnimationsEnabled = uiAnimations.IsChecked == true;
        _preferences.KeepDisplayAwakeDuringTransfer = keepDisplayAwake.IsChecked == true;
        _preferences.SnowEffectEnabled = snowEffect.IsChecked == true;
        _preferences.DiagnosticsEnabled = diagnostics.IsChecked == true;
        _preferences.DiagnosticsLevel = level.SelectedIndex switch
        {
            0 => "VERBOSE",
            2 => "WARNING",
            3 => "ERROR",
            _ => "INFO"
        };
        if (!string.IsNullOrWhiteSpace(saveFolder.Text))
            _preferences.SaveFolder = saveFolder.Text.Trim();
        Directory.CreateDirectory(_preferences.SaveFolder);
        _preferences.Save();
        ConfigureSnowEffect(_preferences.SnowEffectEnabled);
        RefreshTransferExecutionState();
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
