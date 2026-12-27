using System.Net;

namespace SwiftShare;

/// <summary>
/// Keeps a recently observed, already-paired peer available through short
/// discovery gaps, but never carries it across a Wi-Fi route change.
/// </summary>
internal static class WifiPeerDiscoveryRetentionPolicy
{
    internal static bool ShouldRetain(
        IPAddress observedLocalAddress,
        IPAddress currentLocalAddress,
        DateTime lastSeenUtc,
        DateTime nowUtc,
        TimeSpan maximumAge)
    {
        ArgumentNullException.ThrowIfNull(observedLocalAddress);
        ArgumentNullException.ThrowIfNull(currentLocalAddress);

        if (maximumAge <= TimeSpan.Zero || nowUtc < lastSeenUtc)
            return false;

        return observedLocalAddress.Equals(currentLocalAddress) &&
            nowUtc - lastSeenUtc <= maximumAge;
    }
}
