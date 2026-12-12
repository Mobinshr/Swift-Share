using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwiftShare;

internal sealed record WifiTrustedPeer(
    string DeviceId,
    string Name,
    string Host,
    string ProtectedSecret);

/// <summary>Persists per-user Wi-Fi trust records with Windows DPAPI protection.</summary>
internal static class WifiPairingStore
{
    internal sealed class StoreDocument
    {
        public StoreDocument() { }
        public List<WifiTrustedPeer> Peers { get; set; } = new();
    }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Swift Share", "paired-wifi.json");

    internal static IReadOnlyList<WifiTrustedPeer> GetPeers()
    {
        try
        {
            if (!File.Exists(FilePath)) return Array.Empty<WifiTrustedPeer>();
            var document = JsonSerializer.Deserialize<StoreDocument>(File.ReadAllText(FilePath));
            return document is null ? Array.Empty<WifiTrustedPeer>() : document.Peers;
        }
        catch
        {
            return Array.Empty<WifiTrustedPeer>();
        }
    }

    internal static byte[]? GetSecret(string deviceId)
    {
        var peer = GetPeers().FirstOrDefault(item =>
            string.Equals(item.DeviceId, deviceId, StringComparison.Ordinal));
        if (peer is null) return null;
        try
        {
            return ProtectedData.Unprotect(
                Convert.FromBase64String(peer.ProtectedSecret),
                Encoding.UTF8.GetBytes(deviceId),
                DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
    }

    internal static void SavePeer(string deviceId, string name, string host, byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (deviceId.Length != 32 || secret.Length != 32)
            throw new ArgumentException("A valid device ID and 256-bit pairing secret are required.");

        var protectedSecret = ProtectedData.Protect(
            secret, Encoding.UTF8.GetBytes(deviceId), DataProtectionScope.CurrentUser);
        var peers = GetPeers().Where(item => item.DeviceId != deviceId).ToList();
        peers.Add(new WifiTrustedPeer(
            deviceId,
            string.IsNullOrWhiteSpace(name) ? "Swift Share" : name[..Math.Min(name.Length, 80)],
            host,
            Convert.ToBase64String(protectedSecret)));

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new StoreDocument { Peers = peers }));
        File.Move(temporary, FilePath, overwrite: true);
    }
}
