using System.Text.Json;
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
        Assert.Equal(5 * 1024 * 1024, UpdateManager.DownloadBufferSizeBytes);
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

    [Fact]
    public void SelectWindowsReleaseUpdateUsesTheExactVersionedSetupAssetAndSha256()
    {
        const string version = "3.5.2";
        const string digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var body = string.Join("\n",
            "App version: 3.5.2",
            "Windows Setup file: Swift-Share-v3.5.2-win-x64-Setup.exe",
            "",
            "## تغییرات",
            "- خروجی گزارش عیب‌یابی متنی شد.");

        using var release = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            tag_name = "v3.5.2",
            draft = false,
            prerelease = false,
            body,
            assets = new[]
            {
                new
                {
                    name = "Swift-Share-v3.5.2-win-x64-Setup.exe",
                    browser_download_url = "https://github.com/Mobinshr/Swift-Share/releases/download/v3.5.2/Swift-Share-v3.5.2-win-x64-Setup.exe",
                    digest
                },
                new
                {
                    name = "Swift-Share-v3.5.2.exe",
                    browser_download_url = "https://github.com/Mobinshr/Swift-Share/releases/download/v3.5.2/Swift-Share-v3.5.2.exe",
                    digest
                }
            }
        }));

        var update = UpdateManager.SelectWindowsReleaseUpdate(
            release.RootElement, currentVersion: "3.5.1", isInstalled: true);

        Assert.NotNull(update);
        Assert.Equal(version, update.Version);
        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", update.Sha256);
        Assert.EndsWith("Swift-Share-v3.5.2-win-x64-Setup.exe", update.DownloadUrl);
        Assert.True(update.IsInstaller);
        Assert.False(update.IsMigration);
        Assert.Contains("خروجی گزارش عیب‌یابی متنی شد", update.Notes);
    }

    [Fact]
    public void WindowsInstallerUpdaterScriptContainsInstallVerificationAndRollbackSteps()
    {
        var script = UpdateManager.BuildWindowsInstallerUpdaterScript(
            processId: 2147483647,
            downloadedInstaller: @"C:\Users\Test's\AppData\Local\Swift Share\Updates\setup.exe",
            targetExecutable: @"C:\Users\Test\AppData\Local\Programs\Swift Share\SwiftShare.exe",
            fallbackExecutable: @"C:\Users\Test\Downloads\SwiftShare.exe",
            logPath: @"C:\Users\Test\AppData\Local\Swift Share\update.log");

        Assert.Contains("$installer = 'C:\\Users\\Test''s\\AppData\\Local\\Swift Share\\Updates\\setup.exe'", script);
        Assert.Contains("Start-Process -FilePath $installer -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' -Wait -PassThru", script);
        Assert.Contains("$marker = Join-Path $targetDirectory '.swiftshare-installed'", script);
        Assert.Contains("Setup completed without writing the installation marker.", script);
        Assert.Contains("Previous installed executable restored.", script);
        Assert.Contains("Start-Process -FilePath $target -PassThru", script);
        Assert.Contains("Remove-Item -LiteralPath $installer -Force", script);
    }

}
