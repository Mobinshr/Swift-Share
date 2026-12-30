using System.IO;
using System.Text.Json;

namespace SwiftShare;

internal sealed class AppPreferences
{
    public AppPreferences() { }

    public string PreferredTransport { get; set; } = "wifi";
    public string Language { get; set; } = "fa";
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoDiscoverDevices { get; set; } = true;
    public bool ShowTransferDetails { get; set; } = true;
    public bool AutoOpenReceivedFiles { get; set; } = false;
    public bool UiAnimationsEnabled { get; set; } = true;
    public bool KeepDisplayAwakeDuringTransfer { get; set; } = false;
    public bool SnowEffectEnabled { get; set; } = false;
    public string SnowfallIntensity { get; set; } = "normal";
    public bool DiagnosticsEnabled { get; set; } = true;
    public string DiagnosticsLevel { get; set; } = "INFO";
    public DateTime LastUpdateCheckUtc { get; set; } = DateTime.MinValue;
    public bool UpdateAvailable { get; set; }
    public string SaveFolder { get; set; } = DefaultSaveFolder;
    public string WifiDeviceId { get; set; } = Guid.NewGuid().ToString("N");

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
            // Normalize saved preferences to the only supported transport.
            value.PreferredTransport = "wifi";
            value.Language = value.Language == "en" ? "en" : "fa";
            value.SnowfallIntensity = value.SnowfallIntensity?.Trim().ToLowerInvariant() switch
            {
                "low" => "low",
                "high" => "high",
                _ => "normal"
            };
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