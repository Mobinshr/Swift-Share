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
            LogExceptionChain("Unhandled WinUI exception", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error)
                LogExceptionChain("Unhandled application-domain exception", error);
            else
                AppDiagnostics.Write("Unhandled application-domain exception: " + args.ExceptionObject);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogExceptionChain("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }

    private static void LogExceptionChain(string context, Exception exception)
    {
        var current = exception;
        var depth = 0;
        while (current is not null && depth < 8)
        {
            AppDiagnostics.Error(
                "Startup",
                $"{context}; InnerDepth={depth}; Type={current.GetType().FullName}; " +
                $"HResult=0x{current.HResult:X8}; Message={current.Message}",
                current);
            current = current.InnerException;
            depth++;
        }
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
            LogExceptionChain("WinUI application startup failed", error);
            throw;
        }
    }
}