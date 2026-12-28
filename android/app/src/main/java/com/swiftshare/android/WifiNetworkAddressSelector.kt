package com.swiftshare.android

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import java.net.Inet4Address
import java.net.InetAddress
import java.net.NetworkInterface

internal data class WifiIpv4AddressCandidate(
    val interfaceName: String,
    val address: ByteArray,
    val prefixLength: Int,
    val isWifi: Boolean
)

internal object WifiNetworkAddressSelector {
    internal fun findAnyLocalWifiIpv4Address(context: Context? = null): String? {
        return try {
            selectAnyAddress(collectCandidates(context))
        } catch (_: Exception) {
            null
        }
    }

    fun findLocalWifiIpv4Address(targetHost: String? = null, context: Context? = null): String? {
        return try {
            val target = targetHost?.let {
                (InetAddress.getByName(it) as? Inet4Address)?.address
            }
            if (targetHost != null && target == null) return null
            selectAddress(collectCandidates(context), target)
        } catch (_: Exception) {
            null
        }
    }

    /**
     * Checks whether the exact address currently used by our listener still
     * belongs to a Wi-Fi interface. This is intentionally less strict than
     * choosing a new address: extra Wi-Fi interfaces must not invalidate a
     * healthy, already-bound hotspot listener.
     */
    internal fun isLocalWifiAddressAvailable(address: String, context: Context? = null): Boolean {
        return try {
            val target = (InetAddress.getByName(address) as? Inet4Address)?.address ?: return false
            containsWifiAddress(collectCandidates(context), target)
        } catch (_: Exception) {
            false
        }
    }

    /**
     * Accept a TCP peer only when its source belongs to at least one currently
     * assigned, live Wi-Fi IPv4 subnet. This deliberately checks every Wi-Fi
     * interface, not cellular, Ethernet, VPN, loopback, or virtual adapters.
     */
    internal fun isOnAnyWifiSubnet(
        remoteAddress: InetAddress,
        context: Context? = null
    ): Boolean {
        return try {
            val remote = remoteAddress as? Inet4Address ?: return false
            isOnAnyWifiSubnet(collectCandidates(context), remote.address)
        } catch (_: Exception) {
            false
        }
    }

    internal fun isAcceptedWifiPeer(
        remoteAddress: InetAddress,
        localAddress: InetAddress,
        context: Context? = null
    ): Boolean {
        return try {
            val remote = remoteAddress as? Inet4Address ?: return false
            val local = localAddress as? Inet4Address ?: return false
            isAcceptedWifiPeer(collectCandidates(context), remote.address, local.address)
        } catch (_: Exception) {
            false
        }
    }

    internal fun isAcceptedWifiPeer(
        candidates: Iterable<WifiIpv4AddressCandidate>,
        remoteAddress: ByteArray,
        localAddress: ByteArray
    ): Boolean {
        if (remoteAddress.size != 4 || localAddress.size != 4 ||
            !isUsableIpv4(remoteAddress) || !isUsableIpv4(localAddress)
        ) return false

        return candidates.any { candidate ->
            candidate.isWifi &&
                candidate.address.size == 4 &&
                candidate.prefixLength in 1..30 &&
                isUsableIpv4(candidate.address) &&
                candidate.address.contentEquals(localAddress) &&
                isSameIpv4Subnet(candidate.address, remoteAddress, candidate.prefixLength)
        }
    }

    internal fun isOnAnyWifiSubnet(
        candidates: Iterable<WifiIpv4AddressCandidate>,
        remoteAddress: ByteArray
    ): Boolean {
        if (remoteAddress.size != 4 || !isUsableIpv4(remoteAddress)) return false
        return candidates.any { candidate ->
            candidate.isWifi &&
                candidate.address.size == 4 &&
                candidate.prefixLength in 1..30 &&
                isUsableIpv4(candidate.address) &&
                isSameIpv4Subnet(candidate.address, remoteAddress, candidate.prefixLength)
        }
    }

    /**
     * Accept discovery requests only when their source belongs to the exact
     * Wi-Fi subnet on which the TCP/UDP services were started.
     */
    internal fun isOnSameWifiSubnet(
        localAddress: String,
        remoteAddress: InetAddress,
        context: Context? = null
    ): Boolean {
        return try {
            val local = InetAddress.getByName(localAddress) as? Inet4Address ?: return false
            val remote = remoteAddress as? Inet4Address ?: return false
            if (!isUsableIpv4(local.address) || !isUsableIpv4(remote.address)) return false

            val network = NetworkInterface.getByInetAddress(local) ?: return false
            if (!network.isUp || network.isLoopback || network.isVirtual ||
                !isWifiInterface(network.name, platformWifiInterfaceNames(context))
            ) return false

            val entry = network.interfaceAddresses.firstOrNull { it.address == local } ?: return false
            isSameIpv4Subnet(local.address, remote.address, entry.networkPrefixLength.toInt())
        } catch (_: Exception) {
            false
        }
    }

    internal fun containsWifiAddress(
        candidates: Iterable<WifiIpv4AddressCandidate>,
        address: ByteArray
    ): Boolean {
        if (address.size != 4) return false
        return candidates.any { candidate ->
            candidate.isWifi && candidate.address.contentEquals(address) &&
                candidate.prefixLength in 1..30 && isUsableIpv4(candidate.address)
        }
    }

    private fun collectCandidates(context: Context?): List<WifiIpv4AddressCandidate> {
        val platformWifiNames = platformWifiInterfaceNames(context)
        val interfaces = NetworkInterface.getNetworkInterfaces() ?: return emptyList()
        val candidates = mutableListOf<WifiIpv4AddressCandidate>()
        while (interfaces.hasMoreElements()) {
            val network = interfaces.nextElement()
            if (!network.isUp || network.isLoopback || network.isVirtual ||
                !isWifiInterface(network.name, platformWifiNames)) continue

            for (entry in network.interfaceAddresses) {
                val address = entry.address as? Inet4Address ?: continue
                val bytes = address.address
                val prefix = entry.networkPrefixLength.toInt()
                if (!isUsableIpv4(bytes) || prefix !in 1..30) continue
                candidates += WifiIpv4AddressCandidate(network.name, bytes, prefix, isWifi = true)
            }
        }
        return candidates
    }

    /**
     * Android exposes active Wi-Fi interface names through ConnectivityManager
     * on many devices. Some OEM SoftAP implementations do not publish their
     * local-only hotspot as a Network, so the conservative name fallback remains.
     */
    internal fun platformWifiInterfaceNames(context: Context?): Set<String> {
        if (context == null) return emptySet()
        return try {
            val manager = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
                ?: return emptySet()
            manager.allNetworks.mapNotNull { network ->
                val capabilities = manager.getNetworkCapabilities(network)
                if (capabilities?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) == true) {
                    manager.getLinkProperties(network)?.interfaceName
                } else null
            }.filter { it.isNotBlank() }.toSet()
        } catch (_: Exception) {
            emptySet()
        }
    }

    /** Privacy-safe summary: interface names and counts only; never records IP values. */
    internal fun describeInterfaces(context: Context?): String {
        return try {
            val platformNames = platformWifiInterfaceNames(context)
            val interfaces = NetworkInterface.getNetworkInterfaces()
                ?: return "No network interfaces were reported."
            val descriptions = mutableListOf<String>()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual) continue
                val ipv4Count = network.interfaceAddresses.count { it.address is Inet4Address }
                if (ipv4Count == 0) continue
                val recognized = isWifiInterface(network.name, platformNames)
                descriptions += "${network.name}(wifi=$recognized,ipv4=$ipv4Count)"
            }
            "Network interfaces: " + descriptions.take(12).joinToString(", ").ifBlank { "none" } +
                "; platform Wi-Fi interfaces=" + platformNames.size + "."
        } catch (_: Exception) {
            "Network interface diagnostics unavailable."
        }
    }

    internal fun selectAnyAddress(
        candidates: Iterable<WifiIpv4AddressCandidate>
    ): String? {
        return candidates.asSequence()
            .filter { candidate ->
                candidate.isWifi && candidate.address.size == 4 &&
                    candidate.prefixLength in 1..30 && isUsableIpv4(candidate.address)
            }
            .sortedWith(
                compareBy<WifiIpv4AddressCandidate>(
                    { wifiInterfacePriority(it.interfaceName) },
                    { it.interfaceName },
                    { it.address.joinToString(".") { byte -> (byte.toInt() and 0xff).toString() } }
                )
            )
            .firstOrNull()
            ?.address
            ?.joinToString(".") { byte -> (byte.toInt() and 0xff).toString() }
    }

    private fun wifiInterfacePriority(name: String): Int {
        val normalized = name.lowercase()
        return when {
            normalized.startsWith("swlan") ||
                normalized.startsWith("softap") ||
                normalized.startsWith("tether") ||
                normalized.startsWith("ap") -> 0
            normalized.startsWith("wlan") -> 1
            else -> 2
        }
    }

    internal fun selectAddress(
        candidates: Iterable<WifiIpv4AddressCandidate>,
        targetAddress: ByteArray? = null
    ): String? {
        if (targetAddress != null && targetAddress.size != 4) return null
        val matching = candidates.filter { candidate ->
            candidate.isWifi && candidate.address.size == 4 &&
                candidate.prefixLength in 1..30 && isUsableIpv4(candidate.address) &&
                (targetAddress == null ||
                    isSameIpv4Subnet(candidate.address, targetAddress, candidate.prefixLength))
        }
        val interfaces = matching.groupBy { it.interfaceName }
        if (interfaces.size != 1) return null
        val addresses = interfaces.values.single()
            .map { it.address.joinToString(".") { byte -> (byte.toInt() and 0xff).toString() } }
            .distinct()
        return addresses.singleOrNull()
    }

    internal fun calculateBroadcastAddress(local: ByteArray, prefixLength: Int): ByteArray? {
        if (local.size != 4 || prefixLength !in 1..30 || !isUsableIpv4(local)) return null
        val mask = ByteArray(4)
        var remaining = prefixLength
        for (index in 0 until 4) {
            val bits = remaining.coerceIn(0, 8)
            mask[index] = if (bits == 0) 0 else ((0xff shl (8 - bits)) and 0xff).toByte()
            remaining -= 8
        }
        return ByteArray(4) { index ->
            val hostMask = mask[index].toInt().inv() and 0xff
            ((local[index].toInt() and 0xff) or hostMask).toByte()
        }
    }

    internal fun isSameIpv4Subnet(local: ByteArray, remote: ByteArray, prefixLength: Int): Boolean {
        if (local.size != 4 || remote.size != 4 || prefixLength !in 1..30) return false
        var remaining = prefixLength
        for (index in 0 until 4) {
            val bits = remaining.coerceIn(0, 8)
            val mask = if (bits == 0) 0 else (0xff shl (8 - bits)) and 0xff
            if (((local[index].toInt() and 0xff) and mask) !=
                ((remote[index].toInt() and 0xff) and mask)
            ) return false
            remaining -= 8
        }
        return true
    }

    internal fun isWifiInterface(name: String, platformWifiInterfaceNames: Set<String> = emptySet()): Boolean {
        if (name in platformWifiInterfaceNames) return true
        val normalized = name.lowercase()
        return normalized.startsWith("wlan") || normalized.startsWith("swlan") ||
            normalized.startsWith("ap") || normalized.startsWith("softap") ||
            normalized.startsWith("tether") || normalized.startsWith("wifi") ||
            normalized.startsWith("p2p")
    }

    internal fun isUsableIpv4(bytes: ByteArray): Boolean {
        if (bytes.size != 4) return false
        val first = bytes[0].toInt() and 0xff
        val second = bytes[1].toInt() and 0xff
        return first != 0 && first != 127 && first < 224 && !(first == 169 && second == 254)
    }
}

internal object WifiGroupSetupFallbackPolicy {
    fun shouldOpenManualHotspotFallback(
        groupCreationPending: Boolean,
        fallbackAlreadyAttempted: Boolean,
        receiveServicesReady: Boolean
    ): Boolean = groupCreationPending && !fallbackAlreadyAttempted && !receiveServicesReady
}
