package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class WifiTransportTest {
    @Test
    fun discoveryResponsesRoundTripDeviceNameAndPort() {
        val response = WifiTransport.createDiscoveryResponse("My Windows PC")
        val peer = WifiTransport.parseResponse(response, response.size, "192.168.1.25")

        assertEquals("My Windows PC", peer?.name)
        assertEquals("192.168.1.25", peer?.host)
        assertEquals(WifiTransport.TCP_PORT, peer?.port)
    }

    @Test
    fun discoveryResponseUsesSharedBase64UrlWireFormat() {
        val response = WifiTransport.createDiscoveryResponse("PC")
        assertEquals("SWIFT-SHARE-DEVICE/3|43821|UEM", String(response))
    }

    @Test
    fun discoveryRequestIsMatchedExactly() {
        val request = "SWIFT-SHARE-DISCOVER/3".toByteArray()
        assertTrue(WifiTransport.isDiscoveryRequest(request, request.size))
        assertFalse(WifiTransport.isDiscoveryRequest("SWIFT-SHARE-DISCOVER/1-extra".toByteArray(), "SWIFT-SHARE-DISCOVER/1-extra".length))
    }

    @Test
    fun malformedDiscoveryResponsesAreIgnored() {
        val malformed = "SWIFT-SHARE-DEVICE/1|not-a-port|???".toByteArray()
        assertNull(WifiTransport.parseResponse(malformed, malformed.size, "192.168.1.5"))
    }
    @Test
    fun secureWifiPairingCodeMatchesWindowsAndIsOrderIndependent() {
        val first = "00".repeat(32)
        val second = "11".repeat(32)

        assertEquals("48898489", WifiSecurity.createPairingCode(first, second))
        assertEquals(
            WifiSecurity.createPairingCode(first, second),
            WifiSecurity.createPairingCode(second, first)
        )
    }


    @Test
    fun protocolTwoDiscoveryRequestIsNotAcceptedByVersionThree() {
        val oldRequest = "SWIFT-SHARE-DISCOVER/2".toByteArray()
        assertFalse(WifiTransport.isDiscoveryRequest(oldRequest, oldRequest.size))
    }


}
