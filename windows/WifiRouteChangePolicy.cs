namespace SwiftShare;

internal static class WifiRouteChangePolicy
{
    internal static bool ShouldStopServicesOnAddressChange(
        bool servicesReady,
        bool boundRouteStillAvailable) =>
        servicesReady && !boundRouteStillAvailable;
}
