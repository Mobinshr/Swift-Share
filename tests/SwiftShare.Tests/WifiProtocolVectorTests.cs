using System.Net;
using System.Text;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class WifiProtocolVectorTests
{
    [Fact]
    public void WifiInvitationDiscoveryAndPeerIdentityMatchTheSharedAndroidWindowsVectors()
    {
        var vectors = LoadVectors();
        var deviceId = vectors["deviceId"];
        var secret = Convert.FromBase64String(vectors["pairingSecretBase64Url"] + "=");

        var invitation = WifiTransport.CreateConnectionInvitation(
            vectors["deviceName"], deviceId, IPAddress.Parse(vectors["address"]), secret);
        Assert.Equal(vectors["invitationPayload"], invitation);
        Assert.True(WifiTransport.TryParseConnectionInvitation(invitation, out var parsed));
        Assert.NotNull(parsed);
        Assert.Equal(vectors["address"], parsed!.Address.ToString());
        Assert.Equal(secret, parsed.PairingSecret);

        var discovery = Encoding.UTF8.GetString(WifiTransport.CreateDiscoveryResponse("PC", deviceId));
        Assert.Equal(vectors["discoveryResponse"], discovery);

        using var identity = new MemoryStream();
        WifiTransport.WritePeerIdentity(identity, deviceId, vectors["peerIdentityName"]);
        Assert.Equal(vectors["peerIdentityLine"], Encoding.UTF8.GetString(identity.ToArray()).TrimEnd('\r', '\n'));
        identity.Position = 0;
        var parsedIdentity = WifiTransport.ReadPeerIdentity(identity);
        Assert.Equal(deviceId, parsedIdentity.DeviceId);
        Assert.Equal(vectors["peerIdentityName"], parsedIdentity.Name);
    }


    private static Dictionary<string, string> LoadVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "protocol", "wifi-v2-vectors.properties");
        Assert.True(File.Exists(path), $"Shared protocol vectors were not copied to the test output: {path}");

        return File.ReadAllLines(path)
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
            .Select(line => line.Split('=', 2))
            .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.Ordinal);
    }
}
