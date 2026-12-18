package com.swiftshare.android

import java.net.Inet4Address
import java.net.InetAddress
import java.net.NetworkInterface

internal data class WifiIpv4AddressCandidate(
    val interfaceName: String,
    val address: ByteArray,
    val prefixLength: Int,
    val isWifi: Boolean
)

/**
 * Selects one unambiguous IPv4 address from a real Wi-Fi interface.
 *
 * The selector deliberately does not prefer hard-coded private subnets or
 * guess between multiple adapters. When a peer address is known, the local
 * address must share its subnet.
 */
internal object WifiNetworkAddressSelector {
    fun findLocalWifiIpv4Address(targetHost: String? = null): String? {
        return try {
            val target = targetHost?.let {
                (InetAddress.getByName(it) as? Inet4Address)?.address
            }
            if (targetHost != null && target == null) return null

            val interfaces = NetworkInterface.getNetworkInterfaces() ?: return null
            val candidates = mutableListOf<WifiIpv4AddressCandidate>()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual ||
                    !isWifiInterface(network.name)) continue

                for (entry in network.interfaceAddresses) {
                    val address = entry.address as? Inet4Address ?: continue
                    val bytes = address.address
                    val prefix = entry.networkPrefixLength.toInt()
                    if (!isUsableIpv4(bytes) || prefix !in 1..30) continue
                    candidates += WifiIpv4AddressCandidate(
                        network.name,
                        bytes,
                        prefix,
                        isWifi = true
                    )
                }
            }
            selectAddress(candidates, target)
        } catch (_: Exception) {
            null
        }
    }

    /**
     * Returns an address only when the candidates identify exactly one
     * Wi-Fi interface and exactly one usable IPv4 address on that interface.
     */
    internal fun selectAddress(
        candidates: Iterable<WifiIpv4AddressCandidate>,
        targetAddress: ByteArray? = null
    ): String? {
        if (targetAddress != null && targetAddress.size != 4) return null
        val matching = candidates.filter { candidate ->
            candidate.isWifi &&
                candidate.address.size == 4 &&
                candidate.prefixLength in 1..30 &&
                isUsableIpv4(candidate.address) &&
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

    internal fun calculateBroadcastAddress(
        local: ByteArray,
        prefixLength: Int
    ): ByteArray? {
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

    internal fun isWifiInterface(name: String): Boolean {
        val normalized = name.lowercase()
        return normalized.startsWith("wlan") ||
            normalized.startsWith("swlan") ||
            normalized.startsWith("ap") ||
            normalized.startsWith("softap") ||
            normalized.startsWith("tether") ||
            normalized.startsWith("wifi")
    }

    private fun isUsableIpv4(bytes: ByteArray): Boolean {
        if (bytes.size != 4) return false
        val first = bytes[0].toInt() and 0xff
        val second = bytes[1].toInt() and 0xff
        return first != 0 && first != 127 && first < 224 &&
            !(first == 169 && second == 254)
    }
}

/**
 * A LocalOnlyHotspot reservation does not guarantee that the app can resolve
 * a usable local IPv4 interface or start both receive sockets. Do not wait
 * forever for that reservation: offer the system hotspot settings as fallback.
 */
internal object WifiGroupSetupFallbackPolicy {
    fun shouldOpenManualHotspotFallback(
        groupCreationPending: Boolean,
        fallbackAlreadyAttempted: Boolean,
        receiveServicesReady: Boolean
    ): Boolean = groupCreationPending && !fallbackAlreadyAttempted && !receiveServicesReady
}
