using System.IO;
using System.Text.Json;

namespace SwiftShare;

internal sealed class AppPreferences
{
    internal string PreferredTransport { get; set; } = "wifi";
    internal string Language { get; set; } = "fa";
    internal bool AutoCheckUpdates { get; set; } = true;
    internal DateTime LastUpdateCheckUtc { get; set; } = DateTime.MinValue;
    internal bool UpdateAvailable { get; set; }
    internal string SaveFolder { get; set; } = DefaultSaveFolder;
    internal string WifiDeviceId { get; set; } = Guid.NewGuid().ToString("D");
    internal Dictionary<string, string> TrustedWifiPeers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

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
            if (value.PreferredTransport is not ("wifi" or "bluetooth"))
                value.PreferredTransport = "wifi";
            value.Language = value.Language == "en" ? "en" : "fa";
            if (string.IsNullOrWhiteSpace(value.SaveFolder))
                value.SaveFolder = DefaultSaveFolder;
            if (!Guid.TryParse(value.WifiDeviceId, out var wifiDeviceId))
                value.WifiDeviceId = Guid.NewGuid().ToString("D");
            else
                value.WifiDeviceId = wifiDeviceId.ToString("D");
            value.TrustedWifiPeers ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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