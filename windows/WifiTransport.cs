using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace SwiftShare;

internal sealed record WifiPeer(string Name, IPAddress Address, int Port)
{
    internal string AddressText => Address.ToString();
}

internal static class WifiTransport
{
    internal const int TcpPort = 43821;
    internal const int DiscoveryPort = 43820;
    private const string Request = "SWIFT-SHARE-DISCOVER/1";
    private const string ResponsePrefix = "SWIFT-SHARE-DEVICE/1";

    internal static byte[] CreateDiscoveryResponse(string deviceName)
    {
        var safeName = Convert.ToBase64String(Encoding.UTF8.GetBytes(deviceName))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return Encoding.UTF8.GetBytes($"{ResponsePrefix}|{TcpPort}|{safeName}");
    }

    internal static bool IsDiscoveryRequest(byte[] bytes, int length) =>
        Encoding.UTF8.GetString(bytes, 0, length) == Request;

    internal static string CreateConnectionInvitation(string deviceName, IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
            IPAddress.IsLoopback(address) || address.GetAddressBytes()[0] is 0 or 127 or >= 224)
            throw new ArgumentException("A usable local IPv4 address is required.", nameof(address));

        var safeName = string.IsNullOrWhiteSpace(deviceName)
            ? "Swift Share"
            : deviceName[..Math.Min(deviceName.Length, 80)];
        var encodedName = Convert.ToBase64String(Encoding.UTF8.GetBytes(safeName))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"SWIFT-SHARE-CONNECT/1|{TcpPort}|{encodedName}|{address}";
    }

    internal static bool TryParseResponse(
        byte[] bytes, int length, IPAddress address, out WifiPeer? peer)
    {
        peer = null;
        var fields = Encoding.UTF8.GetString(bytes, 0, length).Split('|');
        if (fields.Length != 3 || fields[0] != ResponsePrefix ||
            !int.TryParse(fields[1], out var port) || port is < 1 or > 65535)
            return false;

        try
        {
            var normalized = fields[2].Replace('-', '+').Replace('_', '/');
            normalized += new string('=', (4 - normalized.Length % 4) % 4);
            var name = Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
            if (string.IsNullOrWhiteSpace(name)) name = "Swift Share";
            peer = new WifiPeer(name[..Math.Min(name.Length, 80)], address, port);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    internal static async Task<IReadOnlyList<WifiPeer>> DiscoverAsync(
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var client = new UdpClient { EnableBroadcast = true };
        var broadcasts = new HashSet<IPAddress> { IPAddress.Broadcast };
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            try
            {
                foreach (var address in network.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (address.IPv4Mask is null) continue;
                    var ip = address.Address.GetAddressBytes();
                    var mask = address.IPv4Mask.GetAddressBytes();
                    var broadcast = new byte[4];
                    for (var index = 0; index < 4; index++)
                        broadcast[index] = (byte)(ip[index] | (mask[index] ^ 255));
                    broadcasts.Add(new IPAddress(broadcast));
                }
            }
            catch (NetworkInformationException) { }
        }

        var request = Encoding.UTF8.GetBytes(Request);
        var found = new Dictionary<string, WifiPeer>(StringComparer.OrdinalIgnoreCase);
        var deadline = DateTime.UtcNow + timeout;
        var lastBroadcast = DateTime.MinValue;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTime.UtcNow - lastBroadcast >= TimeSpan.FromMilliseconds(650))
            {
                foreach (var address in broadcasts)
                {
                    try
                    {
                        await client.SendAsync(
                            request, new IPEndPoint(address, DiscoveryPort), cancellationToken);
                    }
                    catch (SocketException) { }
                }
                lastBroadcast = DateTime.UtcNow;
            }

            using var receiveTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            receiveTimeout.CancelAfter(TimeSpan.FromMilliseconds(250));
            try
            {
                var response = await client.ReceiveAsync(receiveTimeout.Token);
                if (TryParseResponse(
                        response.Buffer, response.Buffer.Length, response.RemoteEndPoint.Address,
                        out var peer) && peer is not null)
                    found[peer.Address.ToString()] = peer;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Keep searching until the discovery window closes.
            }
        }

        return found.Values.OrderBy(peer => peer.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static async Task RespondToDiscoveryAsync(
        UdpClient server, string deviceName, CancellationToken cancellationToken)
    {
        var response = CreateDiscoveryResponse(deviceName);
        while (!cancellationToken.IsCancellationRequested)
        {
            UdpReceiveResult request;
            try
            {
                request = await server.ReceiveAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            if (!IsDiscoveryRequest(request.Buffer, request.Buffer.Length)) continue;
            await server.SendAsync(
                response, request.RemoteEndPoint, cancellationToken);
        }
    }
}
