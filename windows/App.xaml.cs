using System.Windows;

namespace SwiftShare;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        AppLocalization.Apply(AppPreferences.Load().Language);
        base.OnStartup(e);
    }
}