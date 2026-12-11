using System.Windows;
using System.Windows.Controls;

namespace SwiftShare;

public partial class SettingsWindow : Window
{
    internal string SelectedTransport { get; private set; }

    internal SettingsWindow(string preferredTransport, string version)
    {
        InitializeComponent();
        SelectedTransport = preferredTransport;
        VersionText.Text = "نسخه " + version;
        PreferredTransportCombo.SelectedIndex = preferredTransport == "bluetooth" ? 1 : 0;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (PreferredTransportCombo.SelectedItem is ComboBoxItem item &&
            item.Tag is string value)
            SelectedTransport = value;
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
