using Xunit;
using System.Net;
using System.Text;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class WifiTransportTests
{
    [Fact]
    public void DiscoveryResponsesRoundTripDeviceNameAndPort()
    {
        var response = WifiTransport.CreateDiscoveryResponse("My Android Phone");

        var parsed = WifiTransport.TryParseResponse(
            response, response.Length, IPAddress.Parse("192.168.1.25"), out var peer);

        Assert.True(parsed);
        Assert.NotNull(peer);
        Assert.Equal("My Android Phone", peer!.Name);
        Assert.Equal(IPAddress.Parse("192.168.1.25"), peer.Address);
        Assert.Equal(WifiTransport.TcpPort, peer.Port);
    }

    [Fact]
    public void DiscoveryResponseUsesTheSharedBase64UrlWireFormat()
    {
        var response = WifiTransport.CreateDiscoveryResponse("PC");
        Assert.Equal("SWIFT-SHARE-DEVICE/1|43821|UEM", Encoding.UTF8.GetString(response));
    }

    [Fact]
    public void ConnectionInvitationUsesTheSharedQrWireFormat()
    {
        var payload = WifiTransport.CreateConnectionInvitation(
            "Swift Share", IPAddress.Parse("192.168.1.25"));

        Assert.Equal(
            "SWIFT-SHARE-CONNECT/1|43821|U3dpZnQgU2hhcmU|192.168.1.25",
            payload);
    }

    [Fact]
    public void ConnectionInvitationRejectsNonRoutableAddresses()
    {
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", IPAddress.Loopback));
        Assert.Throws<ArgumentException>(() =>
            WifiTransport.CreateConnectionInvitation("PC", IPAddress.Any));
    }

    [Fact]
    public void DiscoveryRequestMustMatchExactly()
    {
        var request = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/1");
        Assert.True(WifiTransport.IsDiscoveryRequest(request, request.Length));

        var extended = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/1-extra");
        Assert.False(WifiTransport.IsDiscoveryRequest(extended, extended.Length));
    }

    [Fact]
    public void MalformedDiscoveryResponsesAreIgnored()
    {
        var malformed = Encoding.UTF8.GetBytes("SWIFT-SHARE-DEVICE/1|not-a-port|???");
        Assert.False(WifiTransport.TryParseResponse(
            malformed, malformed.Length, IPAddress.Loopback, out _));
    }
}
