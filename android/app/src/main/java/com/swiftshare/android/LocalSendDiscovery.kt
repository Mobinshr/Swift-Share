package com.swiftshare.android

import android.content.Context
import android.net.wifi.WifiManager
import kotlinx.coroutines.*
import java.io.IOException
import java.net.*
import java.nio.charset.StandardCharsets
import java.util.concurrent.ConcurrentHashMap
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.HostnameVerifier

internal data class LocalSendDiscoveredDevice(
    val name: String, val host: String, val port: Int, val protocol: String,
    val fingerprint: String, val version: String, val deviceModel: String?,
    val deviceType: String?, val download: Boolean
) {
    fun asWifiPeer() = WifiPeer(name, host, port, "localsend:" + fingerprint, null)
}

/** LocalSend v2.2 multicast with verified HTTP register probing and HTTPS pinning. */
internal class LocalSendDiscovery(
    context: Context,
    private val identity: LocalSendTlsIdentity,
    private val localInfo: LocalSendDeviceInfo,
    private val onDeviceDiscovered: (LocalSendDiscoveredDevice) -> Unit
) : AutoCloseable {
    private val appContext = context.applicationContext
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val probing = ConcurrentHashMap.newKeySet<String>()
    private val devices = ConcurrentHashMap<String, LocalSendDiscoveredDevice>()
    private val multicastLock = (appContext.getSystemService(Context.WIFI_SERVICE) as WifiManager)
        .createMulticastLock("SwiftShare.LocalSend.Discovery").apply { setReferenceCounted(false) }
    private val group = InetAddress.getByName(LocalSendProtocol.MULTICAST_ADDRESS)
    private val socket: MulticastSocket
    private val interfaces: List<NetworkInterface>
    private var receiver: Job? = null
    private var announcer: Job? = null
    @Volatile private var closed = false

    init {
        require(localInfo.port in 1..65535)
        socket = MulticastSocket(null).apply {
            reuseAddress = true
            bind(InetSocketAddress(LocalSendProtocol.MULTICAST_PORT))
            soTimeout = 1_000
            timeToLive = 1
            loopbackMode = false
        }
        interfaces = enumerateInterfaces()
        if (interfaces.isEmpty()) {
            socket.close()
            throw IOException("هیچ رابط شبکه‌ای برای شناسایی دستگاه‌های نزدیک پیدا نشد.")
        }
        multicastLock.acquire()
        var joined = 0
        interfaces.forEach { network ->
            try {
                socket.joinGroup(InetSocketAddress(group, LocalSendProtocol.MULTICAST_PORT), network)
                joined++
            } catch (error: Exception) {
                DiagnosticLogger.warning("LocalSend discovery", "Multicast join failed on " + network.name + ": " + error.message)
            }
        }
        if (joined == 0) {
            close()
            throw IOException("عضویت در گروه multicast روی هیچ رابط شبکه‌ای موفق نشد.")
        }
        DiagnosticLogger.info("LocalSend discovery", "Listening on LocalSend UDP multicast; interfaces=" + joined)
    }

    fun start() {
        check(!closed)
        if (receiver != null) return
        receiver = scope.launch { receiveLoop() }
        announcer = scope.launch { announceLoop() }
    }

    fun announceNow() {
        if (!closed) scope.launch { announceBurst() }
    }

    fun devices(): List<LocalSendDiscoveredDevice> = devices.values.sortedBy { it.name.lowercase() }

    private suspend fun receiveLoop() {
        val buffer = ByteArray(8192)
        while (scope.isActive && !closed) {
            try {
                val packet = DatagramPacket(buffer, buffer.size)
                socket.receive(packet)
                val json = String(packet.data, packet.offset, packet.length, StandardCharsets.UTF_8)
                val info = LocalSendDeviceInfo.parseAnnouncement(json) ?: continue
                if (info.fingerprint.equals(identity.fingerprint, true)) continue
                val host = packet.address.hostAddress ?: continue
                val key = info.fingerprint.lowercase() + "@" + host + ":" + info.port
                if (!probing.add(key)) continue
                scope.launch {
                    try { probeAndPublish(host, info) }
                    finally { probing.remove(key) }
                }
            } catch (_: SocketTimeoutException) {
                // Polling timeout allows cancellation.
            } catch (error: Exception) {
                if (!closed && scope.isActive) {
                    DiagnosticLogger.warning("LocalSend discovery", "Multicast receive failed: " + error.message)
                    delay(300)
                }
            }
        }
    }

    private suspend fun announceLoop() {
        while (scope.isActive && !closed) {
            announceBurst()
            delay(30_000)
        }
    }

    private suspend fun announceBurst() {
        val bytes = localInfo.toAnnouncementJson().toString().toByteArray(StandardCharsets.UTF_8)
        for (wait in longArrayOf(100, 500, 2_000)) {
            if (!scope.isActive || closed) return
            delay(wait)
            interfaces.forEach { network ->
                try {
                    socket.networkInterface = network
                    socket.send(DatagramPacket(bytes, bytes.size, group, LocalSendProtocol.MULTICAST_PORT))
                } catch (error: Exception) {
                    if (!closed) DiagnosticLogger.verbose(
                        "LocalSend discovery",
                        "Multicast announce failed on " + network.name + ": " + error.message
                    )
                }
            }
        }
    }

    private suspend fun probeAndPublish(host: String, announced: LocalSendDeviceInfo) {
        try {
            val result = withContext(Dispatchers.IO) { registerWithPeer(host, announced) } ?: return
            val previous = devices.put(result.fingerprint.lowercase(), result)
            if (previous != result) {
                withContext(Dispatchers.Main) { onDeviceDiscovered(result) }
                DiagnosticLogger.info("LocalSend discovery", "Verified peer " + result.name + " at " + host)
            }
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            DiagnosticLogger.verbose("LocalSend discovery", "Register probe failed: " + error.message)
        }
    }

    private fun registerWithPeer(host: String, announced: LocalSendDeviceInfo): LocalSendDiscoveredDevice? {
        val protocol = announced.protocol ?: return null
        val port = announced.port ?: return null
        val url = URL(protocol + "://" + host + ":" + port + LocalSendProtocol.REGISTER)
        val body = localInfo.toRegisterJson().toString().toByteArray(StandardCharsets.UTF_8)
        val connection = url.openConnection() as HttpURLConnection
        try {
            connection.connectTimeout = 1_200
            connection.readTimeout = 1_200
            connection.instanceFollowRedirects = false
            connection.requestMethod = "POST"
            connection.doOutput = true
            connection.setRequestProperty("Content-Type", "application/json")
            connection.setRequestProperty("Accept", "application/json")
            connection.setFixedLengthStreamingMode(body.size)
            if (connection is HttpsURLConnection) {
                connection.sslSocketFactory = identity.createClientSslContext(announced.fingerprint).socketFactory
                connection.hostnameVerifier = HostnameVerifier { _, _ -> true }
            }
            connection.outputStream.use { it.write(body) }
            if (connection.responseCode != 200) return null
            val response = connection.inputStream.bufferedReader(StandardCharsets.UTF_8).use { it.readText() }
            val remote = LocalSendDeviceInfo.parseRegisterResponse(response) ?: return null
            if (!remote.fingerprint.equals(announced.fingerprint, true)) return null
            if (connection is HttpsURLConnection) {
                val certificate = connection.serverCertificates.firstOrNull() as? java.security.cert.X509Certificate ?: return null
                val fingerprint = LocalSendTlsIdentity.certificateFingerprint(certificate)
                if (!fingerprint.equals(announced.fingerprint, true) ||
                    !remote.fingerprint.equals(fingerprint, true)) return null
            }
            return LocalSendDiscoveredDevice(
                remote.alias, host, port, protocol, remote.fingerprint, remote.version,
                remote.deviceModel ?: announced.deviceModel,
                remote.deviceType ?: announced.deviceType, remote.download
            )
        } finally {
            connection.disconnect()
        }
    }

    private fun enumerateInterfaces(): List<NetworkInterface> {
        val all = NetworkInterface.getNetworkInterfaces() ?: return emptyList()
        val result = mutableListOf<NetworkInterface>()
        while (all.hasMoreElements()) {
            val network = all.nextElement()
            if (!network.isUp || network.isLoopback || !network.supportsMulticast()) continue
            val hasIpv4 = network.interfaceAddresses.any {
                it.address is Inet4Address && !it.address.isLoopbackAddress && !it.address.isLinkLocalAddress
            }
            if (hasIpv4) result += network
        }
        return result
    }

    override fun close() {
        if (closed) return
        closed = true
        receiver?.cancel()
        announcer?.cancel()
        scope.cancel()
        try { socket.close() } catch (_: Exception) { }
        try { if (multicastLock.isHeld) multicastLock.release() } catch (_: Exception) { }
    }
}
