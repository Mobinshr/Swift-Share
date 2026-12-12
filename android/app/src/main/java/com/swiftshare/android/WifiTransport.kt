package com.swiftshare.android

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.NetworkInterface
import java.net.SocketTimeoutException
import java.nio.charset.StandardCharsets
import java.util.Base64

internal data class WifiPeer(
    val name: String,
    val host: String,
    val port: Int
)

internal object WifiTransport {
    const val TCP_PORT = 43821
    const val DISCOVERY_PORT = 43820
    private const val REQUEST = "SWIFT-SHARE-DISCOVER/1"
    private const val RESPONSE_PREFIX = "SWIFT-SHARE-DEVICE/1"

    fun isDiscoveryRequest(bytes: ByteArray, length: Int): Boolean =
        String(bytes, 0, length, StandardCharsets.UTF_8) == REQUEST

    fun createDiscoveryResponse(deviceName: String): ByteArray {
        val safeName = Base64.getUrlEncoder().withoutPadding()
            .encodeToString(deviceName.toByteArray(StandardCharsets.UTF_8))
        return "$RESPONSE_PREFIX|$TCP_PORT|$safeName".toByteArray(StandardCharsets.UTF_8)
    }

    fun parseConnectionInvitation(payload: String): WifiPeer? {
        val fields = payload.trim().split('|')
        if (fields.size != 4 || fields[0] != "SWIFT-SHARE-CONNECT/1") return null
        val port = fields[1].toIntOrNull()?.takeIf { it == TCP_PORT } ?: return null
        val host = fields[3].trim()
        if (!isUsableIpv4Address(host)) return null
        return try {
            val name = String(Base64.getUrlDecoder().decode(fields[2]), StandardCharsets.UTF_8)
                .take(80).ifBlank { "Swift Share" }
            WifiPeer(name, host, port)
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    private fun isUsableIpv4Address(value: String): Boolean {
        val octets = value.split('.')
        if (octets.size != 4) return false
        val numbers = octets.map { part ->
            if (part.isEmpty() || (part.length > 1 && part.startsWith('0'))) return false
            part.toIntOrNull()?.takeIf { it in 0..255 } ?: return false
        }
        return numbers[0] != 0 && numbers[0] != 127 && numbers[0] < 224
    }

    fun parseResponse(bytes: ByteArray, length: Int, host: String): WifiPeer? {
        val fields = String(bytes, 0, length, StandardCharsets.UTF_8).split('|')
        if (fields.size != 3 || fields[0] != RESPONSE_PREFIX) return null
        val port = fields[1].toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        return try {
            val name = String(Base64.getUrlDecoder().decode(fields[2]), StandardCharsets.UTF_8)
                .take(80).ifBlank { "Swift Share" }
            WifiPeer(name, host, port)
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    suspend fun discover(timeoutMillis: Long = 3_000L): List<WifiPeer> = withContext(Dispatchers.IO) {
        val broadcasts = linkedSetOf<InetAddress>()
        try {
            val interfaces = NetworkInterface.getNetworkInterfaces()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback) continue
                for (entry in network.interfaceAddresses) {
                    entry.broadcast?.let { broadcasts.add(it) }
                }
            }
        } catch (_: Exception) { }
        broadcasts.add(InetAddress.getByName("255.255.255.255"))

        val found = linkedMapOf<String, WifiPeer>()
        val request = REQUEST.toByteArray(StandardCharsets.UTF_8)
        DatagramSocket().use { socket ->
            socket.broadcast = true
            socket.soTimeout = 250
            val deadline = System.currentTimeMillis() + timeoutMillis
            var lastBroadcast = 0L
            val buffer = ByteArray(1500)
            while (System.currentTimeMillis() < deadline) {
                val now = System.currentTimeMillis()
                if (now - lastBroadcast >= 650L) {
                    for (address in broadcasts) {
                        try {
                            socket.send(DatagramPacket(
                                request, request.size, address, DISCOVERY_PORT
                            ))
                        } catch (_: Exception) { }
                    }
                    lastBroadcast = now
                }
                try {
                    val packet = DatagramPacket(buffer, buffer.size)
                    socket.receive(packet)
                    val peer = parseResponse(
                        packet.data, packet.length, packet.address.hostAddress ?: continue
                    )
                    if (peer != null) found[peer.host] = peer
                } catch (_: SocketTimeoutException) {
                    // Continue broadcasting until the discovery window closes.
                }
            }
        }
        found.values.sortedBy { it.name.lowercase() }
    }
}
