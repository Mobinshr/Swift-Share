using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SwiftShare;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        FlowDirection = AppSettings.Current.Language == "fa"
            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        LanguageComboBox.SelectedIndex = AppSettings.Current.Language == "en" ? 1 : 0;
        AutoUpdatesCheckBox.IsChecked = AppSettings.Current.AutoCheckUpdates;
        SaveFolderTextBox.Text = AppSettings.Current.SaveFolder;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = AppSettings.Current.Language == "en" ? "Choose save folder" : "انتخاب پوشهٔ ذخیره",
            InitialDirectory = Directory.Exists(SaveFolderTextBox.Text)
                ? SaveFolderTextBox.Text : AppSettings.DefaultSaveFolder
        };
        if (dialog.ShowDialog(this) == true)
            SaveFolderTextBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var selectedLanguage = (LanguageComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var folder = string.IsNullOrWhiteSpace(SaveFolderTextBox.Text)
            ? AppSettings.DefaultSaveFolder
            : Environment.ExpandEnvironmentVariables(SaveFolderTextBox.Text.Trim());

        try
        {
            Directory.CreateDirectory(folder);
            AppSettings.Current.Language = selectedLanguage == "en" ? "en" : "fa";
            AppSettings.Current.AutoCheckUpdates = AutoUpdatesCheckBox.IsChecked == true;
            AppSettings.Current.SaveFolder = folder;
            AppSettings.Save();
            AppSettings.ApplyLanguage();
            DialogResult = true;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message,
                AppSettings.Current.Language == "en" ? "Settings error" : "خطا در تنظیمات",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}