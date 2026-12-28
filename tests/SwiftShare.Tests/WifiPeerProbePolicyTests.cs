using System.Net;
using System.Net.Sockets;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class WifiPeerProbePolicyTests
{
    private static readonly IPAddress Local = IPAddress.Parse("192.168.49.23");
    private static readonly IPAddress Mask = IPAddress.Parse("255.255.255.0");

    [Theory]
    [InlineData(true, -1)]
    [InlineData(false, (int)WifiPeerProbeStatus.NotOnSubnet)]
    public void CandidateAddressMustBeUsableAndOnTheSelectedSubnet(
        bool sameSubnet,
        int expectedCode)
    {
        WifiPeerProbeStatus? expected = expectedCode < 0
            ? null
            : (WifiPeerProbeStatus)expectedCode;
        Assert.Equal(
            expected,
            WifiPeerProbePolicy.ClassifyCandidateAddress(
                Local, IPAddress.Parse("192.168.49.1"), sameSubnet));
    }

    [Fact]
    public void InvalidCandidateAddressesAreClassified()
    {
        Assert.Equal(
            WifiPeerProbeStatus.InvalidAddress,
            WifiPeerProbePolicy.ClassifyCandidateAddress(
                Local, null, isOnSelectedWifiSubnet: false));
        Assert.Equal(
            WifiPeerProbeStatus.InvalidAddress,
            WifiPeerProbePolicy.ClassifyCandidateAddress(
                IPAddress.Loopback, IPAddress.Parse("192.168.49.1"), isOnSelectedWifiSubnet: false));
    }

    [Theory]
    [InlineData(SocketError.ConnectionRefused, (int)WifiPeerProbeStatus.ConnectionRefused)]
    [InlineData(SocketError.TimedOut, (int)WifiPeerProbeStatus.ConnectTimeout)]
    [InlineData(SocketError.NetworkUnreachable, (int)WifiPeerProbeStatus.ConnectTimeout)]
    public void SocketErrorsAreClassified(SocketError error, int expectedCode)
    {
        Assert.Equal(
            (WifiPeerProbeStatus)expectedCode,
            WifiPeerProbePolicy.ClassifyConnectionFailure(error));
    }

    [Fact]
    public void GatewaySelectionUsesOnlyOneUsableGatewayOnTheSelectedWifiSubnet()
    {
        var selected = WifiPeerProbePolicy.SelectGatewayCandidate(
            Local,
            Mask,
            new[]
            {
                IPAddress.Parse("192.168.49.1"),
                IPAddress.Parse("10.0.0.1"),
                IPAddress.Parse("127.0.0.1")
            });

        Assert.Equal(IPAddress.Parse("192.168.49.1"), selected);
    }

    [Fact]
    public void GatewaySelectionRejectsMissingOrAmbiguousCandidates()
    {
        Assert.Null(WifiPeerProbePolicy.SelectGatewayCandidate(
            Local, Mask, new[] { IPAddress.Parse("10.0.0.1") }));
        Assert.Null(WifiPeerProbePolicy.SelectGatewayCandidate(
            Local, Mask, new[]
            {
                IPAddress.Parse("192.168.49.1"),
                IPAddress.Parse("192.168.49.254")
            }));
    }

    [Theory]
    [InlineData((byte)5, "0123456789abcdef0123456789abcdef", (int)WifiPeerProbeStatus.Reachable)]
    [InlineData((byte)5, "ffffffffffffffffffffffffffffffff", (int)WifiPeerProbeStatus.WrongIdentity)]
    [InlineData((byte)4, "0123456789abcdef0123456789abcdef", (int)WifiPeerProbeStatus.NoPong)]
    [InlineData(null, null, (int)WifiPeerProbeStatus.NoPong)]
    public void PongResponsesAreClassified(
        byte? command,
        string? responseId,
        int expectedCode)
    {
        Assert.Equal(
            (WifiPeerProbeStatus)expectedCode,
            WifiPeerProbePolicy.ClassifyPongResponse(
                command, responseId, "0123456789abcdef0123456789abcdef"));
    }

    [Fact]
    public void RetainedInboundObservationIsNotReadyForOutboundTransfer()
    {
        Assert.False(WifiPeerProbePolicy.IsReadyForTransfer(outboundProbeSucceeded: false));
        Assert.True(WifiPeerProbePolicy.IsReadyForTransfer(outboundProbeSucceeded: true));
    }
}
