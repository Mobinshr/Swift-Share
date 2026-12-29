using Xunit;
using System.Net;
using System.Text;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class WifiTransportTests
{
    private const string DeviceId = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void ChatMessageUsesSharedBigEndianUtf8FrameAndAcknowledgement()
    {
        using var output = new MemoryStream();
        WifiTransport.WriteChatMessage(output, "Hello");
        Assert.Equal(
            new byte[] { 6, 0, 0, 0, 5, 72, 101, 108, 108, 111 },
            output.ToArray());

        output.Position = 0;
        Assert.Equal(WifiTransport.ChatMessageCommand, output.ReadByte());
        Assert.Equal("Hello", WifiTransport.ReadChatMessage(output));

        using var acknowledgement = new MemoryStream();
        WifiTransport.WriteChatMessageAcknowledgement(acknowledgement);
        Assert.Equal(new byte[] { 7 }, acknowledgement.ToArray());
        acknowledgement.Position = 0;
        Assert.True(WifiTransport.ReadChatMessageAcknowledgement(acknowledgement));
        using var invalidAcknowledgement = new MemoryStream(new byte[] { 6 });
        Assert.False(WifiTransport.ReadChatMessageAcknowledgement(invalidAcknowledgement));
    }

    [Fact]
    public void DisconnectRequestAndAcknowledgementUseSharedCommandBytes()
    {
        using var request = new MemoryStream();
        WifiTransport.WriteDisconnectRequest(request);
        Assert.Equal(new byte[] { 8 }, request.ToArray());

        using var acknowledgement = new MemoryStream();
        WifiTransport.WriteDisconnectAcknowledgement(acknowledgement);
        Assert.Equal(new byte[] { 9 }, acknowledgement.ToArray());
        acknowledgement.Position = 0;
        Assert.True(WifiTransport.ReadDisconnectAcknowledgement(acknowledgement));

        using var invalidAcknowledgement = new MemoryStream(new byte[] { 8 });
        Assert.False(WifiTransport.ReadDisconnectAcknowledgement(invalidAcknowledgement));
    }

    [Fact]
    public void ChatMessageRejectsInvalidLengthsAndMalformedUtf8()
    {
        using var zeroLength = new MemoryStream(new byte[] { 0, 0, 0, 0 });
        Assert.Throws<InvalidDataException>(() => WifiTransport.ReadChatMessage(zeroLength));
        using var malformedUtf8 = new MemoryStream(new byte[] { 0, 0, 0, 2, 0xC3, 0x28 });
        Assert.Throws<InvalidDataException>(() => WifiTransport.ReadChatMessage(malformedUtf8));
    }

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
    public void ConnectionInvitationParsesTheSharedWireFormatAndPairingSecret()
    {
        var secret = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        var payload = WifiTransport.CreateConnectionInvitation(
            "Android phone", DeviceId, IPAddress.Parse("192.168.49.1"), secret);

        var parsed = WifiTransport.TryParseConnectionInvitation(payload, out var peer);

        Assert.True(parsed);
        Assert.NotNull(peer);
        Assert.Equal("Android phone", peer!.Name);
        Assert.Equal(IPAddress.Parse("192.168.49.1"), peer.Address);
        Assert.Equal(WifiTransport.TcpPort, peer.Port);
        Assert.Equal(DeviceId, peer.DeviceId);
        Assert.Equal(secret, peer.PairingSecret);
    }

    [Theory]
    [InlineData("SWIFT-SHARE-CONNECT/2|43820|UGM|192.168.49.1|0123456789abcdef0123456789abcdef|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("SWIFT-SHARE-CONNECT/2|43821|UGM|127.0.0.1|0123456789abcdef0123456789abcdef|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("SWIFT-SHARE-CONNECT/2|43821|UGM|192.168.49.1|bad-id|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("SWIFT-SHARE-CONNECT/2|43821|UGM|192.168.49.1|0123456789abcdef0123456789abcdef|AQ")]
    public void ConnectionInvitationRejectsInvalidPortHostIdOrSecret(string payload)
    {
        Assert.False(WifiTransport.TryParseConnectionInvitation(payload, out _));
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
    public void PeerIdentityCanMarkAnExplicitQrPairingRequest()
    {
        using var output = new MemoryStream();
        WifiTransport.WritePeerIdentity(
            output, DeviceId, "My Android Phone", pairingRequest: true);

        Assert.Equal(
            $"SWIFT-SHARE-PEER/2|{DeviceId}|TXkgQW5kcm9pZCBQaG9uZQ|PAIR\n",
            Encoding.UTF8.GetString(output.ToArray()));

        output.Position = 0;
        var parsed = WifiTransport.ReadPeerIdentity(output);
        Assert.Equal(DeviceId, parsed.DeviceId);
        Assert.Equal("My Android Phone", parsed.Name);
        Assert.True(parsed.PairingRequest);
    }


    [Fact]
    public void LastKnownPeerAddressAcceptsIpv4AndLegacyEndpointFormsOnly()
    {
        Assert.True(WifiTransport.TryParseLastKnownIpv4Address("192.168.49.23", out var address));
        Assert.Equal(IPAddress.Parse("192.168.49.23"), address);

        Assert.True(WifiTransport.TryParseLastKnownIpv4Address("192.168.49.23:51432", out address));
        Assert.Equal(IPAddress.Parse("192.168.49.23"), address);

        Assert.False(WifiTransport.TryParseLastKnownIpv4Address("169.254.1.2:51432", out _));
        Assert.False(WifiTransport.TryParseLastKnownIpv4Address("not-an-address", out _));
    }

    [Fact]
    public async Task TcpProbePongIncludesTheStablePeerId()
    {
        using var stream = new MemoryStream();
        WifiTransport.WritePingResponse(stream, DeviceId);
        stream.Position = 0;

        Assert.True(await WifiTransport.ReadPingResponseAsync(
            stream, DeviceId, CancellationToken.None));

        stream.Position = 0;
        Assert.False(await WifiTransport.ReadPingResponseAsync(
            stream, "ffffffffffffffffffffffffffffffff", CancellationToken.None));
    }

    [Fact]
    public void IncomingPeerAddressMustBeOnTheBoundWifiSubnet()
    {
        var local = IPAddress.Parse("192.168.49.1");
        var mask = IPAddress.Parse("255.255.255.0");

        Assert.True(WifiNetworkAddressSelector.IsInSameSubnet(
            local, mask, IPAddress.Parse("192.168.49.23")));
        Assert.False(WifiNetworkAddressSelector.IsInSameSubnet(
            local, mask, IPAddress.Parse("192.168.50.23")));
        Assert.False(WifiNetworkAddressSelector.IsInSameSubnet(
            local, mask, IPAddress.Loopback));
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
