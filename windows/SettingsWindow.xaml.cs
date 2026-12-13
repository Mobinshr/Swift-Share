using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SwiftShare;

public partial class SettingsWindow : Window
{
    private readonly AppPreferences _preferences;

    internal event EventHandler? CheckUpdatesRequested;

    internal SettingsWindow(AppPreferences preferences, string version)
    {
        InitializeComponent();
        _preferences = preferences;
        FlowDirection = preferences.Language == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = preferences.Language == "fa" ? "تنظیمات" : "Settings";
        VersionText.Text = (preferences.Language == "fa" ? "نسخه " : "Version ") + version;
        LanguageCombo.SelectedIndex = preferences.Language == "en" ? 1 : 0;
        TransportCombo.SelectedIndex = preferences.PreferredTransport == "bluetooth" ? 1 : 0;
        AutoUpdatesCheck.IsChecked = preferences.AutoCheckUpdates;
        SaveFolderText.Text = preferences.SaveFolder;
        DiagnosticsEnabledCheck.IsChecked = preferences.DiagnosticsEnabled;
        DiagnosticsLevelCombo.SelectedIndex = preferences.DiagnosticsLevel switch
        {
            "VERBOSE" => 0,
            "WARNING" => 2,
            "ERROR" => 3,
            _ => 1
        };
        RefreshDiagnosticLogs();
    }

    internal void SetUpdateState(string status, string buttonText, bool busy, double? progress = null)
    {
        UpdateStatusText.Text = status;
        UpdateButton.Content = buttonText;
        UpdateButton.IsEnabled = !busy;
        UpdateProgressBar.Visibility = progress.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (progress.HasValue)
            UpdateProgressBar.Value = Math.Clamp(progress.Value * 100d, 0d, 100d);
    }

    private void CheckUpdates_Click(object sender, RoutedEventArgs e) =>
        CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);

    private void RefreshDiagnosticLogs_Click(object sender, RoutedEventArgs e) =>
        RefreshDiagnosticLogs();

    private void RefreshDiagnosticLogs()
    {
        DiagnosticLogText.Text = AppDiagnostics.ReadRecent(180);
        DiagnosticsSummaryText.Text = AppDiagnostics.GetSummary();
        if (string.IsNullOrWhiteSpace(DiagnosticLogText.Text))
            DiagnosticLogText.Text = _preferences.Language == "en"
                ? "No diagnostic entries have been recorded yet."
                : "هنوز گزارشی ثبت نشده است.";
    }

    private void ExportDiagnosticLogs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = _preferences.Language == "en" ? "Export diagnostic report" : "خروجی گزارش عیب‌یابی",
            Filter = "Diagnostic archive (*.zip)|*.zip",
            FileName = "Swift-Share-diagnostics.zip",
            AddExtension = true,
            DefaultExt = ".zip"
        };

        if (dialog.ShowDialog(this) != true) return;
        try
        {
            AppDiagnostics.Export(dialog.FileName);
            DiagnosticsSummaryText.Text = _preferences.Language == "en"
                ? "Diagnostic archive exported successfully."
                : "گزارش عیب‌یابی با موفقیت خروجی گرفته شد.";
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message,
                _preferences.Language == "en" ? "Export failed" : "خروجی گزارش ناموفق بود",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearDiagnosticLogs_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            _preferences.Language == "en"
                ? "Delete all saved diagnostic logs?"
                : "همه گزارش‌های ذخیره‌شده پاک شوند؟",
            _preferences.Language == "en" ? "Clear diagnostics" : "پاک کردن گزارش‌ها",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        AppDiagnostics.Clear();
        RefreshDiagnosticLogs();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var isEnglish = _preferences.Language == "en";
        var initial = Directory.Exists(SaveFolderText.Text) ? SaveFolderText.Text : AppPreferences.DefaultSaveFolder;
        var dialog = new OpenFolderDialog
        {
            Title = isEnglish ? "Choose received files folder" : "انتخاب پوشه ذخیره فایل‌های دریافتی",
            InitialDirectory = initial
        };
        if (dialog.ShowDialog(this) == true)
            SaveFolderText.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var language = (LanguageCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var transport = (TransportCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var folder = string.IsNullOrWhiteSpace(SaveFolderText.Text)
            ? AppPreferences.DefaultSaveFolder
            : Environment.ExpandEnvironmentVariables(SaveFolderText.Text.Trim());

        try
        {
            Directory.CreateDirectory(folder);
            _preferences.Language = language == "en" ? "en" : "fa";
            _preferences.PreferredTransport = transport == "bluetooth" ? "bluetooth" : "wifi";
            _preferences.AutoCheckUpdates = AutoUpdatesCheck.IsChecked == true;
            _preferences.SaveFolder = Path.GetFullPath(folder);
            _preferences.DiagnosticsEnabled = DiagnosticsEnabledCheck.IsChecked == true;
            _preferences.DiagnosticsLevel = (DiagnosticsLevelCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() switch
            {
                "VERBOSE" => "VERBOSE",
                "WARNING" => "WARNING",
                "ERROR" => "ERROR",
                _ => "INFO"
            };
            _preferences.Save();
            AppDiagnostics.Configure(_preferences.DiagnosticsEnabled, _preferences.DiagnosticsLevel);
            AppDiagnostics.Info("Settings", "Application settings saved.");
            AppLocalization.Apply(_preferences.Language);
            DialogResult = true;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message,
                _preferences.Language == "en" ? "Settings error" : "خطا در تنظیمات",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}