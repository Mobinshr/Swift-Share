package com.swiftshare.android

import android.content.Context
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.InputStream
import java.io.OutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.nio.ByteBuffer
import java.nio.charset.CodingErrorAction
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.SocketTimeoutException
import java.net.Socket
import java.net.Inet4Address
import kotlinx.coroutines.CancellationException
import java.nio.charset.StandardCharsets
import java.util.Base64

internal data class WifiPeer(
    val name: String,
    val host: String,
    val port: Int,
    val deviceId: String = "",
    val pairingSecret: ByteArray? = null
)

internal data class WifiPeerIdentity(val deviceId: String, val name: String, val pairingRequest: Boolean = false)

internal object WifiTransport {
    const val TCP_PORT = 43821
    const val DISCOVERY_PORT = 43820
    const val COMMAND_PAIR = 1
    const val COMMAND_PAIR_ACCEPTED = 2
    const val COMMAND_TRANSFER = 3
    const val COMMAND_PING = 4
    const val COMMAND_PONG = 5
    const val COMMAND_CHAT_MESSAGE = 6
    const val ACK_CHAT_MESSAGE = 7
    const val COMMAND_DISCONNECT = 8
    const val ACK_DISCONNECT = 9
    const val MAX_CHAT_MESSAGE_BYTES = 8192
    private const val REQUEST = "SWIFT-SHARE-DISCOVER/2"
    private const val RESPONSE_PREFIX = "SWIFT-SHARE-DEVICE/2"
    private const val INVITATION_PREFIX = "SWIFT-SHARE-CONNECT/2"
    private const val IDENTITY_PREFIX = "SWIFT-SHARE-PEER/1"
    private const val PAIRING_IDENTITY_PREFIX = "SWIFT-SHARE-PEER/2"

    fun isDiscoveryRequest(bytes: ByteArray, length: Int): Boolean =
        String(bytes, 0, length, StandardCharsets.UTF_8) == REQUEST

    fun createDiscoveryResponse(deviceName: String, deviceId: String): ByteArray {
        require(isValidDeviceId(deviceId))
        val safeName = encode(deviceName.take(80).ifBlank { "Swift Share" })
        return "$RESPONSE_PREFIX|$TCP_PORT|$deviceId|$safeName".toByteArray(StandardCharsets.UTF_8)
    }

    fun createConnectionInvitation(
        deviceName: String,
        deviceId: String,
        host: String,
        pairingSecret: ByteArray
    ): String {
        require(isValidDeviceId(deviceId))
        require(pairingSecret.size == 32)
        require(isUsableIpv4Address(host))
        val name = encode(deviceName.take(80).ifBlank { "Swift Share" })
        val secret = Base64.getUrlEncoder().withoutPadding().encodeToString(pairingSecret)
        return "$INVITATION_PREFIX|$TCP_PORT|$name|$host|$deviceId|$secret"
    }

    fun parseConnectionInvitation(payload: String): WifiPeer? {
        val fields = payload.trim().split('|')
        if (fields.size != 6 || fields[0] != INVITATION_PREFIX) return null
        val port = fields[1].toIntOrNull()?.takeIf { it == TCP_PORT } ?: return null
        val host = fields[3].trim()
        val deviceId = fields[4]
        if (!isUsableIpv4Address(host) || !isValidDeviceId(deviceId)) return null
        return try {
            val name = decode(fields[2]).take(80).ifBlank { "Swift Share" }
            val secret = Base64.getUrlDecoder().decode(fields[5])
            if (secret.size != 32) return null
            WifiPeer(name, host, port, deviceId, secret)
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    fun writePeerIdentity(
        output: OutputStream,
        deviceId: String,
        deviceName: String,
        pairingRequest: Boolean = false
    ) {
        require(isValidDeviceId(deviceId))
        val prefix = if (pairingRequest) PAIRING_IDENTITY_PREFIX else IDENTITY_PREFIX
        val pairingMode = if (pairingRequest) "|PAIR" else ""
        val line = "$prefix|$deviceId|${encode(deviceName.take(80).ifBlank { "Android" })}$pairingMode\n"
            .toByteArray(StandardCharsets.UTF_8)
        require(line.size <= 512)
        output.write(line)
        output.flush()
    }

    fun readPeerIdentity(input: InputStream): WifiPeerIdentity {
        val line = StringBuilder()
        while (line.length <= 512) {
            val value = input.read()
            if (value < 0) throw java.io.EOFException("هویت دستگاه مقابل کامل دریافت نشد.")
            if (value == 10) break
            if (value != 13) line.append(value.toChar())
        }
        if (line.length > 512) throw SecurityException("اطلاعات هویت دستگاه بیش از حد بزرگ است.")
        val fields = line.toString().split('|')
        val pairingRequest = when {
            fields.size == 3 && fields[0] == IDENTITY_PREFIX -> false
            fields.size == 4 && fields[0] == PAIRING_IDENTITY_PREFIX && fields[3] == "PAIR" -> true
            else -> throw SecurityException("شناسه یا حالت درخواست دستگاه مقابل معتبر نیست.")
        }
        if (!isValidDeviceId(fields[1])) {
            throw SecurityException("شناسه دستگاه مقابل معتبر نیست.")
        }
        val name = try { decode(fields[2]).take(80).ifBlank { "Swift Share" } }
        catch (_: IllegalArgumentException) { throw SecurityException("نام دستگاه مقابل معتبر نیست.") }
        return WifiPeerIdentity(fields[1], name, pairingRequest)
    }


    fun writeChatMessage(output: OutputStream, message: String) {
        val payload = message.trim().toByteArray(StandardCharsets.UTF_8)
        require(payload.isNotEmpty() && payload.size <= MAX_CHAT_MESSAGE_BYTES) {
            "پیام خالی یا بیش از حد بزرگ است."
        }
        require(!message.contains('\u0000')) { "پیام شامل نویسهٔ نامعتبر است." }
        val data = DataOutputStream(output)
        data.writeByte(COMMAND_CHAT_MESSAGE)
        data.writeInt(payload.size)
        data.write(payload)
        data.flush()
    }

    fun readChatMessage(input: InputStream): String {
        val data = DataInputStream(input)
        val length = data.readInt()
        if (length !in 1..MAX_CHAT_MESSAGE_BYTES) {
            throw SecurityException("اندازهٔ پیام گفت‌وگو معتبر نیست.")
        }
        val payload = ByteArray(length)
        data.readFully(payload)
        val message = try {
            StandardCharsets.UTF_8.newDecoder()
                .onMalformedInput(CodingErrorAction.REPORT)
                .onUnmappableCharacter(CodingErrorAction.REPORT)
                .decode(ByteBuffer.wrap(payload))
                .toString()
        } catch (_: java.nio.charset.CharacterCodingException) {
            throw SecurityException("متن پیام UTF-8 معتبر نیست.")
        }
        if (message.isBlank() || message.contains('\u0000')) {
            throw SecurityException("متن پیام خالی یا نامعتبر است.")
        }
        return message
    }

    fun writeChatMessageAcknowledgement(output: OutputStream) {
        output.write(ACK_CHAT_MESSAGE)
        output.flush()
    }

    fun readChatMessageAcknowledgement(input: InputStream): Boolean =
        input.read() == ACK_CHAT_MESSAGE

    fun writeDisconnectRequest(output: OutputStream) {
        output.write(COMMAND_DISCONNECT)
        output.flush()
    }

    fun writeDisconnectAcknowledgement(output: OutputStream) {
        output.write(ACK_DISCONNECT)
        output.flush()
    }

    fun readDisconnectAcknowledgement(input: InputStream): Boolean =
        input.read() == ACK_DISCONNECT

    fun writePingResponse(output: OutputStream, deviceId: String) {
        require(isValidDeviceId(deviceId))
        output.write(COMMAND_PONG)
        output.write(deviceId.toByteArray(StandardCharsets.US_ASCII))
        output.flush()
    }

    fun readPingResponse(input: InputStream, expectedDeviceId: String): Boolean {
        require(isValidDeviceId(expectedDeviceId))
        if (input.read() != COMMAND_PONG) return false
        val response = ByteArray(32)
        var offset = 0
        while (offset < response.size) {
            val count = input.read(response, offset, response.size - offset)
            if (count < 0) return false
            if (count == 0) continue
            offset += count
        }
        return String(response, StandardCharsets.US_ASCII) == expectedDeviceId
    }

    /**
     * Tests a previously paired peer through the currently selected Wi-Fi
     * interface. This is a narrow TCP fallback for blocked UDP discovery;
     * it never scans another adapter or probes a peer on another subnet.
     */
    suspend fun probePairedPeer(
        bindAddress: String,
        peer: WifiPeer,
        localDeviceId: String,
        localDeviceName: String,
        context: Context?,
        timeoutMillis: Int = 1_500
    ): Boolean = withContext(Dispatchers.IO) {
        var socket: Socket? = null
        try {
            if (!isValidDeviceId(peer.deviceId) || peer.pairingSecret?.size != 32 ||
                peer.port != TCP_PORT || !isUsableIpv4Address(peer.host))
                return@withContext false

            val localAddress = InetAddress.getByName(bindAddress) as? Inet4Address
                ?: return@withContext false
            val peerAddress = InetAddress.getByName(peer.host) as? Inet4Address
                ?: return@withContext false
            val network = NetworkInterface.getByInetAddress(localAddress)
                ?: return@withContext false
            val platformWifiNames = WifiNetworkAddressSelector.platformWifiInterfaceNames(context)
            if (!network.isUp || network.isLoopback || network.isVirtual ||
                !WifiNetworkAddressSelector.isWifiInterface(network.name, platformWifiNames))
                return@withContext false

            val interfaceAddress = network.interfaceAddresses.singleOrNull {
                it.address == localAddress
            } ?: return@withContext false
            val prefixLength = interfaceAddress.networkPrefixLength.toInt()
            if (!WifiNetworkAddressSelector.isSameIpv4Subnet(
                    localAddress.address, peerAddress.address, prefixLength))
                return@withContext false

            socket = Socket().apply {
                keepAlive = true
                tcpNoDelay = true
                bind(InetSocketAddress(localAddress, 0))
                connect(InetSocketAddress(peerAddress, peer.port), timeoutMillis)
                soTimeout = timeoutMillis
            }
            WifiPlainSession.open(requireNotNull(socket)).use { session ->
                writePeerIdentity(session.output, localDeviceId, localDeviceName)
                session.output.write(COMMAND_PING)
                session.output.flush()
                readPingResponse(session.input, peer.deviceId)
            }
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: Exception) {
            false
        } finally {
            try { socket?.close() } catch (_: Exception) { }
        }
    }

    private fun isValidDeviceId(value: String): Boolean =
        value.length == 32 && value.all { it in '0'..'9' || it in 'a'..'f' }

    private fun encode(value: String): String =
        Base64.getUrlEncoder().withoutPadding().encodeToString(value.toByteArray(StandardCharsets.UTF_8))

    private fun decode(value: String): String =
        String(Base64.getUrlDecoder().decode(value), StandardCharsets.UTF_8)

    private fun isUsableIpv4Address(value: String): Boolean {
        val octets = value.split('.')
        if (octets.size != 4) return false
        val numbers = octets.map { part ->
            if (part.isEmpty() || (part.length > 1 && part.startsWith('0'))) return false
            part.toIntOrNull()?.takeIf { it in 0..255 } ?: return false
        }
        return numbers[0] != 0 && numbers[0] != 127 && numbers[0] < 224 &&
            !(numbers[0] == 169 && numbers[1] == 254)
    }

    fun parseResponse(bytes: ByteArray, length: Int, host: String): WifiPeer? {
        val fields = String(bytes, 0, length, StandardCharsets.UTF_8).split('|')
        if (fields.size != 4 || fields[0] != RESPONSE_PREFIX) return null
        val port = fields[1].toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        if (!isValidDeviceId(fields[2]) || !isUsableIpv4Address(host)) return null
        return try {
            val name = decode(fields[3]).take(80).ifBlank { "Swift Share" }
            WifiPeer(name, host, port, fields[2])
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    suspend fun discover(
        bindAddress: String,
        timeoutMillis: Long = 3_000L,
        context: Context? = null
    ): List<WifiPeer> = withContext(Dispatchers.IO) {
        val localAddress = InetAddress.getByName(bindAddress) as? java.net.Inet4Address
            ?: throw IllegalArgumentException("A local Wi-Fi IPv4 address is required.")
        val network = NetworkInterface.getByInetAddress(localAddress)
            ?: throw IllegalStateException("The selected Wi-Fi interface is no longer available.")
        val platformWifiNames = WifiNetworkAddressSelector.platformWifiInterfaceNames(context)
        if (!network.isUp || !WifiNetworkAddressSelector.isWifiInterface(network.name, platformWifiNames)) {
            throw IllegalStateException("The selected address is not on an active Wi-Fi interface.")
        }
        val interfaceAddress = network.interfaceAddresses.singleOrNull {
            it.address == localAddress
        } ?: throw IllegalStateException("The selected IPv4 address is ambiguous on its interface.")
        val broadcastBytes = WifiNetworkAddressSelector.calculateBroadcastAddress(
            localAddress.address,
            interfaceAddress.networkPrefixLength.toInt()
        ) ?: throw IllegalStateException("The selected Wi-Fi subnet has no usable broadcast address.")
        val broadcast = InetAddress.getByAddress(broadcastBytes)

        val found = linkedMapOf<String, WifiPeer>()
        val request = REQUEST.toByteArray(StandardCharsets.UTF_8)
        DatagramSocket(null).use { socket ->
            // Bind the discovery sender to the same Wi-Fi interface as the
            // receiver. Never use global broadcast or enumerate other adapters.
            socket.reuseAddress = false
            socket.bind(InetSocketAddress(localAddress, 0))
            socket.broadcast = true
            socket.soTimeout = 250
            val deadline = System.currentTimeMillis() + timeoutMillis
            var lastBroadcast = 0L
            val buffer = ByteArray(1500)
            while (System.currentTimeMillis() < deadline) {
                val now = System.currentTimeMillis()
                if (now - lastBroadcast >= 650L) {
                    try {
                        socket.send(DatagramPacket(request, request.size, broadcast, DISCOVERY_PORT))
                    } catch (_: Exception) {
                        // Continue the bounded discovery window; a later retry may succeed.
                    }
                    lastBroadcast = now
                }
                try {
                    val packet = DatagramPacket(buffer, buffer.size)
                    socket.receive(packet)
                    val peer = parseResponse(packet.data, packet.length, packet.address.hostAddress ?: continue)
                    if (peer != null) found[peer.deviceId] = peer
                } catch (_: SocketTimeoutException) {
                    // Continue broadcasting until the discovery window closes.
                }
            }
        }
        found.values.sortedBy { it.name.lowercase() }
    }
}
