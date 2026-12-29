using System.IO;
using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace SwiftShare;

internal sealed record WifiPeer(
    string Name,
    IPAddress Address,
    int Port,
    string DeviceId,
    byte[]? PairingSecret = null,
    bool IsReachableForSending = false,
    WifiPeerProbeStatus? ProbeStatus = null,
    DateTime? LastInboundSeenUtc = null)
{
    internal string AddressText => Address.ToString();
    internal string DisplayName => Name + (IsReachableForSending ? " · ✓" : " · …");
}

internal sealed record WifiPeerIdentity(string DeviceId, string Name, bool PairingRequest = false);

internal static class WifiTransport
{
    internal const int TcpPort = 43821;
    internal const int DiscoveryPort = 43820;
    internal const byte PairCommand = 1;
    internal const byte PairAcceptedCommand = 2;
    internal const byte TransferCommand = 3;
    internal const byte PingCommand = 4;
    internal const byte PongCommand = 5;
    internal const byte ChatMessageCommand = 6;
    internal const byte ChatMessageAcknowledgement = 7;
    internal const byte DisconnectCommand = 8;
    internal const byte DisconnectAcknowledgement = 9;
    internal const int MaximumChatMessageBytes = 8192;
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


    internal static bool TryParseLastKnownIpv4Address(string? value, out IPAddress? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var text = value.Trim();
        if (IPAddress.TryParse(text, out var parsed))
        {
            address = parsed;
        }
        else if (IPEndPoint.TryParse(text, out var endpoint) && endpoint is not null)
        {
            address = endpoint.Address;
        }

        return address is not null &&
            address.AddressFamily == AddressFamily.InterNetwork &&
            IsUsableIpv4Address(address);
    }

    internal static void WriteChatMessage(Stream stream, string message)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var payload = Encoding.UTF8.GetBytes(message.Trim());
        if (payload.Length is < 1 or > MaximumChatMessageBytes || message.Contains('\0'))
            throw new InvalidDataException("The chat message is empty or too large.");

        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, payload.Length);
        stream.WriteByte(ChatMessageCommand);
        stream.Write(length);
        stream.Write(payload);
        stream.Flush();
    }

    internal static string ReadChatMessage(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var lengthBytes = new byte[4];
        stream.ReadExactly(lengthBytes);
        var length = BinaryPrimitives.ReadInt32BigEndian(lengthBytes);
        if (length is < 1 or > MaximumChatMessageBytes)
            throw new InvalidDataException("The chat message length is invalid.");

        var payload = new byte[length];
        stream.ReadExactly(payload);
        string message;
        try
        {
            message = new UTF8Encoding(false, true).GetString(payload);
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException("The chat message is not valid UTF-8.", error);
        }

        if (string.IsNullOrWhiteSpace(message) || message.Contains('\0'))
            throw new InvalidDataException("The chat message is empty or invalid.");
        return message;
    }

    internal static void WriteChatMessageAcknowledgement(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.WriteByte(ChatMessageAcknowledgement);
        stream.Flush();
    }

    internal static bool ReadChatMessageAcknowledgement(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return stream.ReadByte() == ChatMessageAcknowledgement;
    }

    internal static void WriteDisconnectRequest(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.WriteByte(DisconnectCommand);
        stream.Flush();
    }

    internal static void WriteDisconnectAcknowledgement(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.WriteByte(DisconnectAcknowledgement);
        stream.Flush();
    }

    internal static bool ReadDisconnectAcknowledgement(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return stream.ReadByte() == DisconnectAcknowledgement;
    }

    internal static void WritePingResponse(Stream stream, string deviceId)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateDeviceId(deviceId);
        stream.WriteByte(PongCommand);
        stream.Write(Encoding.ASCII.GetBytes(deviceId));
        stream.Flush();
    }

    internal static async Task<bool> ReadPingResponseAsync(
        Stream stream,
        string expectedDeviceId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateDeviceId(expectedDeviceId);

        var command = new byte[1];
        if (await stream.ReadAsync(command.AsMemory(), cancellationToken) != 1 ||
            command[0] != PongCommand)
            return false;

        var identity = new byte[32];
        await stream.ReadExactlyAsync(identity.AsMemory(), cancellationToken);
        return string.Equals(
            Encoding.ASCII.GetString(identity),
            expectedDeviceId,
            StringComparison.Ordinal);
    }

    internal static async Task<WifiPeerProbeResult> ProbePairedPeerAsync(
        IPAddress localAddress,
        IPAddress? candidateAddress,
        string addressKind,
        string localDeviceId,
        string localDeviceName,
        string expectedPeerDeviceId,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(localAddress);
        ValidateDeviceId(localDeviceId);
        ValidateDeviceId(expectedPeerDeviceId);
        var peerSuffix = expectedPeerDeviceId.Length >= 6
            ? expectedPeerDeviceId[^6..]
            : "invalid";
        var candidateStatus = WifiPeerProbePolicy.ClassifyCandidateAddress(
            localAddress,
            candidateAddress,
            candidateAddress is not null &&
                IsUsableIpv4Address(localAddress) &&
                IsOnSameLocalWifiSubnet(localAddress, candidateAddress));
        if (candidateStatus is { } invalidStatus)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result={invalidStatus}; DeviceIdSuffix={peerSuffix}.");
            return new WifiPeerProbeResult(invalidStatus, addressKind, candidateAddress);
        }

        var peerAddress = candidateAddress!;

        var probeTimeout = timeout ?? TimeSpan.FromMilliseconds(1800);
        using var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        client.Client.Bind(new IPEndPoint(localAddress, 0));

        using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connectCts.CancelAfter(probeTimeout);
        try
        {
            await client.ConnectAsync(peerAddress, TcpPort, connectCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result=ConnectTimeout; DeviceIdSuffix={peerSuffix}.");
            return new WifiPeerProbeResult(
                WifiPeerProbeStatus.ConnectTimeout, addressKind, candidateAddress);
        }
        catch (SocketException error) when (error.SocketErrorCode == SocketError.ConnectionRefused)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result=ConnectionRefused; DeviceIdSuffix={peerSuffix}.");
            var status = WifiPeerProbePolicy.ClassifyConnectionFailure(error.SocketErrorCode);
            return new WifiPeerProbeResult(status, addressKind, candidateAddress);
        }
        catch (SocketException error) when (!cancellationToken.IsCancellationRequested)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result=ConnectTimeout; socket={error.SocketErrorCode}; DeviceIdSuffix={peerSuffix}.");
            var status = WifiPeerProbePolicy.ClassifyConnectionFailure(error.SocketErrorCode);
            return new WifiPeerProbeResult(status, addressKind, candidateAddress);
        }

        using var stream = client.GetStream();
        try
        {
            WritePeerIdentity(stream, localDeviceId, localDeviceName);
            stream.WriteByte(PingCommand);
            stream.Flush();

            using var pongCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            pongCts.CancelAfter(probeTimeout);
            var command = new byte[1];
            if (await stream.ReadAsync(command.AsMemory(), pongCts.Token) != 1 ||
                command[0] != PongCommand)
            {
                AppDiagnostics.Verbose(
                    "Wi-Fi",
                    $"Outbound paired-peer probe: candidate={addressKind}; result=NoPong; DeviceIdSuffix={peerSuffix}.");
                return new WifiPeerProbeResult(
                    WifiPeerProbeStatus.NoPong, addressKind, peerAddress);
            }

            var identity = new byte[32];
            await stream.ReadExactlyAsync(identity.AsMemory(), pongCts.Token);
            var responseId = Encoding.ASCII.GetString(identity);
            var status = WifiPeerProbePolicy.ClassifyPongResponse(
                command[0], responseId, expectedPeerDeviceId);
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result={status}; DeviceIdSuffix={peerSuffix}.");
            return new WifiPeerProbeResult(status, addressKind, candidateAddress);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result=NoPong; DeviceIdSuffix={peerSuffix}.");
            return new WifiPeerProbeResult(
                WifiPeerProbeStatus.NoPong, addressKind, candidateAddress);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            AppDiagnostics.Verbose(
                "Wi-Fi",
                $"Outbound paired-peer probe: candidate={addressKind}; result=NoPong; error={error.GetType().Name}; DeviceIdSuffix={peerSuffix}.");
            return new WifiPeerProbeResult(
                WifiPeerProbeStatus.NoPong, addressKind, candidateAddress);
        }
    }

    private static bool IsOnSameLocalWifiSubnet(IPAddress localAddress, IPAddress peerAddress)
    {
        try
        {
            var masks = new List<IPAddress>();
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up ||
                    network.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
                    continue;

                try
                {
                    foreach (var entry in network.GetIPProperties().UnicastAddresses)
                    {
                        if (entry.Address.Equals(localAddress) &&
                            entry.IPv4Mask is { AddressFamily: AddressFamily.InterNetwork } mask)
                            masks.Add(mask);
                    }
                }
                catch (NetworkInformationException)
                {
                    // Ignore Wi-Fi adapters that disappear during a route change.
                }
            }

            var uniqueMasks = masks.Distinct().ToArray();
            return uniqueMasks.Length == 1 &&
                WifiNetworkAddressSelector.IsInSameSubnet(localAddress, uniqueMasks[0], peerAddress);
        }
        catch (NetworkInformationException)
        {
            return false;
        }
    }

    internal static bool IsUsableIpv4Address(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] != 0 && bytes[0] != 127 && bytes[0] < 224 &&
            !(bytes[0] == 169 && bytes[1] == 254);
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
