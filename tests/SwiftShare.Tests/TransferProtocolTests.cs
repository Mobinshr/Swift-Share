using Xunit;
using System.Text.Json;
using System.Security.Cryptography;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class TransferProtocolTests
{
    [Fact]
    public void UpdateAndFileTransferTimeoutsUseBoundedDurations()
    {
        Assert.Equal(15, UpdateManager.DownloadTotalTimeoutMinutes);
        Assert.Equal(3, UpdateManager.DownloadIdleTimeoutMinutes);
        Assert.Equal(30, TransferProtocol.PreAuthenticationTimeoutSeconds);
        Assert.Equal(120, TransferProtocol.TransferIdleTimeoutSeconds);
    }

    [Fact]
    public void LongUnicodeFilenameIsLimitedByUtf8BytesWithoutSplittingRunes()
    {
        var longName = string.Concat(Enumerable.Repeat("م😀", 100)) + ".pdf";
        var safeName = TransferProtocol.SanitizeFileName(longName);
        var encoded = System.Text.Encoding.UTF8.GetBytes(safeName);

        Assert.InRange(encoded.Length, 1, 255);
        Assert.Equal(safeName, System.Text.Encoding.UTF8.GetString(encoded));

        using var frame = new MemoryStream();
        TransferProtocol.WriteHeader(frame, longName, 0, new byte[32]);
        frame.Position = 0;
        var header = TransferProtocol.ReadHeader(frame);
        Assert.Equal(safeName, header.FileName);
    }

    [Fact]
    public void DownloadProgressDoesNotReachOneBeforeIntegrityVerification()
    {
        Assert.Equal(0.5, UpdateManager.GetDownloadProgress(50, 100));
        Assert.Equal(0.99, UpdateManager.GetDownloadProgress(100, 100));
        Assert.Equal(0.99, UpdateManager.GetDownloadProgress(150, 100));
        Assert.Equal(0, UpdateManager.GetDownloadProgress(100, 0));
    }

    [Fact]
    public async Task VerifiedDownloadClosesHashStreamBeforeMovingTheFile()
    {
        var folder = Path.Combine(
            Path.GetTempPath(), "SwiftShare-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var partialPath = Path.Combine(folder, "SwiftShare-update.exe.partial");
            var destinationPath = Path.Combine(folder, "SwiftShare-update.exe");
            var payload = System.Text.Encoding.UTF8.GetBytes("verified installer payload");
            await File.WriteAllBytesAsync(partialPath, payload);
            await File.WriteAllTextAsync(destinationPath, "stale installer");

            var expectedHash = Convert.ToHexString(SHA256.HashData(payload));
            await UpdateManager.FinalizeVerifiedDownloadAsync(
                partialPath, destinationPath, expectedHash);

            Assert.False(File.Exists(partialPath));
            Assert.Equal(payload, await File.ReadAllBytesAsync(destinationPath));

            // An exclusive open proves the verification stream was disposed before the move completed.
            using var exclusiveHandle = new FileStream(
                destinationPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.True(exclusiveHandle.Length > 0);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task FailedHashVerificationDoesNotReplaceExistingInstaller()
    {
        var folder = Path.Combine(
            Path.GetTempPath(), "SwiftShare-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var partialPath = Path.Combine(folder, "SwiftShare-update.exe.partial");
            var destinationPath = Path.Combine(folder, "SwiftShare-update.exe");
            await File.WriteAllTextAsync(partialPath, "tampered payload");
            await File.WriteAllTextAsync(destinationPath, "known good installer");

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                UpdateManager.FinalizeVerifiedDownloadAsync(
                    partialPath, destinationPath, new string('0', 64)));

            Assert.Equal("known good installer", await File.ReadAllTextAsync(destinationPath));
            Assert.True(File.Exists(partialPath));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void WindowsUpdaterStagesBesideTargetAndContainsRollbackAndDiagnostics()
    {
        var script = UpdateManager.BuildWindowsUpdaterScript(
            123,
            @"C:\Users\O'Brien\AppData\Local\Swift Share\Updates\SwiftShare-update.exe",
            @"C:\Apps\Swift Share\SwiftShare.exe",
            @"C:\Apps\Swift Share\.SwiftShare-update-stage.exe",
            @"C:\Apps\Swift Share\SwiftShare.exe.previous",
            @"C:\Users\O'Brien\AppData\Local\Swift Share\update.log");

        Assert.Contains("[System.IO.File]::Move($staged, $target)", script);
        Assert.Contains("Rollback failed", script);
        Assert.Contains("update.log", script);
        Assert.Contains("O''Brien", script);
    }

    [Fact]
    public void WindowsInstallerUpdaterRunsSetupSilentlyAndChecksInstallMarker()
    {
        var script = UpdateManager.BuildWindowsInstallerUpdaterScript(
            321,
            @"C:\Users\O'Brien\AppData\Local\Swift Share\Updates\SwiftShare-Setup.exe",
            @"C:\Users\O'Brien\AppData\Local\Programs\Swift Share\SwiftShare.exe",
            @"D:\Portable\SwiftShare.exe",
            @"C:\Users\O'Brien\AppData\Local\Swift Share\update.log");

        Assert.Contains("/VERYSILENT", script);
        Assert.Contains("/SUPPRESSMSGBOXES", script);
        Assert.Contains(".swiftshare-installed", script);
        Assert.Contains("Start-Sleep -Seconds 5", script);
        Assert.Contains("$backupStagingDirectory = $backupDirectory + '.staging'", script);
        Assert.Contains("Copy-Item -LiteralPath $_.FullName -Destination $backupStagingDirectory -Recurse -Force", script);
        Assert.Contains("Move-Item -LiteralPath $backupStagingDirectory -Destination $backupDirectory", script);
        Assert.Contains("Get-ChildItem -LiteralPath $backupDirectory -Force", script);
        Assert.Contains("Previous complete installation directory restored.", script);
        Assert.Contains("Rollback or restart failed", script);
        Assert.Contains("O''Brien", script);
    }

    [Fact]
    public void WindowsInAppUpdateSelectsSetupInsteadOfPortableExecutable()
    {
        using var manifest = JsonDocument.Parse($$"""
            {
              "version": "0.3.5",
              "notes": "Windows Setup update",
              "windows": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v0.3.5/Swift-Share-v0.3.5-win-x64.exe",
                "sha256": "{{new string('b', 64)}}"
              },
              "windowsInstaller": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v0.3.5/Swift-Share-v0.3.5-win-x64-Setup.exe",
                "sha256": "{{new string('a', 64)}}"
              }
            }
            """);

        var update = UpdateManager.SelectWindowsUpdate(
            manifest.RootElement, "0.3.4", isInstalled: true);

        Assert.NotNull(update);
        Assert.True(update.IsInstaller);
        Assert.False(update.IsMigration);
        Assert.EndsWith("-Setup.exe", update.DownloadUrl);
        Assert.Equal(new string('a', 64), update.Sha256);
    }

    [Fact]
    public void WindowsInstalledVersion100SelectsStable101SetupInstaller()
    {
        using var manifest = JsonDocument.Parse("""
            {
              "version": "1.0.1",
              "notes": "Swift Share maintenance update",
              "windows": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.1/Swift-Share-v1.0.1-win-x64.exe",
                "sha256": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
              },
              "windowsInstaller": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.1/Swift-Share-v1.0.1-win-x64-Setup.exe",
                "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
              }
            }
            """);

        var update = UpdateManager.SelectWindowsUpdate(
            manifest.RootElement, "1.0.0", isInstalled: true);

        Assert.NotNull(update);
        Assert.Equal("1.0.1", update.Version);
        Assert.True(update.IsInstaller);
        Assert.False(update.IsMigration);
        Assert.EndsWith("-Setup.exe", update.DownloadUrl);
        Assert.Equal(new string('a', 64), update.Sha256);
    }

    [Fact]
    public void WindowsPortableEditionMigratesToSetupOnSameVersion()
    {
        using var manifest = JsonDocument.Parse($$"""
            {
              "version": "0.3.4",
              "notes": "Standard Windows edition",
              "windows": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v0.3.4/Swift-Share-v0.3.4-win-x64.exe",
                "sha256": "{{new string('b', 64)}}"
              },
              "windowsInstaller": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v0.3.4/Swift-Share-v0.3.4-win-x64-Setup.exe",
                "sha256": "{{new string('a', 64)}}"
              }
            }
            """);

        var update = UpdateManager.SelectWindowsUpdate(
            manifest.RootElement, "0.3.4", isInstalled: false);

        Assert.NotNull(update);
        Assert.True(update.IsInstaller);
        Assert.True(update.IsMigration);
        Assert.EndsWith("-Setup.exe", update.DownloadUrl);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WindowsUpdateRefusesNewReleaseWithoutSetupInstaller(bool isInstalled)
    {
        using var manifest = JsonDocument.Parse($$"""
            {
              "version": "0.3.5",
              "notes": "Missing Setup must fail safely",
              "windows": {
                "url": "https://github.com/Mobinshr/Swift-Share/releases/download/v0.3.5/Swift-Share-v0.3.5-win-x64.exe",
                "sha256": "{{new string('b', 64)}}"
              }
            }
            """);

        Assert.Throws<InvalidDataException>(() =>
            UpdateManager.SelectWindowsUpdate(manifest.RootElement, "0.3.4", isInstalled));
    }


    [Fact]
    public void WindowsLatestStableReleaseSelectsOnlyVersionedSetupUsingGitHubDigest()
    {
        using var release = JsonDocument.Parse($$"""
            {
              "tag_name": "v1.0.3",
              "draft": false,
              "prerelease": false,
              "body": "App version: 1.0.3\nPackage: com.swiftshare.android\nVersion code: 1000301\nWindows Setup file: Swift-Share-v1.0.3-win-x64-Setup.exe\n\n## Changes\n- Unified updater.",
              "assets": [
                {
                  "name": "Swift-Share-v1.0.3-win-x64.exe",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64.exe",
                  "digest": "sha256:{{new string('b', 64)}}"
                },
                {
                  "name": "Swift-Share-v1.0.3-win-x64-compact.exe",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64-compact.exe",
                  "digest": "sha256:{{new string('c', 64)}}"
                },
                {
                  "name": "Swift-Share-v1.0.3-win-x64-Setup.exe",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64-Setup.exe",
                  "digest": "sha256:{{new string('a', 64)}}"
                },
                {
                  "name": "Swift-Share-v1.0.3.apk",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3.apk",
                  "digest": "sha256:{{new string('d', 64)}}"
                }
              ]
            }
            """);

        var update = UpdateManager.SelectWindowsReleaseUpdate(
            release.RootElement, "1.0.2", isInstalled: true);

        Assert.NotNull(update);
        Assert.Equal("1.0.3", update.Version);
        Assert.True(update.IsInstaller);
        Assert.False(update.IsMigration);
        Assert.EndsWith("-Setup.exe", update.DownloadUrl);
        Assert.Equal(new string('a', 64), update.Sha256);
        Assert.Equal("- Unified updater.", update.Notes);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WindowsLatestUpdaterIgnoresDraftAndPrerelease(bool draft, bool prerelease)
    {
        using var release = JsonDocument.Parse($$"""
            {
              "tag_name": "v1.0.3",
              "draft": {{draft.ToString().ToLowerInvariant()}},
              "prerelease": {{prerelease.ToString().ToLowerInvariant()}},
              "body": "App version: 1.0.3\nWindows Setup file: Swift-Share-v1.0.3-win-x64-Setup.exe",
              "assets": []
            }
            """);

        Assert.Null(UpdateManager.SelectWindowsReleaseUpdate(
            release.RootElement, "1.0.2", isInstalled: true));
    }

    [Fact]
    public void WindowsLatestUpdaterRequiresTheExactSetupAsset()
    {
        using var release = JsonDocument.Parse("""
            {
              "tag_name": "v1.0.3",
              "draft": false,
              "prerelease": false,
              "body": "App version: 1.0.3\nWindows Setup file: Swift-Share-v1.0.3-win-x64-Setup.exe",
              "assets": [
                {
                  "name": "Swift-Share-v1.0.3-win-x64.exe",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64.exe",
                  "digest": "sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
                }
              ]
            }
            """);

        Assert.Throws<InvalidDataException>(() =>
            UpdateManager.SelectWindowsReleaseUpdate(
                release.RootElement, "1.0.2", isInstalled: true));
    }

    [Fact]
    public void WindowsPortableVersionCanMigrateThroughLatestReleaseSetup()
    {
        using var release = JsonDocument.Parse($$"""
            {
              "tag_name": "v1.0.3",
              "draft": false,
              "prerelease": false,
              "body": "App version: 1.0.3\nWindows Setup file: Swift-Share-v1.0.3-win-x64-Setup.exe",
              "assets": [
                {
                  "name": "Swift-Share-v1.0.3-win-x64-Setup.exe",
                  "browser_download_url": "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64-Setup.exe",
                  "digest": "sha256:{{new string('a', 64)}}"
                }
              ]
            }
            """);

        var update = UpdateManager.SelectWindowsReleaseUpdate(
            release.RootElement, "1.0.3", isInstalled: false);

        Assert.NotNull(update);
        Assert.True(update.IsInstaller);
        Assert.True(update.IsMigration);
    }

    [Fact]
    public void WindowsUpdaterExtractsOnlyTheChangesSection()
    {
        const string body = """
            App version: 2.9.0
            Package: com.swiftshare.android
            APK file: Swift-Share-v2.9.0.apk
            Windows Setup file: Swift-Share-v2.9.0-win-x64-Setup.exe

            ## Changes
            - Windows transfer dashboard updated.
            - Android Persian and English language support.

            ## Included
            - Android APK.
            - Windows installer.
            """;

        Assert.Equal(
            "- Windows transfer dashboard updated.\n- Android Persian and English language support.",
            UpdateManager.ExtractReleaseNotes(body));
    }

    [Fact]
    public void TransferProgressIsThrottledButAlwaysReportsCompletion()
    {
        var received = new List<double>();
        var sink = new RecordingProgress(received);
        var throttle = new ProgressUpdateThrottle(sink, TimeSpan.FromHours(1));

        throttle.Report(0.1);
        throttle.Report(0.2);
        throttle.Report(0.7);
        throttle.Report(1.0);

        Assert.Equal(new[] { 0.1, 1.0 }, received);
    }

    private sealed class RecordingProgress(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }

    [Fact]
    public void HeaderRoundTripsNameSizeAndSha256()
    {
        var digest = SHA256.HashData("sample payload"u8.ToArray());
        using var stream = new MemoryStream();

        TransferProtocol.WriteHeader(stream, "report.pdf", 123456, digest);
        stream.Position = 0;

        var decoded = TransferProtocol.ReadHeader(stream);
        Assert.Equal("report.pdf", decoded.FileName);
        Assert.Equal(123456, decoded.FileSize);
        Assert.Equal(digest, decoded.Sha256);
    }

    [Fact]
    public void HeaderStripsSenderSuppliedPath()
    {
        using var stream = new MemoryStream();
        TransferProtocol.WriteHeader(stream, @"..\private\document.txt", 0, new byte[32]);
        stream.Position = 0;

        var decoded = TransferProtocol.ReadHeader(stream);
        Assert.Equal("document.txt", decoded.FileName);
    }

    [Fact]
    public void HeaderRejectsThePreviousProtocolVersion()
    {
        using var stream = new MemoryStream();
        stream.Write("SWFT"u8);
        Span<byte> header = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header[..4], 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(header.Slice(4, 8), 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.Slice(12, 4), 1);
        stream.Write(header);
        stream.WriteByte((byte)'a');
        stream.Write(new byte[32]);
        stream.Position = 0;

        Assert.Throws<InvalidDataException>(() => TransferProtocol.ReadHeader(stream));
    }

    [Fact]
    public void HeaderRejectsOutOfRangeFileSize()
    {
        using var stream = new MemoryStream();
        TransferProtocol.WriteHeader(stream, "file.bin", 0, new byte[32]);
        var bytes = stream.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(8, 8), long.MaxValue);
        using var invalid = new MemoryStream(bytes);

        Assert.Throws<InvalidDataException>(() => TransferProtocol.ReadHeader(invalid));
    }

    [Theory]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("../folder/payload.bin", "payload.bin")]
    [InlineData("", "received-file")]
    public void FileNamesAreMadeSafe(string input, string expected)
    {
        Assert.Equal(expected, TransferProtocol.SanitizeFileName(input));
    }
    [Fact]
    public async Task SendFileAsyncHonorsCancellationBeforeSendingData()
    {
        var path = Path.Combine(Path.GetTempPath(), $"swift-share-cancel-{Guid.NewGuid():N}.bin");
        await File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3, 4 });
        try
        {
            using var stream = new MemoryStream();
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => TransferProtocol.SendFileAsync(stream, path, null, cancellation.Token));

            Assert.Equal(0, stream.Length);
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public async Task DownloadFinalizationUsesAlreadyCalculatedHashAndMovesOnlyVerifiedFile()
    {
        var folder = Path.Combine(
            Path.GetTempPath(), "SwiftShare-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var partialPath = Path.Combine(folder, "SwiftShare-update.exe.partial");
            var destinationPath = Path.Combine(folder, "SwiftShare-update.exe");
            var payload = System.Text.Encoding.UTF8.GetBytes("verified in-flight installer payload");
            await File.WriteAllBytesAsync(partialPath, payload);
            await File.WriteAllTextAsync(destinationPath, "stale installer");

            var digest = SHA256.HashData(payload);
            UpdateManager.FinalizeVerifiedDownloadFromHash(
                partialPath, destinationPath, Convert.ToHexString(digest), digest);

            Assert.False(File.Exists(partialPath));
            Assert.Equal(payload, await File.ReadAllBytesAsync(destinationPath));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadFinalizationWithWrongInFlightHashKeepsPreviousInstaller()
    {
        var folder = Path.Combine(
            Path.GetTempPath(), "SwiftShare-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var partialPath = Path.Combine(folder, "SwiftShare-update.exe.partial");
            var destinationPath = Path.Combine(folder, "SwiftShare-update.exe");
            await File.WriteAllTextAsync(partialPath, "tampered payload");
            await File.WriteAllTextAsync(destinationPath, "known good installer");

            Assert.Throws<InvalidDataException>(() =>
                UpdateManager.FinalizeVerifiedDownloadFromHash(
                    partialPath, destinationPath, new string('0', 64), SHA256.HashData("tampered payload"u8.ToArray())));

            Assert.Equal("known good installer", await File.ReadAllTextAsync(destinationPath));
            Assert.True(File.Exists(partialPath));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void WindowsUpdaterDownloadUsesLargeBufferedIoAndThrottledProgress()
    {
        Assert.Equal(5 * 1024 * 1024, UpdateManager.DownloadBufferSizeBytes);
        Assert.Equal(250, UpdateManager.DownloadProgressIntervalMilliseconds);
    }

}
