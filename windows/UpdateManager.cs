using System.Net.Http;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwiftShare;

internal sealed record AppUpdate(string Version, string Notes, string DownloadUrl, string Sha256);

internal static class UpdateManager
{
    private const string ReleasesApi =
        "https://api.github.com/repos/Mobinshr/Swift-Share/releases?per_page=20";
    private const long MaximumInstallerBytes = 400L * 1024L * 1024L;
    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Swift-Share-Updater", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    internal static async Task<AppUpdate?> CheckForUpdateAsync(
        string currentVersion,
        CancellationToken token = default)
    {
        using var releasesResponse = await Http.GetAsync(ReleasesApi, token);
        releasesResponse.EnsureSuccessStatusCode();
        await using var releasesStream = await releasesResponse.Content.ReadAsStreamAsync(token);
        using var releases = await JsonDocument.ParseAsync(releasesStream, cancellationToken: token);

        foreach (var release in releases.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean())
                continue;
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                continue;

            string? manifestUrl = null;
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out var name) &&
                    name.GetString() == "swift-share-update.json")
                {
                    manifestUrl = asset.GetProperty("browser_download_url").GetString();
                    break;
                }
            }
            if (string.IsNullOrWhiteSpace(manifestUrl)) continue;

            var manifestJson = await Http.GetStringAsync(manifestUrl, token);
            using var manifest = JsonDocument.Parse(manifestJson);
            var root = manifest.RootElement;
            var version = root.GetProperty("version").GetString() ?? string.Empty;
            if (!IsNewerVersion(version, currentVersion))
                return null;

            var windows = root.GetProperty("windows");
            var url = windows.GetProperty("url").GetString() ?? string.Empty;
            var hash = windows.GetProperty("sha256").GetString()?.ToLowerInvariant() ?? string.Empty;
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
                hash);
        }
        return null;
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

        try
        {
            using var response = await Http.GetAsync(
                update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength is > MaximumInstallerBytes)
                throw new InvalidDataException("The update installer is unexpectedly large.");

            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using (var output = new FileStream(
                partialPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                var buffer = new byte[64 * 1024];
                long received = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, token)) > 0)
                {
                    received += count;
                    if (received > MaximumInstallerBytes)
                        throw new InvalidDataException("The update installer exceeded the size limit.");
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    if (contentLength is > 0)
                        progress?.Report(Math.Clamp((double)received / contentLength.Value, 0, 1));
                }
                await output.FlushAsync(token);
            }

            await using var verifyStream = File.OpenRead(partialPath);
            var actualHash = await SHA256.HashDataAsync(verifyStream, token);
            var expectedHash = Convert.FromHexString(update.Sha256);
            if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
                throw new InvalidDataException("SHA-256 verification failed. The update will not be installed.");

            if (File.Exists(destinationPath)) File.Delete(destinationPath);
            File.Move(partialPath, destinationPath);
            progress?.Report(1);
            return destinationPath;
        }
        catch
        {
            if (File.Exists(partialPath)) File.Delete(partialPath);
            throw;
        }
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
        catch (UnauthorizedAccessException error)
        {
            throw new InvalidOperationException(
                "Swift Share is in a protected folder. Move it to a folder you can write to, such as Downloads or Local App Data, then retry.",
                error);
        }
        finally
        {
            if (File.Exists(writeProbe)) File.Delete(writeProbe);
        }

        var updaterPath = Path.Combine(
            Path.GetTempPath(), "SwiftShare-Updater-" + Guid.NewGuid().ToString("N") + ".ps1");
        var processId = Environment.ProcessId;
        var script = $$"""
            $ErrorActionPreference = 'Stop'
            $processId = {{processId}}
            $source = '{{EscapePowerShell(downloadedExecutable)}}'
            $target = '{{EscapePowerShell(currentExecutable!)}}'
            $backup = $target + '.previous'

            $deadline = (Get-Date).AddSeconds(120)
            while ((Get-Process -Id $processId -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
                Start-Sleep -Milliseconds 300
            }
            if (Get-Process -Id $processId -ErrorAction SilentlyContinue) {
                if (Test-Path -LiteralPath $source) {
                    Remove-Item -LiteralPath $source -Force -ErrorAction SilentlyContinue
                }
                Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
                exit 2
            }

            try {
                if (Test-Path -LiteralPath $target) {
                    Copy-Item -LiteralPath $target -Destination $backup -Force
                }
                Move-Item -LiteralPath $source -Destination $target -Force
                $newProcess = Start-Process -FilePath $target -PassThru
                Start-Sleep -Seconds 5
                if ($newProcess.HasExited -and $newProcess.ExitCode -ne 0) {
                    throw 'The updated application failed to start.'
                }
                if (Test-Path -LiteralPath $backup) {
                    Remove-Item -LiteralPath $backup -Force
                }
            }
            catch {
                if (Test-Path -LiteralPath $backup) {
                    Copy-Item -LiteralPath $backup -Destination $target -Force
                    Start-Process -FilePath $target
                    Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue
                }
                if (Test-Path -LiteralPath $source) {
                    Remove-Item -LiteralPath $source -Force -ErrorAction SilentlyContinue
                }
                exit 3
            }
            finally {
                Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
            }
            """;
        File.WriteAllText(updaterPath, script, new UTF8Encoding(false));

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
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
