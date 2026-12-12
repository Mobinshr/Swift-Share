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
        assertEquals("SWIFT-SHARE-DEVICE/1|43821|UEM", String(response))
    }

    @Test
    fun connectionInvitationParsesWindowsHostAndPort() {
        val peer = WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/1|43821|U3dpZnQgU2hhcmU|192.168.1.25"
        )
        assertEquals("Swift Share", peer?.name)
        assertEquals("192.168.1.25", peer?.host)
        assertEquals(WifiTransport.TCP_PORT, peer?.port)
    }

    @Test
    fun malformedConnectionInvitationsAreRejected() {
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/1|9999|UEM|192.168.1.25"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/1|43821|UEM|127.0.0.1"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/1|43821|???|not-an-ip"
        ))
    }

    @Test
    fun discoveryRequestIsMatchedExactly() {
        val request = "SWIFT-SHARE-DISCOVER/1".toByteArray()
        assertTrue(WifiTransport.isDiscoveryRequest(request, request.size))
        assertFalse(WifiTransport.isDiscoveryRequest("SWIFT-SHARE-DISCOVER/1-extra".toByteArray(), "SWIFT-SHARE-DISCOVER/1-extra".length))
    }

    @Test
    fun malformedDiscoveryResponsesAreIgnored() {
        val malformed = "SWIFT-SHARE-DEVICE/1|not-a-port|???".toByteArray()
        assertNull(WifiTransport.parseResponse(malformed, malformed.size, "192.168.1.5"))
    }
}
