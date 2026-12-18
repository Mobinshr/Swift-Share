using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace SwiftShare;

internal sealed record WifiPeer(string Name, IPAddress Address, int Port, string DeviceId, byte[]? PairingSecret = null)
{
    internal string AddressText => Address.ToString();
}

internal sealed record WifiPeerIdentity(string DeviceId, string Name, bool PairingRequest = false);

internal static class WifiTransport
{
    internal const int TcpPort = 43821;
    internal const int DiscoveryPort = 43820;
    internal const byte PairCommand = 1;
    internal const byte PairAcceptedCommand = 2;
    internal const byte TransferCommand = 3;
    private const string Request = "SWIFT-SHARE-DISCOVER/2";
    private const string ResponsePrefix = "SWIFT-SHARE-DEVICE/2";
    private const string InvitationPrefix = "SWIFT-SHARE-CONNECT/2";
    private const string IdentityPrefix = "SWIFT-SHARE-PEER/1";
    private const string PairingIdentityPrefix = "SWIFT-SHARE-PEER/2";

    internal static byte[] CreateDiscoveryResponse(string deviceName, string deviceId)
    {
        ValidateDeviceId(deviceId);
        return Encoding.UTF8.GetBytes($"{ResponsePrefix}|{TcpPort}|{deviceId}|{Encode(deviceName)}");
    }

    internal static bool IsDiscoveryRequest(byte[] bytes, int length) =>
        Encoding.UTF8.GetString(bytes, 0, length) == Request;

    internal static string CreateConnectionInvitation(
        string deviceName, string deviceId, IPAddress address, byte[] pairingSecret)
    {
        ArgumentNullException.ThrowIfNull(address);
        ValidateDeviceId(deviceId);
        if (pairingSecret is null || pairingSecret.Length != 32)
            throw new ArgumentException("A 32-byte pairing key is required.", nameof(pairingSecret));
        if (address.AddressFamily != AddressFamily.InterNetwork ||
            IPAddress.IsLoopback(address) || address.GetAddressBytes()[0] is 0 or 127 or >= 224)
            throw new ArgumentException("A usable local IPv4 address is required.", nameof(address));

        var secret = Convert.ToBase64String(pairingSecret).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{InvitationPrefix}|{TcpPort}|{Encode(deviceName)}|{address}|{deviceId}|{secret}";
    }

    internal static bool TryParseConnectionInvitation(string payload, out WifiPeer? peer)
    {
        peer = null;
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 4096) return false;
        var fields = payload.Trim().Split('|');
        if (fields.Length != 6 || fields[0] != InvitationPrefix ||
            !int.TryParse(fields[1], out var port) || port != TcpPort ||
            !IsValidDeviceId(fields[4]))
            return false;

        if (!IPAddress.TryParse(fields[3], out var address) ||
            address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var octets = address.GetAddressBytes();
        if (octets[0] is 0 or 127 or >= 224 || IPAddress.IsLoopback(address))
            return false;

        try
        {
            var name = Decode(fields[2]);
            if (string.IsNullOrWhiteSpace(name)) name = "Swift Share";
            var normalizedSecret = fields[5].Replace('-', '+').Replace('_', '/');
            normalizedSecret += new string('=', (4 - normalizedSecret.Length % 4) % 4);
            var secret = Convert.FromBase64String(normalizedSecret);
            if (secret.Length != 32) return false;
            peer = new WifiPeer(name[..Math.Min(name.Length, 80)], address, port, fields[4], secret);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    internal static bool TryParseResponse(
        byte[] bytes, int length, IPAddress address, out WifiPeer? peer)
    {
        peer = null;
        var fields = Encoding.UTF8.GetString(bytes, 0, length).Split('|');
        if (fields.Length != 4 || fields[0] != ResponsePrefix ||
            !int.TryParse(fields[1], out var port) || port is < 1 or > 65535 ||
            !IsValidDeviceId(fields[2]))
            return false;

        try
        {
            var name = Decode(fields[3]);
            if (string.IsNullOrWhiteSpace(name)) name = "Swift Share";
            peer = new WifiPeer(name[..Math.Min(name.Length, 80)], address, port, fields[2]);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    internal static void WritePeerIdentity(
        Stream stream,
        string deviceId,
        string deviceName,
        bool pairingRequest = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateDeviceId(deviceId);
        var prefix = pairingRequest ? PairingIdentityPrefix : IdentityPrefix;
        var pairingMode = pairingRequest ? "|PAIR" : "";
        var line = Encoding.UTF8.GetBytes($"{prefix}|{deviceId}|{Encode(deviceName)}{pairingMode}\n");
        if (line.Length > 512) throw new InvalidDataException("The peer identity is too large.");
        stream.Write(line);
        stream.Flush();
    }

    internal static WifiPeerIdentity ReadPeerIdentity(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        while (buffer.Length <= 512)
        {
            var value = stream.ReadByte();
            if (value < 0) throw new EndOfStreamException("The peer identity was interrupted.");
            if (value == 10) break;
            if (value != 13) buffer.WriteByte((byte)value);
        }
        if (buffer.Length > 512) throw new InvalidDataException("The peer identity is too large.");

        var fields = Encoding.UTF8.GetString(buffer.ToArray()).Split('|');
        var pairingRequest = fields.Length switch
        {
            3 when fields[0] == IdentityPrefix => false,
            4 when fields[0] == PairingIdentityPrefix && fields[3] == "PAIR" => true,
            _ => throw new CryptographicException("The peer device identity or request mode is invalid.")
        };
        if (!IsValidDeviceId(fields[1]))
            throw new CryptographicException("The peer device identity is invalid.");
        var name = Decode(fields[2]);
        if (string.IsNullOrWhiteSpace(name)) name = "Swift Share";
        return new WifiPeerIdentity(fields[1], name[..Math.Min(name.Length, 80)], pairingRequest);
    }

    internal static async Task<IReadOnlyList<WifiPeer>> DiscoverAsync(
        IPAddress bindAddress,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bindAddress);
        if (bindAddress.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("Discovery requires a local Wi-Fi IPv4 address.", nameof(bindAddress));

        var broadcastAddress = GetBroadcastAddressForLocalAddress(bindAddress);
        using var client = new UdpClient(new IPEndPoint(bindAddress, 0))
        {
            EnableBroadcast = true
        };

        var request = Encoding.UTF8.GetBytes(Request);
        var found = new Dictionary<string, WifiPeer>(StringComparer.OrdinalIgnoreCase);
        var deadline = DateTime.UtcNow + timeout;
        var lastBroadcast = DateTime.MinValue;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTime.UtcNow - lastBroadcast >= TimeSpan.FromMilliseconds(650))
            {
                try
                {
                    await client.SendAsync(
                        request,
                        new IPEndPoint(broadcastAddress, DiscoveryPort),
                        cancellationToken);
                }
                catch (SocketException)
                {
                    // A transient broadcast error is retried during the bounded window.
                }
                lastBroadcast = DateTime.UtcNow;
            }

            using var receiveTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            receiveTimeout.CancelAfter(TimeSpan.FromMilliseconds(250));
            try
            {
                var response = await client.ReceiveAsync(receiveTimeout.Token);
                if (TryParseResponse(response.Buffer, response.Buffer.Length, response.RemoteEndPoint.Address, out var peer) &&
                    peer is not null)
                    found[peer.DeviceId] = peer;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Keep searching until the discovery window closes.
            }
        }

        return found.Values.OrderBy(peer => peer.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static IPAddress GetBroadcastAddressForLocalAddress(IPAddress localAddress)
    {
        var matches = new List<IPAddress>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
                continue;
            try
            {
                foreach (var entry in network.GetIPProperties().UnicastAddresses)
                {
                    if (entry.IPv4Mask is null || !entry.Address.Equals(localAddress))
                        continue;
                    matches.Add(WifiNetworkAddressSelector.GetSubnetBroadcastAddress(
                        entry.Address, entry.IPv4Mask));
                }
            }
            catch (NetworkInformationException)
            {
                // Ignore interfaces that disappear while the network is changing.
            }
        }

        var unique = matches.Distinct().ToArray();
        if (unique.Length != 1)
            throw new InvalidOperationException(
                "The selected Wi-Fi address does not map to one unambiguous broadcast-capable subnet.");
        return unique[0];
    }

    internal static async Task RespondToDiscoveryAsync(
        UdpClient server, string deviceName, string deviceId, CancellationToken cancellationToken)
    {
        var response = CreateDiscoveryResponse(deviceName, deviceId);
        while (!cancellationToken.IsCancellationRequested)
        {
            UdpReceiveResult request;
            try { request = await server.ReceiveAsync(cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            if (!IsDiscoveryRequest(request.Buffer, request.Buffer.Length)) continue;
            await server.SendAsync(response, request.RemoteEndPoint, cancellationToken);
        }
    }

    private static string Encode(string value)
    {
        var safe = string.IsNullOrWhiteSpace(value) ? "Swift Share" : value[..Math.Min(value.Length, 80)];
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(safe))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static string Decode(string value)
    {
        var normalized = value.Replace('-', '+').Replace('_', '/');
        normalized += new string('=', (4 - normalized.Length % 4) % 4);
        return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
    }

    private static bool IsValidDeviceId(string value) =>
        value.Length == 32 && value.All(character =>
            character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static void ValidateDeviceId(string value)
    {
        if (!IsValidDeviceId(value))
            throw new ArgumentException("A 32-character lowercase device ID is required.", nameof(value));
    }
}
