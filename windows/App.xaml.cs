using System.Windows;

namespace SwiftShare;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        AppSettings.ApplyLanguage();
        base.OnStartup(e);
    }
}
