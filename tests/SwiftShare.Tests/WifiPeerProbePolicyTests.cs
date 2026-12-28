using System.Net;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class WifiPeerProbePolicyTests
{
    private static readonly IPAddress Local = IPAddress.Parse("192.168.49.23");
    private static readonly IPAddress Mask = IPAddress.Parse("255.255.255.0");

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
    [InlineData((byte)5, "0123456789abcdef0123456789abcdef", WifiPeerProbeStatus.Reachable)]
    [InlineData((byte)5, "ffffffffffffffffffffffffffffffff", WifiPeerProbeStatus.WrongIdentity)]
    [InlineData((byte)4, "0123456789abcdef0123456789abcdef", WifiPeerProbeStatus.NoPong)]
    [InlineData(null, null, WifiPeerProbeStatus.NoPong)]
    public void PongResponsesAreClassified(
        byte? command,
        string? responseId,
        WifiPeerProbeStatus expected)
    {
        Assert.Equal(
            expected,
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
