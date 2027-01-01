using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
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
        // WinUI mirrors Left/Right under RightToLeft, so "Left" means the reading start in both languages.
        var textAlignment = TextAlignment.Left;
        var contentAlignment = HorizontalAlignment.Left;
        // Fields that stay LeftToRight (paths, logs, version) are not mirrored and need the physical side.
        var ltrTextAlignment = english ? TextAlignment.Left : TextAlignment.Right;
        var ltrContentAlignment = english ? HorizontalAlignment.Left : HorizontalAlignment.Right;

        void AlignSettingsControl(Control control)
        {
            control.FlowDirection = flowDirection;
            control.HorizontalAlignment = HorizontalAlignment.Stretch;
            control.HorizontalContentAlignment = contentAlignment;
        }

        TextBlock MakeSettingsLabel(string persian, string englishText, double fontSize = 12, bool emphasized = false) => new()
        {
            Text = AppLocalization.T(persian, englishText),
            FontSize = fontSize,
            FontWeight = emphasized
                ? Microsoft.UI.Text.FontWeights.SemiBold
                : Microsoft.UI.Text.FontWeights.Normal,
            TextAlignment = textAlignment,
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
        };

        ComboBoxItem MakeSettingsOption(string value) => new()
        {
            Content = new TextBlock
            {
                Text = value,
                FontSize = 13,
                TextAlignment = textAlignment,
                FlowDirection = flowDirection,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
            },
            FlowDirection = flowDirection,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };

        var language = new ComboBox
        {
            Width = 300,
            MinHeight = 40,
            FontSize = 13,
            FlowDirection = flowDirection
        };
        language.Items.Add("فارسی");
        language.Items.Add("انگلیسی");
        AlignSettingsControl(language);
        language.HorizontalAlignment = contentAlignment;
        language.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        language.Items.Clear();
        language.Items.Add(MakeSettingsOption("فارسی"));
        language.Items.Add(MakeSettingsOption("انگلیسی"));
        language.SelectedIndex = _preferences.Language == "en" ? 1 : 0;

        var saveFolder = new TextBox
        {
            Text = _preferences.SaveFolder,
            MinHeight = 40,
            FontSize = 13,
            Padding = new Thickness(12, 7, 12, 7),
            // Keep file paths logically left-to-right, but align the field with the selected UI language.
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = ltrTextAlignment,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = ltrContentAlignment
        };
        var autoUpdates = new CheckBox
        {
            Content = AppLocalization.T("بررسی خودکار به‌روزرسانی", "Check for updates automatically"),
            IsChecked = _preferences.AutoCheckUpdates,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(autoUpdates);
        var autoDiscovery = new CheckBox
        {
            Content = AppLocalization.T("جست‌وجوی خودکار دستگاه‌های جفت‌شده", "Automatically discover paired devices"),
            IsChecked = _preferences.AutoDiscoverDevices,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(autoDiscovery);
        var showTransferDetails = new CheckBox
        {
            Content = AppLocalization.T("نمایش جزئیات و زمان باقی‌ماندهٔ انتقال", "Show transfer details and estimated time remaining"),
            IsChecked = _preferences.ShowTransferDetails,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(showTransferDetails);
        var autoOpenReceivedFiles = new CheckBox
        {
            Content = AppLocalization.T("بازکردن خودکار فایل پس از دریافت", "Automatically open received files"),
            IsChecked = _preferences.AutoOpenReceivedFiles,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(autoOpenReceivedFiles);
        var snowIntensity = new ComboBox
        {
            Width = 300,
            MinHeight = 40,
            FontSize = 13,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(snowIntensity);
        snowIntensity.HorizontalAlignment = contentAlignment;
        snowIntensity.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        snowIntensity.Items.Add(MakeSettingsOption(AppLocalization.T("کم", "Low")));
        snowIntensity.Items.Add(MakeSettingsOption(AppLocalization.T("معمولی", "Normal")));
        snowIntensity.Items.Add(MakeSettingsOption(AppLocalization.T("زیاد", "High")));
        snowIntensity.SelectedIndex = _preferences.SnowfallIntensity switch
        {
            "low" => 0,
            "high" => 2,
            _ => 1
        };
        var uiAnimations = new CheckBox
        {
            Content = AppLocalization.T("بازخورد نرم دکمه‌ها", "Soft button press animations"),
            IsChecked = _preferences.UiAnimationsEnabled,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(uiAnimations);
        var keepDisplayAwake = new CheckBox
        {
            Content = AppLocalization.T("روشن ماندن صفحه هنگام انتقال فایل", "Keep display awake during file transfers"),
            IsChecked = _preferences.KeepDisplayAwakeDuringTransfer,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(keepDisplayAwake);
        var snowEffect = new CheckBox
        {
            Content = AppLocalization.T("بارش برف تعاملی", "Interactive snowfall"),
            IsChecked = _preferences.SnowEffectEnabled,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(snowEffect);
        var snowEffectHint = new TextBlock
        {
            Text = AppLocalization.T(
                "برف روی لبهٔ بالایی کارت اتصال جمع می‌شود و با در دسترس قرار گرفتن دستگاه ناپدید می‌شود. هرچقدر می‌خواهی گلوله بساز؛ آن را به هر قسمت برنامه بکش و پرتاب کن. در ویندوز برای پاک‌کردن برف، نشانگر ماوس را بدون کلیک روی آن حرکت بده.",
                "Snow gathers along the top edge of the connection card and disappears when a device is reachable. Build as many snowballs as you like, drag them anywhere, and throw them. On Windows, move the mouse over the snow without clicking to brush it away."),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 145, 167, 192)),
            FontSize = 11,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            TextAlignment = textAlignment,
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var diagnostics = new CheckBox
        {
            Content = AppLocalization.T("ثبت گزارش عیب‌یابی", "Enable diagnostic logging"),
            IsChecked = _preferences.DiagnosticsEnabled,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(diagnostics);
        var level = new ComboBox
        {
            Width = 300,
            MinHeight = 40,
            FontSize = 13,
            FlowDirection = flowDirection
        };
        AlignSettingsControl(level);
        level.HorizontalAlignment = contentAlignment;
        level.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        level.Items.Clear();
        level.Items.Add(MakeSettingsOption(AppLocalization.T("جزئیات کامل", "Verbose")));
        level.Items.Add(MakeSettingsOption(AppLocalization.T("اطلاعات", "Information")));
        level.Items.Add(MakeSettingsOption(AppLocalization.T("هشدار", "Warning")));
        level.Items.Add(MakeSettingsOption(AppLocalization.T("خطا", "Error")));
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
            FontSize = 12,
            Padding = new Thickness(11, 9, 11, 9),
            FontFamily = new FontFamily("Consolas"),
            IsSpellCheckEnabled = false,
            // Logs retain left-to-right token order while following the Persian right alignment.
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = ltrTextAlignment,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = ltrContentAlignment
        };
        var reportFeedback = new TextBlock
        {
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 131, 227, 197)),
            FontSize = 12,
            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
            TextAlignment = textAlignment,
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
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
            CornerRadius = new CornerRadius(12),
            FlowDirection = flowDirection,
            HorizontalContentAlignment = contentAlignment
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
        diagnosticsContent.Children.Add(MakeSettingsLabel("سطح گزارش", "Log level"));
        diagnosticsContent.Children.Add(level);
        diagnosticsContent.Children.Add(MakeSettingsLabel("گزارش‌های اخیر", "Recent logs", emphasized: true));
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
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = contentAlignment
        };

        var savedPeerCount = WifiPairingStore.GetPeers().Count;
        var pairedDeviceSummary = MakeSettingsLabel(
            $"دستگاه‌های جفت‌شده: {savedPeerCount}",
            $"Paired devices: {savedPeerCount}");
        var clearPairedDevices = MakeActionButton(AppLocalization.T("حذف همه دستگاه‌های جفت‌شده", "Forget all paired devices"));
        clearPairedDevices.IsEnabled = savedPeerCount > 0 && _sendCancellation is null && _incomingTransferSemaphore.CurrentCount > 0;
        var pairingConfirmation = new StackPanel
        {
            Spacing = 8,
            FlowDirection = flowDirection,
            Visibility = Visibility.Collapsed
        };
        pairingConfirmation.Children.Add(MakeSettingsLabel(
            "با حذف اطلاعات جفت‌سازی، برای انتقال بعدی باید دستگاه‌ها را دوباره جفت کنی.",
            "Forgetting paired devices means you will need to pair them again before the next transfer."));
        var confirmClearPairedDevices = MakeActionButton(AppLocalization.T("تأیید حذف دستگاه‌ها", "Confirm forget devices"));
        var cancelClearPairedDevices = MakeActionButton(AppLocalization.T("لغو", "Cancel"));
        clearPairedDevices.Click += (_, _) =>
        {
            pairingConfirmation.Visibility = Visibility.Visible;
        };
        cancelClearPairedDevices.Click += (_, _) =>
        {
            pairingConfirmation.Visibility = Visibility.Collapsed;
        };
        confirmClearPairedDevices.Click += (_, _) =>
        {
            if (_sendCancellation is not null || _incomingTransferSemaphore.CurrentCount == 0)
            {
                WifiStatusText.Text = AppLocalization.T(
                    "هنگام انتقال فایل نمی‌توان دستگاه‌های جفت‌شده را حذف کرد.",
                    "Paired devices cannot be forgotten during a transfer.");
                pairingConfirmation.Visibility = Visibility.Collapsed;
                return;
            }
            var removed = WifiPairingStore.ClearAll();
            _wifiDevices.Clear();
            GroupDevicesList.SelectedItem = null;
            UpdateDeviceUi();
            pairedDeviceSummary.Text = AppLocalization.T("دستگاه‌های جفت‌شده: 0", "Paired devices: 0");
            clearPairedDevices.IsEnabled = false;
            pairingConfirmation.Visibility = Visibility.Collapsed;
            WifiStatusText.Text = AppLocalization.T(
                $"اطلاعات {removed} دستگاه حذف شد؛ برای انتقال دوباره جفت‌سازی را انجام بده.",
                $"Forgot {removed} paired device(s). Pair again before transferring.");
        };
        pairingConfirmation.Children.Add(confirmClearPairedDevices);
        pairingConfirmation.Children.Add(cancelClearPairedDevices);

        var panel = new StackPanel
        {
            Spacing = 13,
            MinWidth = 0,
            Margin = new Thickness(4, 2, 4, 4),
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        void AddHeading(string fa, string en) =>
            panel.Children.Add(MakeSettingsLabel(fa, en, 14, emphasized: true));

        AddHeading("عمومی", "General");
        panel.Children.Add(MakeSettingsLabel("زبان برنامه", "App language"));
        panel.Children.Add(language);
        panel.Children.Add(autoUpdates);
        panel.Children.Add(autoDiscovery);
        panel.Children.Add(pairedDeviceSummary);
        panel.Children.Add(clearPairedDevices);
        panel.Children.Add(pairingConfirmation);
        panel.Children.Add(MakeSettingsLabel("پوشهٔ ذخیرهٔ فایل‌ها", "File save folder"));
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
        panel.Children.Add(showTransferDetails);
        panel.Children.Add(autoOpenReceivedFiles);
        panel.Children.Add(snowEffect);
        panel.Children.Add(snowEffectHint);
        panel.Children.Add(MakeSettingsLabel("شدت بارش برف", "Snowfall intensity"));
        panel.Children.Add(snowIntensity);
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 44, 69, 94)),
            Margin = new Thickness(0, 3, 0, 2)
        });
        AddHeading("دربارهٔ برنامه", "About");
        var versionRow = new Grid { ColumnSpacing = 12, FlowDirection = flowDirection };
        versionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        versionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var versionLabel = MakeSettingsLabel("نسخهٔ نصب‌شده", "Installed version");
        versionLabel.Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 200, 216, 233));
        versionLabel.VerticalAlignment = VerticalAlignment.Center;
        var installedVersion = new TextBlock
        {
            Text = "v" + UpdateManager.CurrentVersion,
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 131, 227, 197)),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = ltrTextAlignment,
            HorizontalAlignment = HorizontalAlignment.Stretch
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
        AttachSoftButtonInteraction(clearPairedDevices);
        AttachSoftButtonInteraction(confirmClearPairedDevices);
        AttachSoftButtonInteraction(cancelClearPairedDevices);

        var settingsScrollViewer = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Enabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            FlowDirection = flowDirection,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var settingsScrollBar = new ScrollBar
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 10, 4, 10),
            Width = 10,
            Background = new SolidColorBrush(ColorHelper.FromArgb(150, 16, 34, 52)),
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 136, 216, 255)),
            BorderThickness = new Thickness(0),
            Opacity = 0,
            IsTabStop = false,
            FlowDirection = FlowDirection.LeftToRight
        };
        var settingsScrollHost = new Grid
        {
            MaxHeight = 560,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            FlowDirection = flowDirection
        };
        settingsScrollHost.Children.Add(settingsScrollViewer);
        settingsScrollHost.Children.Add(settingsScrollBar);
        AttachAutoHideScrollBar(settingsScrollViewer, settingsScrollBar);
        settingsScrollViewer.SizeChanged += (_, args) =>
        {
            var viewportWidth = args.NewSize.Width;
            if (double.IsFinite(viewportWidth) && viewportWidth > 0)
            {
                panel.Width = Math.Max(
                    0,
                    viewportWidth - panel.Margin.Left - panel.Margin.Right - 14);
            }
        };

        var dialog = new ContentDialog
        {
            Title = new TextBlock
            {
                Text = AppLocalization.T("تنظیمات", "Settings"),
                FontSize = 20,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextAlignment = textAlignment,
                FlowDirection = flowDirection,
                HorizontalAlignment = HorizontalAlignment.Stretch
            },
            FlowDirection = flowDirection,
            Content = settingsScrollHost,
            PrimaryButtonText = AppLocalization.T("ذخیره", "Save"),
            CloseButtonText = AppLocalization.T("بستن", "Close"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = RootGrid.XamlRoot
        };
        dialog.Closed += (_, _) => DetachAutoHideScrollBar(settingsScrollBar);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        _preferences.Language = language.SelectedIndex == 1 ? "en" : "fa";
        _preferences.AutoCheckUpdates = autoUpdates.IsChecked == true;
        _preferences.AutoDiscoverDevices = autoDiscovery.IsChecked == true;
        _preferences.ShowTransferDetails = showTransferDetails.IsChecked == true;
        _preferences.AutoOpenReceivedFiles = autoOpenReceivedFiles.IsChecked == true;
        _preferences.SnowfallIntensity = snowIntensity.SelectedIndex switch
        {
            0 => "low",
            2 => "high",
            _ => "normal"
        };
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
        ApplyTransferDetailsVisibility();
        RefreshTransferExecutionState();
        AppDiagnostics.Configure(_preferences.DiagnosticsEnabled, _preferences.DiagnosticsLevel);
        AppLocalization.Apply(_preferences.Language);
        ApplyLanguageToUi();
        StatusText.Text = AppLocalization.T("تنظیمات ذخیره شد.", "Settings saved.");
    }

    private void ApplyTransferDetailsVisibility()
    {
        var visibility = _preferences.ShowTransferDetails ? Visibility.Visible : Visibility.Collapsed;
        TransferEtaText.Visibility = visibility;
        TransferBytesText.Visibility = visibility;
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
