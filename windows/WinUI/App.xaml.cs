using Microsoft.UI.Xaml;
using SwiftShare;

namespace SwiftShare.WinUI;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        RequestedTheme = ApplicationTheme.Dark;
        UnhandledException += (_, args) =>
        {
            AppDiagnostics.WriteException("Unhandled WinUI exception", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error)
                AppDiagnostics.WriteException("Unhandled application-domain exception", error);
            else
                AppDiagnostics.Write("Unhandled application-domain exception: " + args.ExceptionObject);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppDiagnostics.WriteException("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var preferences = AppPreferences.Load();
            AppDiagnostics.Configure(preferences.DiagnosticsEnabled, preferences.DiagnosticsLevel);
            AppLocalization.Apply(preferences.Language);
            _window = new MainWindow(preferences);
            _window.Activate();
            AppDiagnostics.Write(
                $"Startup completed. Version={UpdateManager.CurrentVersion}; " +
                $"UI=WinUI 3; OS={Environment.OSVersion}; 64BitProcess={Environment.Is64BitProcess}");
        }
        catch (Exception error)
        {
            AppDiagnostics.WriteException("WinUI application startup failed", error);
            throw;
        }
    }
}