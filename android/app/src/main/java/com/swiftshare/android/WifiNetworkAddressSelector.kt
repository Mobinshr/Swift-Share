package com.swiftshare.android

import java.net.NetworkInterface

/**
 * Selects a usable local IPv4 address for the direct phone-hotspot transport.
 * Keeping this network-interface logic outside the Activity makes it easier to
 * test independently and prevents UI code from owning address-selection rules.
 */
internal object WifiNetworkAddressSelector {
    fun findLocalWifiIpv4Address(targetHost: String? = null): String? {
        return try {
            val target = targetHost?.let {
                java.net.InetAddress.getByName(it) as? java.net.Inet4Address
            }
            val interfaces = java.net.NetworkInterface.getNetworkInterfaces() ?: return null
            val addresses = mutableListOf<Triple<Int, String, Boolean>>()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual) continue
                val preferredInterface = network.name.contains("wlan", ignoreCase = true) ||
                    network.name.contains("ap", ignoreCase = true) ||
                    network.name.contains("softap", ignoreCase = true) ||
                    network.name.contains("tether", ignoreCase = true)
                for (interfaceAddress in network.interfaceAddresses) {
                    val address = interfaceAddress.address as? java.net.Inet4Address ?: continue
                    if (address.isLoopbackAddress || address.isLinkLocalAddress ||
                        address.isMulticastAddress) continue
                    val host = address.hostAddress ?: continue
                    val prefix = interfaceAddress.networkPrefixLength.toInt()
                    val matchesTargetSubnet = target != null &&
                        isSameIpv4Subnet(address.address, target.address, prefix)
                    val score = when {
                        matchesTargetSubnet -> 200
                        host == "192.168.49.1" -> 100
                        host.startsWith("192.168.") && preferredInterface -> 90
                        host.startsWith("192.168.") -> 80
                        preferredInterface -> 50
                        else -> 10
                    }
                    addresses += Triple(score, host, matchesTargetSubnet)
                }
            }
            // When joining a QR invitation, never bind to an unrelated interface
            // (for example cellular or a second Wi-Fi network). Let Android choose
            // the route if no local interface shares the target's subnet.
            if (target != null) {
                addresses.filter { it.third }.maxByOrNull { it.first }?.second
            } else {
                addresses.maxByOrNull { it.first }?.second
            }
        } catch (_: Exception) {
            null
        }
    }

    internal fun isSameIpv4Subnet(local: ByteArray, remote: ByteArray, prefixLength: Int): Boolean {
        if (local.size != 4 || remote.size != 4 || prefixLength !in 1..32) return false
        var remaining = prefixLength
        for (index in 0 until 4) {
            val bits = remaining.coerceIn(0, 8)
            val mask = if (bits == 0) 0 else (0xff shl (8 - bits)) and 0xff
            if ((local[index].toInt() and 0xff and mask) !=
                (remote[index].toInt() and 0xff and mask)
            ) return false
            remaining -= 8
        }
        return true
    }
}
