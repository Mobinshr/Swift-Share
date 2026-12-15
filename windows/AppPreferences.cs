using System.IO;
using System.Text.Json;

namespace SwiftShare;

internal sealed class AppPreferences
{
    internal string PreferredTransport { get; set; } = "wifi";
    internal string Language { get; set; } = "fa";
    internal bool AutoCheckUpdates { get; set; } = true;
    internal bool DiagnosticsEnabled { get; set; } = true;
    internal string DiagnosticsLevel { get; set; } = "INFO";
    internal DateTime LastUpdateCheckUtc { get; set; } = DateTime.MinValue;
    internal bool UpdateAvailable { get; set; }
    internal string SaveFolder { get; set; } = DefaultSaveFolder;
    internal string WifiDeviceId { get; set; } = Guid.NewGuid().ToString("N");

    internal static string DefaultSaveFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads", "Swift Share");

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Swift Share", "settings.json");

    internal static AppPreferences Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppPreferences();
            var value = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(FilePath))
                        ?? new AppPreferences();
            // Bluetooth transport was removed; migrate all prior settings to Wi-Fi.
            value.PreferredTransport = "wifi";
            value.Language = value.Language == "en" ? "en" : "fa";
            value.DiagnosticsLevel = value.DiagnosticsLevel?.Trim().ToUpperInvariant() is "VERBOSE" or "INFO" or "WARNING" or "ERROR"
                ? value.DiagnosticsLevel.Trim().ToUpperInvariant()
                : "INFO";
            if (string.IsNullOrWhiteSpace(value.SaveFolder))
                value.SaveFolder = DefaultSaveFolder;
            return value;
        }
        catch
        {
            return new AppPreferences();
        }
    }

    internal void Save()
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
        File.Move(temporary, FilePath, overwrite: true);
    }
}