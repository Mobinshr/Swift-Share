using System.Net;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class WifiPeerDiscoveryRetentionPolicyTests
{
    private static readonly IPAddress LocalAddress = IPAddress.Parse("192.168.49.23");

    [Fact]
    public void RetainsRecentlyConfirmedPeerOnTheSameWifiRoute()
    {
        var now = DateTime.UtcNow;

        Assert.True(WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
            LocalAddress,
            LocalAddress,
            now.AddSeconds(-30),
            now,
            TimeSpan.FromSeconds(90)));
    }

    [Fact]
    public void ExpiresPeerAfterTheRetentionWindow()
    {
        var now = DateTime.UtcNow;

        Assert.False(WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
            LocalAddress,
            LocalAddress,
            now.AddSeconds(-91),
            now,
            TimeSpan.FromSeconds(90)));
    }

    [Fact]
    public void DoesNotCarryPeerAcrossWifiRouteChange()
    {
        var now = DateTime.UtcNow;

        Assert.False(WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
            LocalAddress,
            IPAddress.Parse("192.168.1.23"),
            now.AddSeconds(-10),
            now,
            TimeSpan.FromSeconds(90)));
    }

    [Fact]
    public void RejectsFutureObservationTimestampsAndInvalidWindows()
    {
        var now = DateTime.UtcNow;

        Assert.False(WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
            LocalAddress,
            LocalAddress,
            now.AddSeconds(1),
            now,
            TimeSpan.FromSeconds(90)));

        Assert.False(WifiPeerDiscoveryRetentionPolicy.ShouldRetain(
            LocalAddress,
            LocalAddress,
            now,
            now,
            TimeSpan.Zero));
    }
}
