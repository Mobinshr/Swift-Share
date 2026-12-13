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
            _preferences.Save();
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