using System.IO;
using System.Text.Json;

namespace SwiftShare;

internal sealed record WifiTrustedPeer(
    string DeviceId,
    string Name,
    string Host,
    string PairingSecretBase64);

/// <summary>
/// Stores paired-device records as plain JSON for the v4.1.0 connectivity diagnostic.
/// Pairing secrets are not encrypted at rest and are not used to authenticate TCP sessions.
/// </summary>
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
            if (document is null) return Array.Empty<WifiTrustedPeer>();

            // v4.0.9 stored DPAPI ciphertext. Require a plain 32-byte value so stale
            // encrypted records are discarded and the user can pair again with a fresh QR.
            foreach (var peer in document.Peers)
            {
                if (!IsValidDeviceId(peer.DeviceId) || !TryDecodeSecret(peer.PairingSecretBase64, out _))
                {
                    try { File.Delete(FilePath); } catch { }
                    return Array.Empty<WifiTrustedPeer>();
                }
            }
            return document.Peers;
        }
        catch
        {
            try { File.Delete(FilePath); } catch { }
            return Array.Empty<WifiTrustedPeer>();
        }
    }

    internal static byte[]? GetSecret(string deviceId)
    {
        var peer = GetPeers().FirstOrDefault(item =>
            string.Equals(item.DeviceId, deviceId, StringComparison.Ordinal));
        return peer is not null && TryDecodeSecret(peer.PairingSecretBase64, out var secret)
            ? secret
            : null;
    }

    internal static void SavePeer(string deviceId, string name, string host, byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (!IsValidDeviceId(deviceId) || secret.Length != 32)
            throw new ArgumentException("A valid device ID and 256-bit pairing secret are required.");

        var peers = GetPeers().Where(item => item.DeviceId != deviceId).ToList();
        peers.Add(new WifiTrustedPeer(
            deviceId,
            string.IsNullOrWhiteSpace(name) ? "Swift Share" : name[..Math.Min(name.Length, 80)],
            host,
            Convert.ToBase64String(secret)));

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new StoreDocument { Peers = peers }));
        File.Move(temporary, FilePath, overwrite: true);
    }

    internal static bool RemovePeer(string deviceId)
    {
        if (!IsValidDeviceId(deviceId)) return false;
        var peers = GetPeers().Where(item => item.DeviceId != deviceId).ToList();
        if (!File.Exists(FilePath)) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new StoreDocument { Peers = peers }));
        File.Move(temporary, FilePath, overwrite: true);
        return true;
    }

    internal static int ClearAll()
    {
        var count = GetPeers().Count;
        if (count == 0) return 0;
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new StoreDocument()));
        File.Move(temporary, FilePath, overwrite: true);
        return count;
    }

    private static bool TryDecodeSecret(string? encoded, out byte[] secret)
    {
        secret = Array.Empty<byte>();
        try
        {
            var decoded = Convert.FromBase64String(encoded ?? "");
            if (decoded.Length != 32) return false;
            secret = decoded;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool IsValidDeviceId(string? value) =>
        value is { Length: 32 } && value.All(character =>
            character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
