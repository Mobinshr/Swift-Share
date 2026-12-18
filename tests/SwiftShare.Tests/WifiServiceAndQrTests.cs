using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using SwiftShare;
using Xunit;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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

        // Decode the actual PNG produced by the Windows QR renderer with an
        // independent QR decoder. This catches clipped, malformed, or unreadable QR images.
        var bitmap = new BitmapImage();
        using (var stream = new MemoryStream(png))
        {
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
        }
        var rgb = new FormatConvertedBitmap(bitmap, PixelFormats.Rgb24, null, 0);
        var pixels = new byte[rgb.PixelWidth * rgb.PixelHeight * 3];
        rgb.CopyPixels(pixels, rgb.PixelWidth * 3, 0);
        var decoder = new BarcodeReaderGeneric();
        var decoded = decoder.Decode(
            pixels,
            rgb.PixelWidth,
            rgb.PixelHeight,
            RGBLuminanceSource.BitmapFormat.RGB24);
        Assert.NotNull(decoded);
        Assert.Equal(payload, decoded!.Text);

        // Verify that the complete QR remains decodable at the WinUI 3 screen's
        // actual 208x208 display size, not only in the full-resolution PNG.
        var displayScale = 208d / bitmap.PixelWidth;
        var displayBitmap = new TransformedBitmap(
            bitmap,
            new ScaleTransform(displayScale, displayScale));
        var displayRgb = new FormatConvertedBitmap(displayBitmap, PixelFormats.Rgb24, null, 0);
        var displayPixels = new byte[displayRgb.PixelWidth * displayRgb.PixelHeight * 3];
        displayRgb.CopyPixels(displayPixels, displayRgb.PixelWidth * 3, 0);
        var displayDecoded = new BarcodeReaderGeneric().Decode(
            displayPixels,
            displayRgb.PixelWidth,
            displayRgb.PixelHeight,
            RGBLuminanceSource.BitmapFormat.RGB24);
        Assert.NotNull(displayDecoded);
        Assert.Equal(payload, displayDecoded!.Text);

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
}
