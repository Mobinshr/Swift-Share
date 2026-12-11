using System.Text.Json;
using System.Windows;

namespace SwiftShare;

internal sealed class UserSettings
{
    public string Language { get; set; } = "fa";
    public bool AutoCheckUpdates { get; set; }
    public string SaveFolder { get; set; } = string.Empty;
}

internal static class AppSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Swift Share");
    private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    public static string DefaultSaveFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Swift Share");

    public static UserSettings Current { get; private set; } = Load();

    private static UserSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new UserSettings { SaveFolder = DefaultSaveFolder };

            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath))
                           ?? new UserSettings();
            settings.Language = settings.Language == "en" ? "en" : "fa";
            if (string.IsNullOrWhiteSpace(settings.SaveFolder))
                settings.SaveFolder = DefaultSaveFolder;
            return settings;
        }
        catch
        {
            return new UserSettings { SaveFolder = DefaultSaveFolder };
        }
    }

    public static void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Current,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void ApplyLanguage()
    {
        var application = Application.Current;
        if (application is null) return;

        var language = Current.Language == "en" ? "en" : "fa";
        application.Resources.MergedDictionaries.Clear();
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/SwiftShare;component/Strings.{language}.xaml", UriKind.Absolute)
        });

        var direction = language == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (Window window in application.Windows)
            window.FlowDirection = direction;
    }
}