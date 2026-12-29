package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.util.Base64

class WifiTransportTest {
    private val deviceId = "0123456789abcdef0123456789abcdef"
    private val secret = ByteArray(32)

    @Test
    fun chatMessageUsesSharedBigEndianUtf8FrameAndAcknowledgement() {
        val output = ByteArrayOutputStream()
        WifiTransport.writeChatMessage(output, "Hello")
        assertArrayEquals(
            byteArrayOf(6, 0, 0, 0, 5, 72, 101, 108, 108, 111),
            output.toByteArray()
        )
        val input = ByteArrayInputStream(output.toByteArray())
        assertEquals(WifiTransport.COMMAND_CHAT_MESSAGE, input.read())
        assertEquals("Hello", WifiTransport.readChatMessage(input))

        val acknowledgement = ByteArrayOutputStream()
        WifiTransport.writeChatMessageAcknowledgement(acknowledgement)
        assertArrayEquals(byteArrayOf(7), acknowledgement.toByteArray())
        assertTrue(WifiTransport.readChatMessageAcknowledgement(
            ByteArrayInputStream(acknowledgement.toByteArray())
        ))
        assertFalse(WifiTransport.readChatMessageAcknowledgement(ByteArrayInputStream(byteArrayOf(6))))
    }

    @Test
    fun disconnectRequestAndAcknowledgementUseSharedCommandBytes() {
        val request = ByteArrayOutputStream()
        WifiTransport.writeDisconnectRequest(request)
        assertArrayEquals(byteArrayOf(8), request.toByteArray())

        val acknowledgement = ByteArrayOutputStream()
        WifiTransport.writeDisconnectAcknowledgement(acknowledgement)
        assertArrayEquals(byteArrayOf(9), acknowledgement.toByteArray())
        assertTrue(WifiTransport.readDisconnectAcknowledgement(
            ByteArrayInputStream(acknowledgement.toByteArray())
        ))
        assertFalse(WifiTransport.readDisconnectAcknowledgement(ByteArrayInputStream(byteArrayOf(8))))
    }

    @Test
    fun chatMessageRejectsInvalidLengthAndMalformedUtf8() {
        assertTrue(runCatching {
            WifiTransport.readChatMessage(ByteArrayInputStream(byteArrayOf(0, 0, 0, 0)))
        }.isFailure)
        assertTrue(runCatching {
            WifiTransport.readChatMessage(ByteArrayInputStream(byteArrayOf(0, 0, 0, 2, 0xC3.toByte(), 0x28)))
        }.isFailure)
    }

    @Test
    fun discoveryResponsesRoundTripDeviceNamePortAndStableId() {
        val response = WifiTransport.createDiscoveryResponse("My Windows PC", deviceId)
        val peer = WifiTransport.parseResponse(response, response.size, "192.168.1.25")

        assertEquals("My Windows PC", peer?.name)
        assertEquals("192.168.1.25", peer?.host)
        assertEquals(WifiTransport.TCP_PORT, peer?.port)
        assertEquals(deviceId, peer?.deviceId)
    }

    @Test
    fun discoveryResponseUsesSharedVersionTwoWireFormat() {
        val response = WifiTransport.createDiscoveryResponse("PC", deviceId)
        assertEquals(
            "SWIFT-SHARE-DEVICE/2|43821|$deviceId|UEM",
            String(response)
        )
    }

    @Test
    fun connectionInvitationCarriesPairingSecretAndStableIdentity() {
        val payload = WifiTransport.createConnectionInvitation(
            "Swift Share", deviceId, "192.168.1.25", secret
        )
        assertEquals(
            "SWIFT-SHARE-CONNECT/2|43821|U3dpZnQgU2hhcmU|192.168.1.25|$deviceId|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
            payload
        )
        val peer = WifiTransport.parseConnectionInvitation(payload)
        assertEquals("Swift Share", peer?.name)
        assertEquals("192.168.1.25", peer?.host)
        assertEquals(WifiTransport.TCP_PORT, peer?.port)
        assertEquals(deviceId, peer?.deviceId)
        assertArrayEquals(secret, peer?.pairingSecret)
    }

    @Test
    fun malformedOrLegacyInvitationsAreRejected() {
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/1|43821|UEM|192.168.1.25"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/2|9999|UEM|192.168.1.25|$deviceId|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/2|43821|UEM|127.0.0.1|$deviceId|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/2|43821|UEM|192.168.1.25|bad-id|AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"
        ))
        assertNull(WifiTransport.parseConnectionInvitation(
            "SWIFT-SHARE-CONNECT/2|43821|UEM|192.168.1.25|$deviceId|bad-secret"
        ))
    }

    @Test
    fun discoveryRequestMustMatchExactly() {
        val request = "SWIFT-SHARE-DISCOVER/2".toByteArray()
        assertTrue(WifiTransport.isDiscoveryRequest(request, request.size))
        val extended = "SWIFT-SHARE-DISCOVER/2-extra".toByteArray()
        assertFalse(WifiTransport.isDiscoveryRequest(extended, extended.size))
        assertFalse(WifiTransport.isDiscoveryRequest(
            "SWIFT-SHARE-DISCOVER/1".toByteArray(), "SWIFT-SHARE-DISCOVER/1".length
        ))
    }

    @Test
    fun peerIdentityRoundTripsAcrossTheSharedWireProtocol() {
        val output = ByteArrayOutputStream()
        WifiTransport.writePeerIdentity(output, deviceId, "My Android Phone")
        val parsed = WifiTransport.readPeerIdentity(ByteArrayInputStream(output.toByteArray()))
        assertEquals(deviceId, parsed.deviceId)
        assertEquals("My Android Phone", parsed.name)
    }

    @Test
    fun peerIdentityCanMarkAnExplicitQrPairingRequest() {
        val output = ByteArrayOutputStream()
        WifiTransport.writePeerIdentity(
            output, deviceId, "My Android Phone", pairingRequest = true
        )
        assertEquals(
            "SWIFT-SHARE-PEER/2|$deviceId|TXkgQW5kcm9pZCBQaG9uZQ|PAIR\n",
            output.toByteArray().toString(Charsets.UTF_8)
        )

        val parsed = WifiTransport.readPeerIdentity(
            ByteArrayInputStream(output.toByteArray())
        )
        assertEquals(deviceId, parsed.deviceId)
        assertEquals("My Android Phone", parsed.name)
        assertTrue(parsed.pairingRequest)
    }


    @Test
    fun tcpProbePongIncludesTheStablePeerId() {
        val output = ByteArrayOutputStream()
        WifiTransport.writePingResponse(output, deviceId)

        assertTrue(
            WifiTransport.readPingResponse(ByteArrayInputStream(output.toByteArray()), deviceId)
        )
        assertFalse(
            WifiTransport.readPingResponse(ByteArrayInputStream(output.toByteArray()), "ffffffffffffffffffffffffffffffff")
        )
    }

    @Test
    fun malformedDiscoveryResponsesAreIgnored() {
        val malformed = "SWIFT-SHARE-DEVICE/2|not-a-port|$deviceId|???".toByteArray()
        assertNull(WifiTransport.parseResponse(malformed, malformed.size, "192.168.1.5"))
        val invalidId = "SWIFT-SHARE-DEVICE/2|43821|bad-id|UEM".toByteArray()
        assertNull(WifiTransport.parseResponse(invalidId, invalidId.size, "192.168.1.5"))
    }
    @Test
    fun addressSelectorRejectsMultipleWifiInterfacesInsteadOfGuessing() {
        val candidates = listOf(
            WifiIpv4AddressCandidate(
                "rmnet_data0",
                byteArrayOf(10, 1, 2, 3),
                24,
                isWifi = false
            ),
            WifiIpv4AddressCandidate(
                "wlan0",
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                24,
                isWifi = true
            ),
            WifiIpv4AddressCandidate(
                "ap0",
                byteArrayOf(192.toByte(), 168.toByte(), 50, 1),
                24,
                isWifi = true
            )
        )

        assertNull(WifiNetworkAddressSelector.selectAddress(candidates))
        assertEquals(
            "192.168.49.1",
            WifiNetworkAddressSelector.selectAddress(
                candidates,
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23)
            )
        )
        assertNull(
            WifiNetworkAddressSelector.selectAddress(
                candidates,
                byteArrayOf(192.toByte(), 168.toByte(), 51, 23)
            )
        )
    }

    @Test
    fun existingHotspotAddressRemainsValidWhenAnotherWifiInterfaceAppears() {
        val candidates = listOf(
            WifiIpv4AddressCandidate(
                "wlan0",
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                24,
                isWifi = true
            ),
            WifiIpv4AddressCandidate(
                "ap0",
                byteArrayOf(192.toByte(), 168.toByte(), 50, 1),
                24,
                isWifi = true
            )
        )

        // New-address selection remains conservative, but the exact existing
        // listener address is still recognized as valid on its own interface.
        assertNull(WifiNetworkAddressSelector.selectAddress(candidates))
        assertTrue(
            WifiNetworkAddressSelector.containsWifiAddress(
                candidates,
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1)
            )
        )
        assertFalse(
            WifiNetworkAddressSelector.containsWifiAddress(
                candidates,
                byteArrayOf(192.toByte(), 168.toByte(), 51, 1)
            )
        )
    }

    @Test
    fun discoveryBroadcastIsCalculatedForTheSelectedSubnetOnly() {
        assertArrayEquals(
            byteArrayOf(192.toByte(), 168.toByte(), 49, 255.toByte()),
            WifiNetworkAddressSelector.calculateBroadcastAddress(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                24
            )
        )
        assertNull(
            WifiNetworkAddressSelector.calculateBroadcastAddress(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                32
            )
        )
    }

    @Test
    fun hotspotAddressSelectorMatchesOnlyTheRequestedLocalSubnet() {
        assertTrue(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                24
            )
        )
        assertFalse(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 50, 23),
                24
            )
        )
        assertFalse(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                0
            )
        )
    }

    @Test
    fun discoverySubnetFilterAcceptsOnlyTheActiveHotspotSubnet() {
        assertTrue(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                24
            )
        )
        assertFalse(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 50, 23),
                24
            )
        )
        assertFalse(
            WifiNetworkAddressSelector.isSameIpv4Subnet(
                byteArrayOf(192.toByte(), 168.toByte(), 49, 1),
                byteArrayOf(192.toByte(), 168.toByte(), 49, 23),
                0
            )
        )
    }

    @Test
    fun platformReportedWifiInterfaceIsAcceptedEvenWhenItsNameIsVendorSpecific() {
        assertTrue(WifiNetworkAddressSelector.isWifiInterface("vendor_ap_bridge", setOf("vendor_ap_bridge")))
        assertFalse(WifiNetworkAddressSelector.isWifiInterface("eth0", emptySet()))
    }

    @Test
    fun knownWifiInterfaceNamesRemainSupportedWhenPlatformDoesNotReportSoftAp() {
        assertTrue(WifiNetworkAddressSelector.isWifiInterface("wlan0"))
        assertTrue(WifiNetworkAddressSelector.isWifiInterface("ap0"))
        assertFalse(WifiNetworkAddressSelector.isWifiInterface("rmnet_data0"))
    }

    @Test
    fun manualHotspotFallbackIsOfferedWhenHotspotStartedButReceiveServicesNeverBecomeReady() {
        // An active LocalOnlyHotspot reservation is not proof that the app found
        // the AP interface or successfully created both receive sockets.
        assertTrue(
            WifiGroupSetupFallbackPolicy.shouldOpenManualHotspotFallback(
                groupCreationPending = true,
                fallbackAlreadyAttempted = false,
                receiveServicesReady = false
            )
        )
    }

    @Test
    fun manualHotspotFallbackIsNotRepeatedAfterSuccessOrCancellation() {
        assertFalse(
            WifiGroupSetupFallbackPolicy.shouldOpenManualHotspotFallback(
                groupCreationPending = false,
                fallbackAlreadyAttempted = false,
                receiveServicesReady = false
            )
        )
        assertFalse(
            WifiGroupSetupFallbackPolicy.shouldOpenManualHotspotFallback(
                groupCreationPending = true,
                fallbackAlreadyAttempted = true,
                receiveServicesReady = false
            )
        )
        assertFalse(
            WifiGroupSetupFallbackPolicy.shouldOpenManualHotspotFallback(
                groupCreationPending = true,
                fallbackAlreadyAttempted = false,
                receiveServicesReady = true
            )
        )
    }

}
