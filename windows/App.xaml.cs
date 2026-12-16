using System.Windows;
using System.Windows.Threading;

namespace SwiftShare;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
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

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);

        try
        {
            var preferences = AppPreferences.Load();
            AppDiagnostics.Configure(preferences.DiagnosticsEnabled, preferences.DiagnosticsLevel);
            AppLocalization.Apply(preferences.Language);

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();

            AppDiagnostics.Write(
                $"Startup completed. Version={UpdateManager.CurrentVersion}; " +
                $"OS={Environment.OSVersion}; 64BitProcess={Environment.Is64BitProcess}");
        }
        catch (Exception error)
        {
            AppDiagnostics.WriteException("Application startup failed", error);
            MessageBox.Show(
                "Swift Share could not start. The error details were saved here:\n\n" +
                AppDiagnostics.LogFilePath + "\n\n" + error.Message,
                "Swift Share - Startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        AppDiagnostics.WriteException("Unhandled WPF dispatcher exception", e.Exception);
        e.Handled = true;
        MessageBox.Show(
            "Swift Share encountered an unexpected error and must close.\n\n" +
            "A diagnostic log was saved here:\n" + AppDiagnostics.LogFilePath + "\n\n" +
            e.Exception.Message,
            "Swift Share - Application error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        Shutdown(1);
    }
}
