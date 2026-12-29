using System.Text.Json;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class AppPreferencesTests
{
    [Fact]
    public void JsonRoundTripPreservesLanguageSaveFolderAndPairedDeviceIdentity()
    {
        var preferences = new AppPreferences
        {
            PreferredTransport = "wifi",
            Language = "en",
            AutoCheckUpdates = false,
            DiagnosticsEnabled = true,
            SnowEffectEnabled = true,
            DiagnosticsLevel = "VERBOSE",
            LastUpdateCheckUtc = new DateTime(2026, 12, 18, 12, 30, 0, DateTimeKind.Utc),
            UpdateAvailable = true,
            SaveFolder = Path.Combine(Path.GetTempPath(), "Swift Share Preferences Test"),
            WifiDeviceId = "a4d9281cbecf47b9a8124f89d0356e71"
        };

        var json = JsonSerializer.Serialize(preferences);
        var restored = JsonSerializer.Deserialize<AppPreferences>(json);

        Assert.NotNull(restored);
        Assert.Equal(preferences.PreferredTransport, restored.PreferredTransport);
        Assert.Equal(preferences.Language, restored.Language);
        Assert.Equal(preferences.AutoCheckUpdates, restored.AutoCheckUpdates);
        Assert.Equal(preferences.DiagnosticsEnabled, restored.DiagnosticsEnabled);
        Assert.Equal(preferences.SnowEffectEnabled, restored.SnowEffectEnabled);
        Assert.Equal(preferences.DiagnosticsLevel, restored.DiagnosticsLevel);
        Assert.Equal(preferences.LastUpdateCheckUtc, restored.LastUpdateCheckUtc);
        Assert.Equal(preferences.UpdateAvailable, restored.UpdateAvailable);
        Assert.Equal(preferences.SaveFolder, restored.SaveFolder);
        Assert.Equal(preferences.WifiDeviceId, restored.WifiDeviceId);
    }
}
