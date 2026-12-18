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
            var location = "";
            foreach (var propertyName in new[] { "LineNumber", "LinePosition" })
            {
                var property = current.GetType().GetProperty(propertyName);
                if (property is null) continue;
                try
                {
                    location += $"; {propertyName}={property.GetValue(current)}";
                }
                catch
                {
                    // Diagnostic property may not be readable on every WinUI runtime.
                }
            }

            AppDiagnostics.Error(
                "Startup",
                $"{context}; InnerDepth={depth}; Type={current.GetType().FullName}; " +
                $"HResult=0x{current.HResult:X8}{location}; Message={current.Message}",
                current);

            foreach (System.Collections.DictionaryEntry entry in current.Data)
            {
                AppDiagnostics.Error(
                    "Startup",
                    $"{context}; ExceptionData[{entry.Key}]={entry.Value}");
            }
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