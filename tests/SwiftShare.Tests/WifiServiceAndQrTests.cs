using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using SwiftShare;
using Xunit;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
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

        // Decode the actual PNG with an independent decoder. This test is cross-platform
        // and intentionally does not depend on WPF or a desktop UI framework.
        Assert.Equal(payload, DecodeQrPng(png));

        // Verify that the complete QR remains decodable at the WinUI 3 screen's
        // 208x208 display size, not only in the full-resolution PNG.
        Assert.Equal(payload, DecodeQrPng(png, 208));

        Assert.True(WifiTransport.TryParseConnectionInvitation(payload, out var parsed));
        Assert.NotNull(parsed);
        Assert.Equal(IPAddress.Parse("192.168.49.1"), parsed!.Address);
        Assert.Equal(secret, parsed.PairingSecret);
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
    private static string? DecodeQrPng(byte[] png, int? displaySize = null)
    {
        using var image = Image.Load<Rgb24>(png);
        if (displaySize is int size)
        {
            image.Mutate(context => context.Resize(
                new ResizeOptions
                {
                    Size = new Size(size, size),
                    Mode = ResizeMode.Stretch,
                    Sampler = KnownResamplers.NearestNeighbor
                }));
        }

        var pixels = new byte[image.Width * image.Height * 3];
        var offset = 0;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    pixels[offset++] = row[x].R;
                    pixels[offset++] = row[x].G;
                    pixels[offset++] = row[x].B;
                }
            }
        });

        return new BarcodeReaderGeneric().Decode(
            pixels,
            image.Width,
            image.Height,
            RGBLuminanceSource.BitmapFormat.RGB24)?.Text;
    }

}
