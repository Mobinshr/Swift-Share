using System.Net;
using System.Net.Sockets;

namespace SwiftShare;

internal enum WifiPeerProbeStatus
{
    Reachable,
    ConnectTimeout,
    ConnectionRefused,
    WrongIdentity,
    NoPong,
    NotOnSubnet,
    InvalidAddress
}

internal sealed record WifiPeerProbeResult(
    WifiPeerProbeStatus Status,
    string AddressKind,
    IPAddress? Address = null)
{
    internal bool IsReachable => Status == WifiPeerProbeStatus.Reachable;
}

internal static class WifiPeerProbePolicy
{
    internal static WifiPeerProbeStatus? ClassifyCandidateAddress(
        IPAddress? localAddress,
        IPAddress? candidateAddress,
        bool isOnSelectedWifiSubnet)
    {
        if (localAddress is null || candidateAddress is null ||
            !WifiTransport.IsUsableIpv4Address(localAddress) ||
            !WifiTransport.IsUsableIpv4Address(candidateAddress))
            return WifiPeerProbeStatus.InvalidAddress;

        return isOnSelectedWifiSubnet ? null : WifiPeerProbeStatus.NotOnSubnet;
    }

    internal static WifiPeerProbeStatus ClassifyConnectionFailure(SocketError error) =>
        error == SocketError.ConnectionRefused
            ? WifiPeerProbeStatus.ConnectionRefused
            : WifiPeerProbeStatus.ConnectTimeout;

    internal static IPAddress? SelectGatewayCandidate(
        IPAddress localAddress,
        IPAddress subnetMask,
        IEnumerable<IPAddress> gatewayCandidates)
    {
        ArgumentNullException.ThrowIfNull(localAddress);
        ArgumentNullException.ThrowIfNull(subnetMask);
        ArgumentNullException.ThrowIfNull(gatewayCandidates);

        if (!WifiTransport.IsUsableIpv4Address(localAddress) ||
            subnetMask.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return null;

        var matches = gatewayCandidates
            .Where(WifiTransport.IsUsableIpv4Address)
            .Where(candidate => WifiNetworkAddressSelector.IsInSameSubnet(
                localAddress, subnetMask, candidate))
            .Distinct()
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    internal static WifiPeerProbeStatus ClassifyPongResponse(
        byte? command,
        string? responseDeviceId,
        string expectedDeviceId)
    {
        if (command != WifiTransport.PongCommand || string.IsNullOrWhiteSpace(responseDeviceId))
            return WifiPeerProbeStatus.NoPong;

        return string.Equals(responseDeviceId, expectedDeviceId, StringComparison.Ordinal)
            ? WifiPeerProbeStatus.Reachable
            : WifiPeerProbeStatus.WrongIdentity;
    }

    internal static bool IsReadyForTransfer(bool outboundProbeSucceeded) =>
        outboundProbeSucceeded;
}
