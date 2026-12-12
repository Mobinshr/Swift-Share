using Xunit;
using System.Net;
using System.Text;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class WifiTransportTests
{
    private const string DeviceId = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void DiscoveryResponsesRoundTripDeviceNamePortAndStableId()
    {
        var response = WifiTransport.CreateDiscoveryResponse("My Android Phone", DeviceId);
        var parsed = WifiTransport.TryParseResponse(
            response, response.Length, IPAddress.Parse("192.168.1.25"), out var peer);

        Assert.True(parsed);
        Assert.NotNull(peer);
        Assert.Equal("My Android Phone", peer!.Name);
        Assert.Equal(IPAddress.Parse("192.168.1.25"), peer.Address);
        Assert.Equal(WifiTransport.TcpPort, peer.Port);
        Assert.Equal(DeviceId, peer.DeviceId);
    }

    [Fact]
    public void DiscoveryResponseUsesTheSharedVersionTwoBase64UrlFormat()
    {
        var response = WifiTransport.CreateDiscoveryResponse("PC", DeviceId);
        Assert.Equal(
            $"SWIFT-SHARE-DEVICE/2|43821|{DeviceId}|UEM",
            Encoding.UTF8.GetString(response));
    }

    [Fact]
    public void ConnectionInvitationUsesTheSharedQrWireFormat()
    {
        var payload = WifiTransport.CreateConnectionInvitation(
            "Swift Share", DeviceId, IPAddress.Parse("192.168.1.25"), new byte[32]);

        Assert.Equal(
            $"SWIFT-SHARE-CONNECT/2|43821|U3dpZnQgU2hhcmU|192.168.1.25|{DeviceId}|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
            payload);
    }

    [Fact]
    public void ConnectionInvitationRejectsInvalidDeviceIdAndNonRoutableAddresses()
    {
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", "bad-id", IPAddress.Parse("192.168.1.25"), new byte[32]));
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", DeviceId, IPAddress.Loopback, new byte[32]));
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", DeviceId, IPAddress.Any, new byte[32]));
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", DeviceId, IPAddress.Parse("192.168.1.25"), new byte[16]));
    }

    [Fact]
    public void PeerIdentityRoundTripsAcrossTheSharedWireProtocol()
    {
        using var output = new MemoryStream();
        WifiTransport.WritePeerIdentity(output, DeviceId, "My Android Phone");
        output.Position = 0;
        var parsed = WifiTransport.ReadPeerIdentity(output);

        Assert.Equal(DeviceId, parsed.DeviceId);
        Assert.Equal("My Android Phone", parsed.Name);
    }

    [Fact]
    public void DiscoveryRequestMustMatchExactly()
    {
        var request = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/2");
        Assert.True(WifiTransport.IsDiscoveryRequest(request, request.Length));

        var extended = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/2-extra");
        Assert.False(WifiTransport.IsDiscoveryRequest(extended, extended.Length));
        var oldRequest = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/1");
        Assert.False(WifiTransport.IsDiscoveryRequest(oldRequest, oldRequest.Length));
    }

    [Fact]
    public void MalformedDiscoveryResponsesAreIgnored()
    {
        var malformed = Encoding.UTF8.GetBytes($"SWIFT-SHARE-DEVICE/2|not-a-port|{DeviceId}|???");
        Assert.False(WifiTransport.TryParseResponse(
            malformed, malformed.Length, IPAddress.Loopback, out _));

        var invalidId = Encoding.UTF8.GetBytes("SWIFT-SHARE-DEVICE/2|43821|bad-id|UEM");
        Assert.False(WifiTransport.TryParseResponse(
            invalidId, invalidId.Length, IPAddress.Parse("192.168.1.25"), out _));
    }
}
