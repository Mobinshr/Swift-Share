using System.IO;
using System.Text;

namespace SwiftShare;

internal static class AppDiagnostics
{
    private static readonly object Gate = new();

    internal static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Swift Share",
        "startup.log");

    internal static void Write(string message)
    {
        try
        {
            var directory = Path.GetDirectoryName(LogFilePath);
            if (string.IsNullOrWhiteSpace(directory)) return;
            Directory.CreateDirectory(directory);
            lock (Gate)
            {
                File.AppendAllText(
                    LogFilePath,
                    $"[{DateTimeOffset.UtcNow:O}] {message}{Environment.NewLine}",
                    new UTF8Encoding(false));
            }
        }
        catch
        {
            // Diagnostics must never prevent the app from starting or closing.
        }
    }

    internal static void WriteException(string context, Exception exception) =>
        Write(context + Environment.NewLine + exception);
}
