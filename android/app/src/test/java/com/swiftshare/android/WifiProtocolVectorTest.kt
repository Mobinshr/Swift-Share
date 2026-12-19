package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Test
import java.io.ByteArrayOutputStream
import java.io.File
import java.util.Properties

class WifiProtocolVectorTest {
    @Test
    fun invitationDiscoveryAndPeerIdentityMatchTheSharedAndroidWindowsVectors() {
        val vectors = loadVectors()
        val deviceId = vectors.getProperty("deviceId")
        val secret = vectors.getProperty("pairingSecretBase64Url")
            .let { java.util.Base64.getUrlDecoder().decode(it) }

        val invitation = WifiTransport.createConnectionInvitation(
            vectors.getProperty("deviceName"),
            deviceId,
            vectors.getProperty("address"),
            secret
        )
        assertEquals(vectors.getProperty("invitationPayload"), invitation)

        val parsed = WifiTransport.parseConnectionInvitation(invitation)
        assertNotNull(parsed)
        assertEquals(vectors.getProperty("address"), parsed!!.host)
        assertArrayEquals(secret, parsed.pairingSecret)

        val discovery = WifiTransport.createDiscoveryResponse("PC", deviceId)
            .toString(Charsets.UTF_8)
        assertEquals(vectors.getProperty("discoveryResponse"), discovery)

        val identity = ByteArrayOutputStream()
        WifiTransport.writePeerIdentity(identity, deviceId, vectors.getProperty("peerIdentityName"))
        assertEquals(
            vectors.getProperty("peerIdentityLine") + "\n",
            identity.toByteArray().toString(Charsets.UTF_8)
        )
        val parsedIdentity = WifiTransport.readPeerIdentity(identity.toByteArray().inputStream())
        assertEquals(deviceId, parsedIdentity.deviceId)
        assertEquals(vectors.getProperty("peerIdentityName"), parsedIdentity.name)
    }


    private fun loadVectors(): Properties {
        val candidates = listOf(
            File("protocol/wifi-v2-vectors.properties"),
            File("../protocol/wifi-v2-vectors.properties"),
            File("../../protocol/wifi-v2-vectors.properties")
        )
        val file = candidates.firstOrNull { it.isFile }
        assertNotNull("Could not locate shared Wi-Fi protocol vectors.", file)
        return Properties().also { properties ->
            file!!.inputStream().use { input -> properties.load(input) }
        }
    }

        joinToString("") { "%02x".format(it) }
}
