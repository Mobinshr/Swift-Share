using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using SwiftShare;
using Xunit;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZXing;

namespace SwiftShare.Tests;

public sealed class WifiServiceAndQrTests
{
    [Fact]
    public void StartingBothWifiSocketsOnEphemeralPortsReturnsReadyEndpoints()
    {
        var sockets = WifiServiceSockets.Start(0, 0, IPAddress.Loopback);
        try
        {
            var tcp = (IPEndPoint)sockets.Listener.LocalEndpoint;
            var udp = (IPEndPoint)sockets.Discovery.Client.LocalEndPoint!;

            Assert.True(tcp.Port > 0);
            Assert.True(udp.Port > 0);
            Assert.Equal(IPAddress.Loopback, tcp.Address);
            Assert.Equal(IPAddress.Loopback, ((IPEndPoint)sockets.Discovery.Client.LocalEndPoint!).Address);
        }
        finally
        {
            sockets.Listener.Stop();
            sockets.Discovery.Dispose();
        }
    }

    [Fact]
    public void FailedUdpBindReleasesTheTcpListenerAndCannotLeaveHalfStartedServices()
    {
        using var occupiedUdp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var occupiedUdpPort = ((IPEndPoint)occupiedUdp.Client.LocalEndPoint!).Port;

        var tcpReservation = new TcpListener(IPAddress.Loopback, 0);
        tcpReservation.Start();
        var tcpPort = ((IPEndPoint)tcpReservation.LocalEndpoint).Port;
        tcpReservation.Stop();

        Assert.Throws<SocketException>(() =>
            WifiServiceSockets.Start(tcpPort, occupiedUdpPort, IPAddress.Loopback));

        // The helper must release its TCP socket when UDP startup fails.
        var retry = new TcpListener(IPAddress.Loopback, tcpPort);
        retry.Start();
        retry.Stop();
    }

    [Fact]
    public void ProductionQrGeneratorCreatesSquareHighResolutionPngForAPhoneParsableInvitation()
    {
        var secret = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        var payload = WifiTransport.CreateConnectionInvitation(
            "Swift Share",
            "0123456789abcdef0123456789abcdef",
            IPAddress.Parse("192.168.49.1"),
            secret);

        var png = WifiInvitationQr.CreatePng(payload);

        Assert.True(png.Length > 1_000);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4));
        Assert.True(width >= 300);
        Assert.Equal(width, height);

        // Decode the actual PNG with Windows' built-in GDI+ imaging APIs and an
        // independent ZXing decoder; the test no longer depends on WPF.
        using var pngStream = new MemoryStream(png);
        using var bitmap = new Bitmap(pngStream);
        Assert.Equal(payload, DecodeQrBitmap(bitmap));

        // Verify that the complete QR remains decodable at the WinUI 3 screen's
        // 208x208 display size, not only in the full-resolution PNG.
        using var displayBitmap = new Bitmap(208, 208, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(displayBitmap))
        {
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(bitmap, new Rectangle(0, 0, 208, 208));
        }
        Assert.Equal(payload, DecodeQrBitmap(displayBitmap));

        Assert.True(WifiTransport.TryParseConnectionInvitation(payload, out var parsed));
        Assert.NotNull(parsed);
        Assert.Equal(IPAddress.Parse("192.168.49.1"), parsed!.Address);
        Assert.Equal(secret, parsed.PairingSecret);
    }

    [Fact]
    public void DiscoveryBroadcastUsesOnlyTheSelectedWifiSubnet()
    {
        Assert.Equal(
            IPAddress.Parse("192.168.49.255"),
            WifiNetworkAddressSelector.GetSubnetBroadcastAddress(
                IPAddress.Parse("192.168.49.23"),
                IPAddress.Parse("255.255.255.0")));
        Assert.Equal(
            IPAddress.Parse("10.20.30.31"),
            WifiNetworkAddressSelector.GetSubnetBroadcastAddress(
                IPAddress.Parse("10.20.30.29"),
                IPAddress.Parse("255.255.255.252")));
    }

    [Fact]
    public void DiscoveryBroadcastRejectsInvalidOrNonBroadcastSubnetMasks()
    {
        Assert.Throws<ArgumentException>(() =>
            WifiNetworkAddressSelector.GetSubnetBroadcastAddress(
                IPAddress.Parse("192.168.49.23"),
                IPAddress.Parse("255.0.255.0")));
        Assert.Throws<ArgumentException>(() =>
            WifiNetworkAddressSelector.GetSubnetBroadcastAddress(
                IPAddress.Parse("192.168.49.23"),
                IPAddress.Parse("255.255.255.255")));
    }

    [Fact]
    public void AddressSelectionPrefersTheActivePhoneHotspotWifiRouteNotTheWindowsHostedSubnet()
    {
        var selected = WifiNetworkAddressSelector.SelectPreferredAddress(new[]
        {
            new WifiNetworkAddressCandidate(
                IPAddress.Parse("192.168.137.1"), true, false, "windows-hosted-hotspot"),
            new WifiNetworkAddressCandidate(
                IPAddress.Parse("192.168.49.23"), true, true, "phone-hotspot-wifi"),
            new WifiNetworkAddressCandidate(
                IPAddress.Parse("10.0.0.20"), false, true, "wifi-without-gateway")
        });

        Assert.Equal(IPAddress.Parse("192.168.49.23"), selected);
    }

    [Fact]
    public void AddressSelectionRejectsAmbiguousMultipleWifiGatewaysInsteadOfGuessing()
    {
        Assert.Throws<InvalidOperationException>(() =>
            WifiNetworkAddressSelector.SelectPreferredAddress(new[]
            {
                new WifiNetworkAddressCandidate(
                    IPAddress.Parse("192.168.49.23"), true, true, "phone-hotspot"),
                new WifiNetworkAddressCandidate(
                    IPAddress.Parse("192.168.1.23"), true, true, "other-wifi")
            }));
    }

    [Fact]
    public void AddressSelectionRequiresAUsableWifiGateway()
    {
        Assert.Throws<InvalidOperationException>(() =>
            WifiNetworkAddressSelector.SelectPreferredAddress(new[]
            {
                new WifiNetworkAddressCandidate(
                    IPAddress.Parse("192.168.137.1"), true, false, "ethernet"),
                new WifiNetworkAddressCandidate(
                    IPAddress.Parse("169.254.10.2"), true, true, "link-local-wifi")
            }));
    }
    [Fact]
    public void WifiServicesCannotStartUntilTheUserExplicitlyRequestsAConnection()
    {
        Assert.False(WifiServiceActivationPolicy.ShouldStartServices(false));
        Assert.True(WifiServiceActivationPolicy.ShouldStartServices(true));
    }

    [Fact]
    public void BackgroundDiscoveryRequiresBothExplicitActivationAndReadySockets()
    {
        Assert.False(WifiServiceActivationPolicy.ShouldDiscoverPeers(false, true));
        Assert.False(WifiServiceActivationPolicy.ShouldDiscoverPeers(true, false));
        Assert.True(WifiServiceActivationPolicy.ShouldDiscoverPeers(true, true));
    }

    [Fact]
    public void UnrelatedNetworkAddressChangesDoNotStopAnAvailableBoundWifiRoute()
    {
        Assert.False(WifiRouteChangePolicy.ShouldStopServicesOnAddressChange(true, true));
    }

    [Fact]
    public void BoundWifiRouteLossStopsOnlyAnActiveWifiSession()
    {
        Assert.True(WifiRouteChangePolicy.ShouldStopServicesOnAddressChange(true, false));
        Assert.False(WifiRouteChangePolicy.ShouldStopServicesOnAddressChange(false, false));
    }

    private static string? DecodeQrBitmap(Bitmap bitmap)
    {
        var rectangle = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(rectangle, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var stride = Math.Abs(data.Stride);
            var row = new byte[stride];
            var rgb = new byte[bitmap.Width * bitmap.Height * 3];
            for (var y = 0; y < bitmap.Height; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, stride);
                for (var x = 0; x < bitmap.Width; x++)
                {
                    var source = x * 3;
                    var destination = (y * bitmap.Width + x) * 3;
                    // Format24bppRgb is stored as BGR by GDI+; ZXing receives RGB24.
                    rgb[destination] = row[source + 2];
                    rgb[destination + 1] = row[source + 1];
                    rgb[destination + 2] = row[source];
                }
            }

            return new BarcodeReaderGeneric().Decode(
                rgb,
                bitmap.Width,
                bitmap.Height,
                RGBLuminanceSource.BitmapFormat.RGB24)?.Text;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

}
