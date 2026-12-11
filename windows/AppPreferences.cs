using System.IO;
using System.Text.Json;

namespace SwiftShare;

internal sealed class AppPreferences
{
    internal string PreferredTransport { get; set; } = "wifi";

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Swift Share", "settings.json");

    internal static AppPreferences Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppPreferences();
            var value = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(FilePath));
            if (value is null) return new AppPreferences();
            if (value.PreferredTransport is not ("wifi" or "bluetooth"))
                value.PreferredTransport = "wifi";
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
