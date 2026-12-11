using System.Windows;

namespace SwiftShare;

internal partial class UpdateWindow : Window
{
    internal event EventHandler? DownloadRequested;

    internal UpdateWindow(string currentVersion, string newVersion, string notes)
    {
        InitializeComponent();
        FlowDirection = AppLocalization.CurrentLanguage == "fa"
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
        TitleText.Text = AppLocalization.T("تغییرات نسخهٔ جدید", "What's new");
        SubtitleText.Text = AppLocalization.T(
            "جزئیات نسخه را بررسی کنید و سپس دانلود را آغاز کنید.",
            "Review the release details before downloading.");
        CurrentLabel.Text = AppLocalization.T("نسخهٔ فعلی", "Installed version");
        NewLabel.Text = AppLocalization.T("نسخهٔ جدید", "New version");
        ChangesLabel.Text = AppLocalization.T("تغییرات این نسخه", "What's changed");
        CurrentVersionText.Text = currentVersion;
        NewVersionText.Text = newVersion;
        ChangesText.Text = string.IsNullOrWhiteSpace(notes)
            ? AppLocalization.T("برای این نسخه یادداشت تغییری ثبت نشده است.", "No release notes were provided for this version.")
            : notes;
        StatusText.Text = AppLocalization.T("فایل نصب هنوز دانلود نشده است.", "The installer has not been downloaded yet.");
        LaterButton.Content = AppLocalization.T("بعداً", "Later");
        DownloadButton.Content = AppLocalization.T("دانلود و نصب", "Download and install");
        DownloadProgress.Value = 0;
        ProgressPercent.Text = "0%";
    }

    private void Download_Click(object sender, RoutedEventArgs e)
    {
        DownloadButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        DownloadRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Later_Click(object sender, RoutedEventArgs e)
    {
        if (DownloadButton.IsEnabled)
            DialogResult = false;
    }

    internal void SetUpdateState(string status, bool busy, double? progress = null)
    {
        StatusText.Text = status;
        DownloadButton.IsEnabled = !busy;
        LaterButton.IsEnabled = !busy;
        if (progress is not null)
        {
            var value = Math.Clamp(progress.Value, 0d, 1d);
            DownloadProgress.Value = value * 100d;
            ProgressPercent.Text = value.ToString("P0");
        }
    }
}