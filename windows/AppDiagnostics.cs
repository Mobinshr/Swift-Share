using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SwiftShare;

internal static class AppDiagnostics
{
    private static readonly object Gate = new();
    private const long MaximumLogBytes = 2 * 1024 * 1024;
    private const int MaximumBackups = 3;
    private static volatile bool _enabled = true;
    private static volatile string _minimumLevel = "INFO";

    // Keep this path stable for installer smoke tests and existing support workflows.
    internal static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Swift Share",
        "startup.log");

    internal static void Configure(bool enabled, string minimumLevel)
    {
        _enabled = enabled;
        _minimumLevel = NormalizeLevel(minimumLevel);
    }

    internal static void Write(string message) => Info("App", message);
    internal static void Verbose(string category, string message) => WriteCore("VERBOSE", 0, category, message, null);
    internal static void Info(string category, string message) => WriteCore("INFO", 1, category, message, null);
    internal static void Warning(string category, string message) => WriteCore("WARNING", 2, category, message, null);
    internal static void Error(string category, string message, Exception? exception = null) =>
        WriteCore("ERROR", 3, category, message, exception);
    internal static void WriteException(string context, Exception exception) => Error("Exception", context, exception);

    private static void WriteCore(string level, int priority, string category, string message, Exception? exception)
    {
        if (!_enabled || priority < LevelPriority(_minimumLevel)) return;
        try
        {
            var directory = Path.GetDirectoryName(LogFilePath);
            if (string.IsNullOrWhiteSpace(directory)) return;
            Directory.CreateDirectory(directory);

            var builder = new StringBuilder()
                .Append(DateTimeOffset.UtcNow.ToString("O"))
                .Append(" [").Append(level).Append("] [")
                .Append(Sanitize(category, 48)).Append("] ")
                .Append(Sanitize(message, 900));

            if (exception is not null)
            {
                builder.Append(" | Exception=").Append(exception.GetType().FullName)
                    .Append(": ").Append(Sanitize(exception.Message, 700));
                if (!string.IsNullOrWhiteSpace(exception.StackTrace))
                    builder.Append(" | Stack=").Append(Sanitize(exception.StackTrace, 1800));
            }

            lock (Gate)
            {
                RotateIfNeeded();
                File.AppendAllText(LogFilePath, builder.AppendLine().ToString(), new UTF8Encoding(false));
            }
        }
        catch
        {
            // Diagnostics must never prevent the app from starting, transferring or closing.
        }
    }

    internal static string ReadRecent(int maxLines = 160)
    {
        try
        {
            lock (Gate)
            {
                var lines = new List<string>();
                foreach (var path in GetLogFiles().Where(File.Exists))
                    lines.AddRange(File.ReadLines(path));
                return string.Join(Environment.NewLine, lines.TakeLast(Math.Clamp(maxLines, 1, 2000)));
            }
        }
        catch (Exception error)
        {
            return "Could not read diagnostic logs: " + error.Message;
        }
    }

    internal static string GetSummary()
    {
        try
        {
            lock (Gate)
            {
                var files = GetLogFiles().Where(File.Exists).ToArray();
                var bytes = files.Sum(path => new FileInfo(path).Length);
                var latest = files.Select(path => new FileInfo(path).LastWriteTimeUtc)
                    .DefaultIfEmpty(DateTime.MinValue).Max();
                return $"{files.Length} log file(s) · {bytes / 1024d:0.0} KB · " +
                    (latest == DateTime.MinValue ? "No entries yet" : $"Updated {latest.ToString("u")}");
            }
        }
        catch
        {
            return "Diagnostic summary is unavailable.";
        }
    }

    internal static void Clear()
    {
        try
        {
            lock (Gate)
                foreach (var path in GetLogFiles())
                    if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // A log cleanup failure must not affect application behavior.
        }
    }

    internal static void Export(string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("A destination path is required.", nameof(destinationPath));

        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        lock (Gate)
        {
            using var writer = new StreamWriter(fullPath, false, new UTF8Encoding(false));
            writer.WriteLine("Swift Share diagnostic report");
            writer.WriteLine($"Application: Swift Share {UpdateManager.CurrentVersion}");
            writer.WriteLine($"Created UTC: {DateTimeOffset.UtcNow:O}");
            writer.WriteLine($"OS: {Environment.OSVersion}");
            writer.WriteLine($"Architecture: {(Environment.Is64BitProcess ? "x64" : "x86")}");
            writer.WriteLine("Privacy: transfer contents, filenames, pairing secrets and Wi-Fi passwords are not included.");
            writer.WriteLine();
            writer.WriteLine("===== LOG ENTRIES =====");
            foreach (var path in GetLogFiles().Where(File.Exists))
            {
                writer.WriteLine();
                writer.WriteLine($"----- {Path.GetFileName(path)} -----");
                foreach (var line in File.ReadLines(path))
                    writer.WriteLine(line);
            }
        }
    }

    private static IEnumerable<string> GetLogFiles()
    {
        for (var index = MaximumBackups; index >= 1; index--)
            yield return LogFilePath + "." + index;
        yield return LogFilePath;
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(LogFilePath) || new FileInfo(LogFilePath).Length < MaximumLogBytes) return;
        var oldest = LogFilePath + "." + MaximumBackups;
        if (File.Exists(oldest)) File.Delete(oldest);
        for (var index = MaximumBackups - 1; index >= 1; index--)
        {
            var source = LogFilePath + "." + index;
            if (File.Exists(source)) File.Move(source, LogFilePath + "." + (index + 1));
        }
        File.Move(LogFilePath, LogFilePath + ".1");
    }

    private static string NormalizeLevel(string? level) =>
        level?.Trim().ToUpperInvariant() is "VERBOSE" or "INFO" or "WARNING" or "ERROR"
            ? level.Trim().ToUpperInvariant()
            : "INFO";

    private static int LevelPriority(string level) => level switch
    {
        "VERBOSE" => 0,
        "WARNING" => 2,
        "ERROR" => 3,
        _ => 1
    };

    private static string Sanitize(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Replace('\0', ' ').Replace('\r', ' ').Replace('\n', ' ');
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(profile))
            text = text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        text = Regex.Replace(text, @"(?i)\b(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b", "<device-address>");
        text = Regex.Replace(text, @"\b(?:\d{1,3}\.){3}\d{1,3}\b", "<ip-address>");
        return text.Length <= maximumLength ? text : text[..maximumLength] + "…";
    }
}
