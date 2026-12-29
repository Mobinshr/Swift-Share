using System.Net.Http;
using System.Diagnostics;
using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwiftShare;

internal sealed record AppUpdate(string Version, string Notes, string DownloadUrl, string Sha256, bool IsInstaller = false, bool IsMigration = false);

internal static class UpdateManager
{
    private const string ReleasesApi =
        "https://api.github.com/repos/Mobinshr/Swift-Share/releases/latest";
    private const long MaximumInstallerBytes = 400L * 1024L * 1024L;
    internal const int DownloadBufferSizeBytes = 5 * 1024 * 1024;
    internal const int ParallelDownloadSegmentBytes = 8 * 1024 * 1024;
    internal const int ParallelDownloadMinimumBytes = 16 * 1024 * 1024;
    internal const int ParallelDownloadWorkers = 6;
    internal const int DownloadProgressIntervalMilliseconds = 250;
    internal const int DownloadTotalTimeoutMinutes = 15;
    internal const int DownloadIdleTimeoutMinutes = 3;
    private static readonly HttpClient Http = CreateHttpClient();

    private sealed class ByteRangeNotSupportedException : IOException
    {
        internal ByteRangeNotSupportedException()
            : base("The download host stopped honoring HTTP byte-range requests.") { }
    }

    private static HttpClient CreateHttpClient()
    {
        // Release downloads use parallel byte ranges. Some HTTP/2 hosts advertise a
        // per-connection stream limit; allow additional HTTP/2 connections so all
        // configured range workers can download at the same time.
        var handler = new SocketsHttpHandler
        {
            EnableMultipleHttp2Connections = true,
            MaxConnectionsPerServer = ParallelDownloadWorkers
        };
        var client = new HttpClient(handler)
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Swift-Share-Updater", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    internal static async Task<AppUpdate?> CheckForUpdateAsync(
        string currentVersion,
        bool isInstalled,
        CancellationToken token = default)
    {
        using var metadataTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        metadataTimeout.CancelAfter(TimeSpan.FromSeconds(45));
        var metadataToken = metadataTimeout.Token;

        using var releaseResponse = await Http.GetAsync(ReleasesApi, metadataToken);
        releaseResponse.EnsureSuccessStatusCode();
        await using var releaseStream = await releaseResponse.Content.ReadAsStreamAsync(metadataToken);
        using var release = await JsonDocument.ParseAsync(
            releaseStream, cancellationToken: metadataToken);

        return SelectWindowsReleaseUpdate(
            release.RootElement, currentVersion, isInstalled);
    }

    internal static AppUpdate? SelectWindowsReleaseUpdate(
        JsonElement release,
        string currentVersion,
        bool isInstalled)
    {
        if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
            return null;
        if (release.TryGetProperty("prerelease", out var prerelease) &&
            prerelease.ValueKind == JsonValueKind.True)
            return null;

        var body = release.TryGetProperty("body", out var bodyElement)
            ? bodyElement.GetString() ?? string.Empty
            : string.Empty;
        var tag = release.TryGetProperty("tag_name", out var tagElement)
            ? tagElement.GetString() ?? string.Empty
            : string.Empty;
        var tagVersion = tag.StartsWith("v", StringComparison.OrdinalIgnoreCase)
            ? tag[1..]
            : tag;
        var version = ReadReleaseField(body, "App version:") ?? tagVersion;

        if (!Version.TryParse(version, out _) ||
            !string.Equals(version, tagVersion, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The latest GitHub release has invalid or inconsistent version metadata.");

        var isNewer = IsNewerVersion(version, currentVersion);
        var isMigration = !isInstalled &&
            string.Equals(version, currentVersion, StringComparison.OrdinalIgnoreCase);
        if (!isNewer && !isMigration)
            return null;

        var declaredSetupName = ReadReleaseField(body, "Windows Setup file:");
        var expectedAssetName = $"Swift-Share-v{version}-win-x64-Setup.exe";
        if (string.IsNullOrWhiteSpace(declaredSetupName) ||
            !string.Equals(declaredSetupName, expectedAssetName, StringComparison.Ordinal))
            throw new InvalidDataException("The Windows Setup filename in release metadata is missing or inconsistent.");

        if (!release.TryGetProperty("assets", out var assets) ||
            assets.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("The latest release does not contain a Windows Setup installer.");

        JsonElement setupAsset = default;
        var found = false;
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.TryGetProperty("name", out var name) &&
                string.Equals(name.GetString(), declaredSetupName, StringComparison.Ordinal))
            {
                setupAsset = asset;
                found = true;
                break;
            }
        }
        if (!found)
            throw new InvalidDataException("The latest release is missing its required Windows Setup installer.");

        var url = setupAsset.TryGetProperty("browser_download_url", out var urlElement)
            ? urlElement.GetString() ?? string.Empty
            : string.Empty;
        if (!url.StartsWith(
                "https://github.com/Mobinshr/Swift-Share/releases/download/",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The update download URL is not trusted.");

        var digest = setupAsset.TryGetProperty("digest", out var digestElement)
            ? digestElement.GetString() ?? string.Empty
            : string.Empty;
        var hash = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
            ? digest[7..].ToLowerInvariant()
            : digest.ToLowerInvariant();
        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
            throw new InvalidDataException("The latest Setup installer does not have a valid SHA-256 digest.");

        return new AppUpdate(
            version,
            ExtractReleaseNotes(body),
            url,
            hash,
            IsInstaller: true,
            IsMigration: isMigration);
    }

    private static string? ReadReleaseField(string body, string fieldName)
    {
        foreach (var line in body.Split('\n'))
        {
            var trimmed = line.Trim().TrimEnd('\r');
            if (trimmed.StartsWith(fieldName, StringComparison.OrdinalIgnoreCase))
                return trimmed[fieldName.Length..].Trim();
        }
        return null;
    }

    internal static string ExtractReleaseNotes(string body)
    {
        var lines = body.Replace("\r", string.Empty).Split('\n');
        var changesIndex = Array.FindIndex(lines, line =>
            line.Trim().Equals("## Changes", StringComparison.OrdinalIgnoreCase) ||
            line.Trim().Equals("## What's changed", StringComparison.OrdinalIgnoreCase) ||
            line.Trim().Equals("## تغییرات", StringComparison.OrdinalIgnoreCase));

        if (changesIndex < 0)
            return string.Empty;

        var changes = string.Join("\n", lines.Skip(changesIndex + 1)
            .TakeWhile(line => !line.TrimStart().StartsWith("#", StringComparison.Ordinal)))
            .Trim();

        return changes;
    }

    internal static AppUpdate? SelectWindowsUpdate(
        JsonElement root,
        string currentVersion,
        bool isInstalled)
    {
        var version = root.GetProperty("version").GetString() ?? string.Empty;
        var isNewer = IsNewerVersion(version, currentVersion);
        var isMigration = !isInstalled &&
            string.Equals(version, currentVersion, StringComparison.OrdinalIgnoreCase);
        var hasInstaller = root.TryGetProperty("windowsInstaller", out var installer) &&
            installer.ValueKind == JsonValueKind.Object;

        // Starting with v0.3.4, every new Windows release must ship Setup.
        // Never feed the legacy Portable EXE to an installed-edition updater.
        if (isNewer && !hasInstaller)
            throw new InvalidDataException(
                "The new Windows release is missing its required Setup installer. The update was blocked to protect the installed application.");

        if (!isNewer && !(isMigration && hasInstaller))
            return null;

        var package = root.GetProperty("windowsInstaller");
        var url = package.GetProperty("url").GetString() ?? string.Empty;
        var hash = package.GetProperty("sha256").GetString()?.ToLowerInvariant() ?? string.Empty;
        if (!url.StartsWith(
                "https://github.com/Mobinshr/Swift-Share/releases/download/",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The update download URL is not trusted.");
        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
            throw new InvalidDataException("The update SHA-256 value is invalid.");

        return new AppUpdate(
            version,
            root.TryGetProperty("notes", out var notes) ? notes.GetString() ?? string.Empty : string.Empty,
            url,
            hash,
            IsInstaller: true,
            IsMigration: isMigration);
    }

    internal static async Task<string> DownloadVerifiedAsync(
        AppUpdate update,
        string destinationPath,
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var partialPath = destinationPath + ".partial";
        if (File.Exists(partialPath)) File.Delete(partialPath);

        using var totalTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        totalTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadTotalTimeoutMinutes));

        try
        {
            byte[]? actualHash = null;
            long? totalLength = null;

            // Probe byte-range support first. If the CDN ignores Range and returns
            // a normal 200 response, reuse that response instead of downloading twice.
            using (var probe = await SendDownloadRequestAsync(
                Http, update.DownloadUrl, rangeStart: 0, rangeEnd: 0, totalTimeout.Token))
            {
                if (probe.StatusCode == HttpStatusCode.OK)
                {
                    actualHash = await DownloadSequentialResponseAsync(
                        probe, partialPath, progress, totalTimeout.Token);
                }
                else
                {
                    totalLength = ValidateRangeResponse(
                        probe, start: 0, end: 0, expectedTotalLength: null);
                }
            }

            if (totalLength is long length)
            {
                if (length > MaximumInstallerBytes)
                    throw new InvalidDataException("The update installer is unexpectedly large.");

                if (length <= ParallelDownloadMinimumBytes)
                {
                    // Parallel connections are not worthwhile for small installers.
                    using var response = await SendDownloadRequestAsync(
                        Http, update.DownloadUrl, rangeStart: null, rangeEnd: null, totalTimeout.Token);
                    actualHash = await DownloadSequentialResponseAsync(
                        response, partialPath, progress, totalTimeout.Token);
                }
                else
                {
                    try
                    {
                        await DownloadParallelRangesAsync(
                            Http, update.DownloadUrl, partialPath, length, progress, totalTimeout.Token);
                    }
                    catch (ByteRangeNotSupportedException)
                    {
                        // A CDN may behave differently across redirected requests.
                        // The parallel helper removes its partial file before we restart sequentially.
                        using var response = await SendDownloadRequestAsync(
                            Http, update.DownloadUrl, rangeStart: null, rangeEnd: null, totalTimeout.Token);
                        actualHash = await DownloadSequentialResponseAsync(
                            response, partialPath, progress, totalTimeout.Token);
                    }

                    if (actualHash is null)
                    {
                        // Range workers write disjoint file offsets in parallel. Hash the
                        // completed file once, then publish it only after digest verification.
                        await using var verifyStream = new FileStream(
                            partialPath,
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.Read,
                            DownloadBufferSizeBytes,
                            FileOptions.Asynchronous | FileOptions.SequentialScan);
                        actualHash = await SHA256.HashDataAsync(verifyStream, totalTimeout.Token);
                    }
                }
            }

            if (actualHash is null)
                throw new InvalidDataException("The update download did not produce a complete file hash.");

            FinalizeVerifiedDownloadFromHash(
                partialPath, destinationPath, update.Sha256, actualHash);
            progress?.Report(1);
            return destinationPath;
        }
        catch (OperationCanceledException) when (
            !token.IsCancellationRequested && totalTimeout.IsCancellationRequested)
        {
            if (File.Exists(partialPath)) File.Delete(partialPath);
            throw new TimeoutException("دانلود به سقف زمانی ۱۵ دقیقه رسید و متوقف شد؛ برای تلاش دوباره اقدام کنید.");
        }
        catch
        {
            if (File.Exists(partialPath)) File.Delete(partialPath);
            throw;
        }
    }

    private static async Task<HttpResponseMessage> SendDownloadRequestAsync(
        HttpClient client,
        string downloadUrl,
        long? rangeStart,
        long? rangeEnd,
        CancellationToken token)
    {
        using var headersTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        headersTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadIdleTimeoutMinutes));

        using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };
        if (rangeStart.HasValue)
            request.Headers.Range = new RangeHeaderValue(rangeStart.Value, rangeEnd);

        try
        {
            return await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, headersTimeout.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("در مدت ۳ دقیقه پاسخی از سرور دریافت نشد؛ برای تلاش دوباره اقدام کنید.");
        }
    }

    private static long ValidateRangeResponse(
        HttpResponseMessage response,
        long start,
        long end,
        long? expectedTotalLength)
    {
        if (response.StatusCode == HttpStatusCode.OK)
            throw new ByteRangeNotSupportedException();

        if (response.StatusCode != HttpStatusCode.PartialContent)
        {
            response.EnsureSuccessStatusCode();
            throw new InvalidDataException("The download server did not honor the requested byte range.");
        }

        var range = response.Content.Headers.ContentRange;
        var expectedSegmentLength = end - start + 1;
        if (range is null ||
            range.From != start ||
            range.To != end ||
            range.Length is null ||
            (expectedTotalLength.HasValue && range.Length.Value != expectedTotalLength.Value))
            throw new InvalidDataException("The download server returned an inconsistent Content-Range header.");

        if (response.Content.Headers.ContentLength is long contentLength &&
            contentLength != expectedSegmentLength)
            throw new InvalidDataException("The download server returned an unexpected range length.");

        return range.Length.Value;
    }

    internal static async Task DownloadParallelRangesAsync(
        HttpClient client,
        string downloadUrl,
        string partialPath,
        long totalLength,
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (totalLength <= 0 || totalLength > MaximumInstallerBytes)
            throw new InvalidDataException("The update installer size is invalid.");

        Directory.CreateDirectory(Path.GetDirectoryName(partialPath)!);
        if (File.Exists(partialPath)) File.Delete(partialPath);

        try
        {
            using var output = File.OpenHandle(
                partialPath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                FileOptions.Asynchronous | FileOptions.RandomAccess);
            RandomAccess.SetLength(output, totalLength);

            long received = 0;
            var progressGate = new object();
            var throttledProgress = progress is null
                ? null
                : new ProgressUpdateThrottle(
                    progress,
                    TimeSpan.FromMilliseconds(DownloadProgressIntervalMilliseconds));

            var segmentCount = checked((int)(
                (totalLength + ParallelDownloadSegmentBytes - 1) / ParallelDownloadSegmentBytes));

            await Parallel.ForEachAsync(
                Enumerable.Range(0, segmentCount),
                new ParallelOptions
                {
                    CancellationToken = token,
                    MaxDegreeOfParallelism = ParallelDownloadWorkers
                },
                async (segmentIndex, cancellationToken) =>
                {
                    var start = (long)segmentIndex * ParallelDownloadSegmentBytes;
                    var end = Math.Min(
                        start + ParallelDownloadSegmentBytes - 1,
                        totalLength - 1);
                    var expectedBytes = end - start + 1;

                    using var response = await SendDownloadRequestAsync(
                        client, downloadUrl, start, end, cancellationToken);
                    ValidateRangeResponse(response, start, end, totalLength);
                    await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);

                    var buffer = ArrayPool<byte>.Shared.Rent(DownloadBufferSizeBytes);
                    try
                    {
                        using var idleTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        idleTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadIdleTimeoutMinutes));
                        long segmentReceived = 0;

                        while (true)
                        {
                            int count;
                            try
                            {
                                count = await input.ReadAsync(
                                    buffer.AsMemory(0, DownloadBufferSizeBytes),
                                    idleTimeout.Token);
                            }
                            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                            {
                                throw new TimeoutException("به مدت ۳ دقیقه داده‌ای دریافت نشد؛ دانلود متوقف شد.");
                            }

                            if (count == 0) break;
                            idleTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadIdleTimeoutMinutes));

                            if (segmentReceived + count > expectedBytes)
                                throw new InvalidDataException("A download range contained more bytes than requested.");

                            await RandomAccess.WriteAsync(
                                output,
                                buffer.AsMemory(0, count),
                                start + segmentReceived,
                                cancellationToken);
                            segmentReceived += count;

                            var totalReceived = Interlocked.Add(ref received, count);
                            if (totalReceived > totalLength)
                                throw new InvalidDataException("The parallel download exceeded the expected file size.");

                            if (throttledProgress is not null)
                            {
                                // Several range workers report concurrently. Read the
                                // latest aggregate under one gate so progress never moves backwards.
                                lock (progressGate)
                                {
                                    var latestReceived = Interlocked.Read(ref received);
                                    throttledProgress.Report(
                                        GetDownloadProgress(latestReceived, totalLength));
                                }
                            }
                        }

                        if (segmentReceived != expectedBytes)
                            throw new EndOfStreamException("A download range ended before all requested bytes arrived.");
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                });
        }
        catch
        {
            if (File.Exists(partialPath)) File.Delete(partialPath);
            throw;
        }
    }

    private static async Task<byte[]> DownloadSequentialResponseAsync(
        HttpResponseMessage response,
        string partialPath,
        IProgress<double>? progress,
        CancellationToken token)
    {
        response.EnsureSuccessStatusCode();
        var contentLength = response.Content.Headers.ContentLength;
        if (contentLength is > MaximumInstallerBytes)
            throw new InvalidDataException("The update installer is unexpectedly large.");

        await using var input = await response.Content.ReadAsStreamAsync(token);
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var throttledProgress = progress is null
            ? null
            : new ProgressUpdateThrottle(
                progress,
                TimeSpan.FromMilliseconds(DownloadProgressIntervalMilliseconds));

        await using (var output = new FileStream(
            partialPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            DownloadBufferSizeBytes,
            FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            var buffer = ArrayPool<byte>.Shared.Rent(DownloadBufferSizeBytes);
            try
            {
                long received = 0;
                using var idleTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                idleTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadIdleTimeoutMinutes));

                while (true)
                {
                    int count;
                    try
                    {
                        count = await input.ReadAsync(
                            buffer.AsMemory(0, DownloadBufferSizeBytes),
                            idleTimeout.Token);
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        throw new TimeoutException("به مدت ۳ دقیقه داده‌ای دریافت نشد؛ دانلود متوقف شد. برای تلاش دوباره اقدام کنید.");
                    }

                    if (count == 0) break;
                    idleTimeout.CancelAfter(TimeSpan.FromMinutes(DownloadIdleTimeoutMinutes));
                    received += count;
                    if (received > MaximumInstallerBytes)
                        throw new InvalidDataException("The update installer exceeded the size limit.");

                    hasher.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    if (contentLength is > 0)
                        throttledProgress?.Report(GetDownloadProgress(received, contentLength.Value));
                }

                if (contentLength is > 0 && received != contentLength.Value)
                    throw new EndOfStreamException("The update download ended before all bytes arrived.");

                await output.FlushAsync(token);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        return hasher.GetHashAndReset();
    }

    internal static double GetDownloadProgress(long received, long total) =>
        total <= 0 ? 0 : Math.Clamp((double)received / total, 0, 0.99);

    internal static async Task FinalizeVerifiedDownloadAsync(
        string partialPath,
        string destinationPath,
        string expectedSha256,
        CancellationToken token = default)
    {
        byte[] actualHash;

        // On Windows, a file cannot be renamed while its hash stream is still open.
        // Dispose the handle before deleting/replacing the previous destination and moving the verified file.
        await using (var verifyStream = new FileStream(
            partialPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            actualHash = await SHA256.HashDataAsync(verifyStream, token);
        }

        FinalizeVerifiedDownloadFromHash(
            partialPath, destinationPath, expectedSha256, actualHash);
    }

    internal static void FinalizeVerifiedDownloadFromHash(
        string partialPath,
        string destinationPath,
        string expectedSha256,
        byte[] actualHash)
    {
        ArgumentNullException.ThrowIfNull(actualHash);
        if (actualHash.Length != 32)
            throw new InvalidDataException("The calculated SHA-256 value is invalid.");

        byte[] expectedHash;
        try
        {
            expectedHash = Convert.FromHexString(expectedSha256);
        }
        catch (FormatException error)
        {
            throw new InvalidDataException("The expected SHA-256 value is invalid.", error);
        }

        if (expectedHash.Length != 32 ||
            !CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
            throw new InvalidDataException("SHA-256 verification failed. The update will not be installed.");

        if (File.Exists(destinationPath))
            File.Delete(destinationPath);

        File.Move(partialPath, destinationPath);
    }

    internal static string BuildWindowsUpdaterScript(
        int processId,
        string downloadedExecutable,
        string targetExecutable,
        string stagedExecutable,
        string backupExecutable,
        string logPath)
    {
        return $$"""
            $ErrorActionPreference = 'Stop'
            $processId = {{processId}}
            $source = '{{EscapePowerShell(downloadedExecutable)}}'
            $target = '{{EscapePowerShell(targetExecutable)}}'
            $staged = '{{EscapePowerShell(stagedExecutable)}}'
            $backup = '{{EscapePowerShell(backupExecutable)}}'
            $log = '{{EscapePowerShell(logPath)}}'
            $hadPreviousInstall = $false

            function Write-UpdateLog([string]$message) {
                try {
                    Add-Content -LiteralPath $log -Value ("{0:u} {1}" -f (Get-Date), $message) -Encoding UTF8
                } catch {}
            }

            function Show-UpdateError([string]$message) {
                try {
                    $nativeMessageBoxSource = 'using System; using System.Runtime.InteropServices; public static class SwiftShareNativeMessageBox { [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type); }'
                    Add-Type -TypeDefinition $nativeMessageBoxSource -ErrorAction Stop
                    [SwiftShareNativeMessageBox]::MessageBox(
                        [IntPtr]::Zero,
                        $message + [Environment]::NewLine + [Environment]::NewLine + "گزارش خطا: $log",
                        'Swift Share - Update',
                        0x10
                    ) | Out-Null
                } catch {}
            }

            try {
                Write-UpdateLog 'Updater started; waiting for the application to close.'
                $deadline = (Get-Date).AddSeconds(120)
                while ((Get-Process -Id $processId -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
                    Start-Sleep -Milliseconds 300
                }
                if (Get-Process -Id $processId -ErrorAction SilentlyContinue) {
                    throw 'Swift Share did not close within 120 seconds.'
                }

                if (!(Test-Path -LiteralPath $source -PathType Leaf)) {
                    throw 'The downloaded update file is missing.'
                }
                if (!(Test-Path -LiteralPath $target -PathType Leaf)) {
                    throw 'The current application executable is missing.'
                }

                $sourceLength = (Get-Item -LiteralPath $source).Length
                if ($sourceLength -lt 1048576) {
                    throw 'The downloaded application file is unexpectedly small.'
                }

                # Stage on the same volume as the target so the final rename is atomic.
                Copy-Item -LiteralPath $source -Destination $staged -Force
                if ((Get-Item -LiteralPath $staged).Length -ne $sourceLength) {
                    throw 'The staged update file size does not match the downloaded file.'
                }

                [System.IO.File]::Move($target, $backup)
                try {
                    [System.IO.File]::Move($staged, $target)
                }
                catch {
                    if (Test-Path -LiteralPath $backup) {
                        [System.IO.File]::Move($backup, $target)
                    }
                    throw
                }

                Write-UpdateLog 'New executable installed; checking startup.'
                $newProcess = Start-Process -FilePath $target -PassThru
                Start-Sleep -Seconds 5
                if ($newProcess.HasExited) {
                    throw "The updated application exited during startup (exit code $($newProcess.ExitCode))."
                }

                if (Test-Path -LiteralPath $backup) {
                    Remove-Item -LiteralPath $backup -Force
                }
                if (Test-Path -LiteralPath $source) {
                    Remove-Item -LiteralPath $source -Force
                }
                Write-UpdateLog 'Update completed successfully.'
            }
            catch {
                $failure = $_.Exception.Message
                Write-UpdateLog "Update failed: $failure"
                try {
                    if (Test-Path -LiteralPath $backup) {
                        if (Test-Path -LiteralPath $target) {
                            Remove-Item -LiteralPath $target -Force
                        }
                        [System.IO.File]::Move($backup, $target)
                        Start-Process -FilePath $target | Out-Null
                        Write-UpdateLog 'Previous executable restored and restarted.'
                    }
                }
                catch {
                    Write-UpdateLog "Rollback failed: $($_.Exception.Message)"
                }
                Show-UpdateError $failure
            }
            finally {
                if (Test-Path -LiteralPath $staged) {
                    Remove-Item -LiteralPath $staged -Force -ErrorAction SilentlyContinue
                }
                if (Test-Path -LiteralPath $PSCommandPath) {
                    Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
                }
            }
            """;
    }

    internal static bool IsInstalled =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, ".swiftshare-installed"));

    internal static string BuildWindowsInstallerUpdaterScript(
        int processId,
        string downloadedInstaller,
        string targetExecutable,
        string fallbackExecutable,
        string logPath)
    {
        return $$"""
            $ErrorActionPreference = 'Stop'
            $processId = {{processId}}
            $installer = '{{EscapePowerShell(downloadedInstaller)}}'
            $target = '{{EscapePowerShell(targetExecutable)}}'
            $fallback = '{{EscapePowerShell(fallbackExecutable)}}'
            $targetDirectory = Split-Path -Parent $target
            $backupDirectory = $targetDirectory + '.previous-update'
            $backupStagingDirectory = $backupDirectory + '.staging'
            $hadPreviousInstall = $false
            $log = '{{EscapePowerShell(logPath)}}'

            function Write-UpdateLog([string]$message) {
                try {
                    Add-Content -LiteralPath $log -Value ("{0:u} {1}" -f (Get-Date), $message) -Encoding UTF8
                } catch {}
            }

            function Show-UpdateError([string]$message) {
                try {
                    $nativeMessageBoxSource = 'using System; using System.Runtime.InteropServices; public static class SwiftShareNativeMessageBox { [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type); }'
                    Add-Type -TypeDefinition $nativeMessageBoxSource -ErrorAction Stop
                    [SwiftShareNativeMessageBox]::MessageBox(
                        [IntPtr]::Zero,
                        $message + [Environment]::NewLine + [Environment]::NewLine + "گزارش خطا: $log",
                        'Swift Share - Update',
                        0x10
                    ) | Out-Null
                } catch {}
            }

            try {
                Write-UpdateLog 'Installer updater started; waiting for Swift Share to close.'
                $deadline = (Get-Date).AddSeconds(120)
                while ((Get-Process -Id $processId -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
                    Start-Sleep -Milliseconds 300
                }
                if (Get-Process -Id $processId -ErrorAction SilentlyContinue) {
                    throw 'Swift Share did not close within 120 seconds.'
                }

                if (!(Test-Path -LiteralPath $installer -PathType Leaf)) {
                    throw 'The verified setup installer is missing.'
                }
                if ((Get-Item -LiteralPath $installer).Length -lt 1048576) {
                    throw 'The setup installer is unexpectedly small.'
                }

                New-Item -ItemType Directory -Path (Split-Path -Parent $targetDirectory) -Force | Out-Null
                if (Test-Path -LiteralPath $backupDirectory) {
                    Remove-Item -LiteralPath $backupDirectory -Recurse -Force
                }
                if (Test-Path -LiteralPath $backupStagingDirectory) {
                    Remove-Item -LiteralPath $backupStagingDirectory -Recurse -Force
                }
                $hadPreviousInstall = Test-Path -LiteralPath $targetDirectory -PathType Container
                if ($hadPreviousInstall) {
                    New-Item -ItemType Directory -Path $backupStagingDirectory -Force | Out-Null
                    Get-ChildItem -LiteralPath $targetDirectory -Force | ForEach-Object {
                        Copy-Item -LiteralPath $_.FullName -Destination $backupStagingDirectory -Recurse -Force
                    }
                    $stagedExecutable = Join-Path $backupStagingDirectory 'SwiftShare.exe'
                    if (!(Test-Path -LiteralPath $stagedExecutable -PathType Leaf)) {
                        throw 'The full installation backup does not contain SwiftShare.exe.'
                    }
                    Move-Item -LiteralPath $backupStagingDirectory -Destination $backupDirectory
                    Write-UpdateLog 'A verified full installation-directory backup was created.'
                }

                Write-UpdateLog 'Launching the per-user setup installer.'
                $setup = Start-Process -FilePath $installer -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' -Wait -PassThru
                if ($setup.ExitCode -ne 0) {
                    throw "Setup installer failed with exit code $($setup.ExitCode)."
                }
                if (!(Test-Path -LiteralPath $target -PathType Leaf)) {
                    throw 'Setup completed but SwiftShare.exe was not found in the installation folder.'
                }
                $marker = Join-Path $targetDirectory '.swiftshare-installed'
                if (!(Test-Path -LiteralPath $marker -PathType Leaf)) {
                    throw 'Setup completed without writing the installation marker.'
                }

                $newProcess = Start-Process -FilePath $target -PassThru
                Start-Sleep -Seconds 5
                if ($newProcess.HasExited) {
                    throw "The installed application exited during startup (exit code $($newProcess.ExitCode))."
                }
                if (Test-Path -LiteralPath $backupDirectory) {
                    Remove-Item -LiteralPath $backupDirectory -Recurse -Force
                }
                if (Test-Path -LiteralPath $installer) {
                    Remove-Item -LiteralPath $installer -Force
                }
                Write-UpdateLog 'Installer update completed successfully.'
            }
            catch {
                $failure = $_.Exception.Message
                Write-UpdateLog "Installer update failed: $failure"
                try {
                    if ($hadPreviousInstall -and (Test-Path -LiteralPath $backupDirectory -PathType Container)) {
                        if (Test-Path -LiteralPath $targetDirectory) {
                            Remove-Item -LiteralPath $targetDirectory -Recurse -Force
                        }
                        New-Item -ItemType Directory -Path $targetDirectory -Force | Out-Null
                        Get-ChildItem -LiteralPath $backupDirectory -Force | ForEach-Object {
                            Copy-Item -LiteralPath $_.FullName -Destination $targetDirectory -Recurse -Force
                        }
                        Remove-Item -LiteralPath $backupDirectory -Recurse -Force
                        Write-UpdateLog 'Previous complete installation directory restored.'
                    }
                    if (Test-Path -LiteralPath $fallback -PathType Leaf) {
                        Start-Process -FilePath $fallback | Out-Null
                        Write-UpdateLog 'Previous Swift Share executable restarted.'
                    }
                }
                catch {
                    Write-UpdateLog "Rollback or restart failed: $($_.Exception.Message)"
                }
                Show-UpdateError $failure
            }
            finally {
                if (Test-Path -LiteralPath $backupStagingDirectory) {
                    Remove-Item -LiteralPath $backupStagingDirectory -Recurse -Force -ErrorAction SilentlyContinue
                }
                if (Test-Path -LiteralPath $PSCommandPath) {
                    Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
                }
            }
            """;
    }

    internal static void LaunchWindowsInstallerUpdater(string downloadedInstaller)
    {
        if (!File.Exists(downloadedInstaller))
            throw new FileNotFoundException("The verified setup installer was not found.", downloadedInstaller);

        var currentExecutable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExecutable) || !File.Exists(currentExecutable))
            throw new InvalidOperationException("Could not identify the running Swift Share executable.");

        var installDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Swift Share");
        var targetExecutable = Path.Combine(installDirectory, "SwiftShare.exe");
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Swift Share", "update.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

        var systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var powershellPath = Path.Combine(
            systemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershellPath))
            throw new InvalidOperationException("Windows PowerShell could not be found; the setup installer was downloaded but not installed.");

        var updaterPath = Path.Combine(
            Path.GetTempPath(), "SwiftShare-Installer-Updater-" + Guid.NewGuid().ToString("N") + ".ps1");
        var script = BuildWindowsInstallerUpdaterScript(
            Environment.ProcessId,
            downloadedInstaller,
            targetExecutable,
            currentExecutable,
            logPath);
        File.WriteAllText(updaterPath, script, new UTF8Encoding(false));

        var startInfo = new ProcessStartInfo(powershellPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(currentExecutable)!
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(updaterPath);

        var updaterProcess = Process.Start(startInfo);
        if (updaterProcess is null)
            throw new InvalidOperationException("Could not start the Windows installer updater.");
        updaterProcess.Dispose();
    }

    internal static void LaunchWindowsUpdater(string downloadedExecutable)
    {
        var currentExecutable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExecutable) ||
            !File.Exists(currentExecutable) ||
            !string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, "SwiftShare", StringComparison.Ordinal) ||
            string.Equals(Path.GetFileNameWithoutExtension(currentExecutable), "dotnet", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Could not verify the running Swift Share executable.");

        var targetDirectory = Path.GetDirectoryName(currentExecutable)
            ?? throw new InvalidOperationException("Could not determine the app folder.");
        var writeProbe = Path.Combine(targetDirectory, ".swift-share-update-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (File.Create(writeProbe)) { }
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException)
        {
            throw new InvalidOperationException(
                "The Swift Share folder cannot be modified. Move SwiftShare.exe to a folder you can write to, such as Downloads or Local App Data, then retry.",
                error);
        }
        finally
        {
            try
            {
                if (File.Exists(writeProbe)) File.Delete(writeProbe);
            }
            catch { }
        }

        var stagedPath = Path.Combine(
            targetDirectory, ".SwiftShare-update-" + Guid.NewGuid().ToString("N") + ".exe");
        var backupPath = currentExecutable + ".previous-" + Guid.NewGuid().ToString("N");
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Swift Share", "update.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

        var systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var powershellPath = Path.Combine(
            systemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershellPath))
            throw new InvalidOperationException("Windows PowerShell could not be found; the update was downloaded but not installed.");

        var updaterPath = Path.Combine(
            Path.GetTempPath(), "SwiftShare-Updater-" + Guid.NewGuid().ToString("N") + ".ps1");
        var script = BuildWindowsUpdaterScript(
            Environment.ProcessId,
            downloadedExecutable,
            currentExecutable!,
            stagedPath,
            backupPath,
            logPath);
        File.WriteAllText(updaterPath, script, new UTF8Encoding(false));

        var startInfo = new ProcessStartInfo(powershellPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = targetDirectory
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(updaterPath);

        var updaterProcess = Process.Start(startInfo);
        if (updaterProcess is null)
            throw new InvalidOperationException("Could not start the Windows update helper.");
        updaterProcess.Dispose();
    }

    internal static string CurrentVersion =>
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.2.0";

    private static string EscapePowerShell(string value) => value.Replace("'", "''");

    private static bool IsNewerVersion(string remote, string local)
    {
        if (!Version.TryParse(remote, out var remoteVersion) ||
            !Version.TryParse(local, out var localVersion))
            return false;
        return remoteVersion > localVersion;
    }
}
