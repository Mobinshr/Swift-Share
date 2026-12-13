using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class UpdateManagerTests
{
    [Fact]
    public void ExtractReleaseNotesReadsPersianSectionAndStopsAtNextHeading()
    {
        const string body = "App version: 3.1.1\n" +
            "Windows Setup file: Swift-Share-v3.1.1-win-x64-Setup.exe\n\n" +
            "## تغییرات\n" +
            "- توضیحات بروزرسانی فارسی و خلاصه شد.\n" +
            "- نوار پیشرفت دانلود بهبود یافت.\n\n" +
            "## جزئیات فنی\n" +
            "- این متن نباید در پنجره بروزرسانی نمایش داده شود.";

        Assert.Equal(
            "- توضیحات بروزرسانی فارسی و خلاصه شد.\n- نوار پیشرفت دانلود بهبود یافت.",
            UpdateManager.ExtractReleaseNotes(body));
    }

    [Fact]
    public void ExtractReleaseNotesReturnsEmptyWhenNoChangeSectionExists()
    {
        Assert.Equal(string.Empty, UpdateManager.ExtractReleaseNotes("App version: 3.1.1"));
    }
    [Fact]
    public void WindowsUpdaterUsesLargeDownloadBuffer()
    {
        Assert.Equal(1024 * 1024, UpdateManager.DownloadBufferSizeBytes);
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(50, 100, 0.5)]
    [InlineData(100, 100, 0.99)]
    [InlineData(150, 100, 0.99)]
    public void DownloadProgressIsBoundedUntilVerification(long received, long total, double expected)
    {
        Assert.Equal(expected, UpdateManager.GetDownloadProgress(received, total), 6);
    }

}
