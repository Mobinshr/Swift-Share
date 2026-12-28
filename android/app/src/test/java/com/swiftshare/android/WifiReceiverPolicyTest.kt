package com.swiftshare.android

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class WifiReceiverPolicyTest {
    @Test
    fun acceptsSourcesFromAnyLiveWifiSubnet() {
        val candidates = listOf(
            WifiIpv4AddressCandidate(
                "wlan0", byteArrayOf(192.toByte(), 168.toByte(), 49, 1), 24, true
            ),
            WifiIpv4AddressCandidate(
                "swlan0", byteArrayOf(172.toByte(), 20, 10, 1), 24, true
            )
        )

        assertTrue(WifiNetworkAddressSelector.isOnAnyWifiSubnet(
            candidates, byteArrayOf(192.toByte(), 168.toByte(), 49, 25)
        ))
        assertTrue(WifiNetworkAddressSelector.isOnAnyWifiSubnet(
            candidates, byteArrayOf(172.toByte(), 20, 10, 9)
        ))
    }

    @Test
    fun rejectsCellularEthernetAndUnrelatedSubnets() {
        val nonWifi = listOf(
            WifiIpv4AddressCandidate(
                "rmnet0", byteArrayOf(192.toByte(), 168.toByte(), 49, 1), 24, false
            ),
            WifiIpv4AddressCandidate(
                "eth0", byteArrayOf(10, 0, 0, 1), 24, false
            )
        )
        assertFalse(WifiNetworkAddressSelector.isOnAnyWifiSubnet(
            nonWifi, byteArrayOf(192.toByte(), 168.toByte(), 49, 20)
        ))

        val wifi = listOf(
            WifiIpv4AddressCandidate(
                "wlan0", byteArrayOf(192.toByte(), 168.toByte(), 49, 1), 24, true
            )
        )
        assertFalse(WifiNetworkAddressSelector.isOnAnyWifiSubnet(
            wifi, byteArrayOf(192.toByte(), 168.toByte(), 50, 20)
        ))
    }

    @Test
    fun acceptedTcpPeerMustArriveOnWifiLocalAddressAndSameSubnet() {
        val wifi = WifiIpv4AddressCandidate(
            "swlan0", byteArrayOf(172.toByte(), 20, 10, 1), 24, true
        )
        val ethernet = WifiIpv4AddressCandidate(
            "eth0", byteArrayOf(172.toByte(), 20, 10, 1), 24, false
        )
        val candidates = listOf(wifi, ethernet)

        assertTrue(WifiNetworkAddressSelector.isAcceptedWifiPeer(
            candidates,
            byteArrayOf(172.toByte(), 20, 10, 25),
            byteArrayOf(172.toByte(), 20, 10, 1)
        ))
        assertFalse(WifiNetworkAddressSelector.isAcceptedWifiPeer(
            candidates,
            byteArrayOf(172.toByte(), 20, 10, 25),
            byteArrayOf(10, 0, 0, 8)
        ))
        assertFalse(WifiNetworkAddressSelector.isAcceptedWifiPeer(
            candidates,
            byteArrayOf(172.toByte(), 21, 10, 25),
            byteArrayOf(172.toByte(), 20, 10, 1)
        ))
    }

    @Test
    fun wildcardReceiverAddressSelectionWorksWithMultipleWifiInterfaces() {
        val selected = WifiNetworkAddressSelector.selectAnyAddress(
            listOf(
                WifiIpv4AddressCandidate(
                    "wlan0", byteArrayOf(192.toByte(), 168.toByte(), 49, 1), 24, true
                ),
                WifiIpv4AddressCandidate(
                    "swlan0", byteArrayOf(172.toByte(), 20, 10, 1), 24, true
                )
            )
        )

        assertTrue(selected == "172.20.10.1")
    }

    @Test
    fun monitorDoesNotRebindWhileTheOriginalAddressIsStillAssigned() {
        assertFalse(WifiReceiverMonitorPolicy.shouldRebind(
            "192.168.49.1", true, "192.168.49.2"
        ))
        assertFalse(WifiReceiverMonitorPolicy.shouldRebind(
            "192.168.49.1", true, null
        ))
    }

    @Test
    fun monitorRebindsOnlyAfterTheOldAddressIsGoneAndReplacementExists() {
        assertTrue(WifiReceiverMonitorPolicy.shouldRebind(
            "192.168.49.1", false, "192.168.49.2"
        ))
        assertFalse(WifiReceiverMonitorPolicy.shouldRebind(
            "192.168.49.1", false, null
        ))
        assertFalse(WifiReceiverMonitorPolicy.shouldRebind(
            null, false, "192.168.49.2"
        ))
        assertFalse(WifiReceiverMonitorPolicy.shouldRebind(
            "192.168.49.1", false, "192.168.49.1"
        ))
    }
}
