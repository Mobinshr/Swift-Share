namespace SwiftShare;

internal static class WifiServiceActivationPolicy
{
    internal static bool ShouldStartServices(bool explicitlyRequestedByUser) =>
        explicitlyRequestedByUser;

    internal static bool ShouldDiscoverPeers(bool explicitlyRequestedByUser, bool servicesReady) =>
        explicitlyRequestedByUser && servicesReady;
}
