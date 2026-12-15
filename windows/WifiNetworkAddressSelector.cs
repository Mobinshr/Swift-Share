using System.Net;
using System.Net.Sockets;

namespace SwiftShare;

internal sealed record WifiNetworkAddressCandidate(
    IPAddress Address,
    bool HasGateway,
    bool IsWireless,
    string InterfaceId);

internal static class WifiNetworkAddressSelector
{
    internal static IPAddress SelectPreferredAddress(
        IEnumerable<WifiNetworkAddressCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        // A phone-hosted hotspot must be reached through an active Wi-Fi
        // interface with a gateway on the same IPv4 subnet. Do not select
        // Ethernet, VPN, loopback, link-local, or Windows Mobile Hotspot
        // addresses merely because of a hard-coded subnet.
        var wirelessRoutes = candidates
            .Where(candidate =>
                candidate.IsWireless &&
                candidate.HasGateway &&
                candidate.Address.AddressFamily == AddressFamily.InterNetwork &&
                IsUsableIpv4(candidate.Address))
            .GroupBy(candidate => candidate.InterfaceId, StringComparer.Ordinal)
            .ToArray();

        if (wirelessRoutes.Length == 0)
            throw new InvalidOperationException(
                "No active Wi-Fi route with an IPv4 gateway was found. Connect this PC to the phone's hotspot first.");

        if (wirelessRoutes.Length > 1)
            throw new InvalidOperationException(
                "More than one active Wi-Fi route was found. Disconnect other Wi-Fi networks and keep only the phone hotspot connected.");

        var addresses = wirelessRoutes[0]
            .Select(candidate => candidate.Address)
            .Distinct()
            .ToArray();

        if (addresses.Length != 1)
            throw new InvalidOperationException(
                "The connected Wi-Fi interface has multiple gateway IPv4 addresses. Keep one active address and retry.");

        return addresses[0];
    }

    internal static bool IsInSameSubnet(IPAddress address, IPAddress subnetMask, IPAddress other)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork ||
            subnetMask.AddressFamily != AddressFamily.InterNetwork ||
            other.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var addressBytes = address.GetAddressBytes();
        var maskBytes = subnetMask.GetAddressBytes();
        var otherBytes = other.GetAddressBytes();

        for (var index = 0; index < 4; index++)
        {
            if ((addressBytes[index] & maskBytes[index]) !=
                (otherBytes[index] & maskBytes[index]))
                return false;
        }

        return true;
    }

    private static bool IsUsableIpv4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] != 0 &&
            bytes[0] != 127 &&
            bytes[0] < 224 &&
            !(bytes[0] == 169 && bytes[1] == 254);
    }
}
