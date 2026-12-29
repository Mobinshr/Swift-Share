using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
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
    public void LegacyWindowsUpdaterErrorDialogUsesNativeWin32InsteadOfWpf()
    {
        var script = UpdateManager.BuildWindowsUpdaterScript(
            processId: 2147483647,
            downloadedExecutable: @"C:\Users\Test\AppData\Local\Swift Share\Updates\update.exe",
            targetExecutable: @"C:\Users\Test\AppData\Local\Programs\Swift Share\SwiftShare.exe",
            stagedExecutable: @"C:\Users\Test\AppData\Local\Programs\Swift Share\SwiftShare.exe.staged",
            backupExecutable: @"C:\Users\Test\AppData\Local\Programs\Swift Share\SwiftShare.exe.backup",
            logPath: @"C:\Users\Test\AppData\Local\Swift Share\update.log");

        Assert.Contains("user32.dll", script);
        Assert.Contains("MessageBox(IntPtr hWnd, string text, string caption, uint type)", script);
        Assert.DoesNotContain("Presentation" + "Framework", script);
        Assert.DoesNotContain("System" + ".Windows" + ".MessageBox", script);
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
        Assert.Contains("$backupStagingDirectory = $backupDirectory + '.staging'", script);
        Assert.Contains("Copy-Item -LiteralPath $_.FullName -Destination $backupStagingDirectory -Recurse -Force", script);
        Assert.Contains("Move-Item -LiteralPath $backupStagingDirectory -Destination $backupDirectory", script);
        Assert.Contains("Previous complete installation directory restored.", script);
        Assert.Contains("Start-Process -FilePath $target -PassThru", script);
        Assert.Contains("Remove-Item -LiteralPath $installer -Force", script);
    }


    [Fact]
    public async Task ParallelRangeDownloaderReassemblesConcurrentSegmentsExactly()
    {
        var payload = Enumerable.Range(0, UpdateManager.ParallelDownloadSegmentBytes * 2 + 12_345)
            .Select(value => (byte)(value % 251))
            .ToArray();
        var handler = new RangeDownloadHandler(payload);
        using var client = new HttpClient(handler);
        var directory = Path.Combine(Path.GetTempPath(), "SwiftShare-Range-Test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "installer.partial");

        try
        {
            await UpdateManager.DownloadParallelRangesAsync(
                client,
                "https://downloads.example.test/swift-share-installer.exe",
                path,
                payload.Length);

            Assert.Equal(payload, await File.ReadAllBytesAsync(path));
            Assert.Equal(3, handler.RangeRequestCount);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ParallelRangeDownloaderUsesAllConfiguredWorkersConcurrently()
    {
        var expectedConcurrency = UpdateManager.ParallelDownloadWorkers;
        var payload = new byte[UpdateManager.ParallelDownloadSegmentBytes * expectedConcurrency];
        for (var index = 0; index < payload.Length; index++)
            payload[index] = (byte)(index % 251);

        var handler = new ConcurrentRangeDownloadHandler(payload, expectedConcurrency);
        using var client = new HttpClient(handler);
        var directory = Path.Combine(Path.GetTempPath(), "SwiftShare-Parallel-Workers-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "installer.partial");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        try
        {
            await UpdateManager.DownloadParallelRangesAsync(
                client,
                "https://downloads.example.test/swift-share-installer.exe",
                path,
                payload.LongLength,
                token: timeout.Token);

            Assert.Equal(expectedConcurrency, handler.MaximumConcurrentRequests);
            Assert.Equal(payload, await File.ReadAllBytesAsync(path));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class ConcurrentRangeDownloadHandler : HttpMessageHandler
    {
        private readonly byte[] _payload;
        private readonly int _requiredConcurrency;
        private readonly TaskCompletionSource _allWorkersStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _activeRequests;
        private int _maximumConcurrentRequests;

        internal ConcurrentRangeDownloadHandler(byte[] payload, int requiredConcurrency)
        {
            _payload = payload;
            _requiredConcurrency = requiredConcurrency;
        }

        internal int MaximumConcurrentRequests => Volatile.Read(ref _maximumConcurrentRequests);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var active = Interlocked.Increment(ref _activeRequests);
            var observedMaximum = Volatile.Read(ref _maximumConcurrentRequests);
            while (active > observedMaximum)
            {
                var previous = Interlocked.CompareExchange(
                    ref _maximumConcurrentRequests, active, observedMaximum);
                if (previous == observedMaximum) break;
                observedMaximum = previous;
            }

            if (active >= _requiredConcurrency)
                _allWorkersStarted.TrySetResult();

            try
            {
                await _allWorkersStarted.Task.WaitAsync(cancellationToken);
                var requestedRange = request.Headers.Range?.Ranges.SingleOrDefault();
                if (requestedRange is null || requestedRange.From is not long start)
                    throw new InvalidOperationException("The test downloader must request an explicit byte range.");

                var end = requestedRange.To ?? (_payload.LongLength - 1);
                if (start < 0 || end < start || end >= _payload.LongLength)
                    return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);

                var length = checked((int)(end - start + 1));
                var bytes = _payload.AsSpan(checked((int)start), length).ToArray();
                var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
                {
                    Content = new ByteArrayContent(bytes)
                };
                response.Content.Headers.ContentRange =
                    new ContentRangeHeaderValue(start, end, _payload.LongLength);
                return response;
            }
            finally
            {
                Interlocked.Decrement(ref _activeRequests);
            }
        }
    }

    private sealed class RangeDownloadHandler : HttpMessageHandler
    {
        private readonly byte[] _payload;
        private int _rangeRequestCount;

        internal RangeDownloadHandler(byte[] payload) => _payload = payload;

        internal int RangeRequestCount => Volatile.Read(ref _rangeRequestCount);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var requestedRange = request.Headers.Range?.Ranges.SingleOrDefault();
            if (requestedRange is null || requestedRange.From is not long start)
                throw new InvalidOperationException("The test downloader must request an explicit byte range.");

            var end = requestedRange.To ?? (_payload.LongLength - 1);
            if (start < 0 || end < start || end >= _payload.LongLength)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable));

            Interlocked.Increment(ref _rangeRequestCount);
            var length = checked((int)(end - start + 1));
            var bytes = _payload.AsSpan(checked((int)start), length).ToArray();
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(bytes)
            };
            response.Content.Headers.ContentRange =
                new ContentRangeHeaderValue(start, end, _payload.LongLength);
            return Task.FromResult(response);
        }
    }

}
