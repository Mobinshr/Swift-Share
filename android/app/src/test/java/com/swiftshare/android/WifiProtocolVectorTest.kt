package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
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

    @Test
    fun pairAuthenticationProofMatchesSharedAndroidWindowsVectorsForBothRoles() {
        val vectors = loadVectors()
        val secret = vectors.getProperty("pairingSecretHex").decodeHex()
        val transcript = "SwiftShare-PairAuth-v1|".toByteArray(Charsets.US_ASCII) +
            vectors.getProperty("clientNonceHex").decodeHex() +
            vectors.getProperty("serverNonceHex").decodeHex() +
            vectors.getProperty("clientPublicKeyHex").decodeHex() +
            vectors.getProperty("serverPublicKeyHex").decodeHex()

        val clientProof = WifiSecureSession.createPairAuthenticationProof(secret, transcript, "client")
        val serverProof = WifiSecureSession.createPairAuthenticationProof(secret, transcript, "server")

        assertEquals(vectors.getProperty("clientProofHex"), clientProof.toHex())
        assertEquals(vectors.getProperty("serverProofHex"), serverProof.toHex())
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

    private fun String.decodeHex(): ByteArray {
        assertTrue("Hex vectors must contain complete bytes.", length % 2 == 0)
        return chunked(2).map { it.toInt(16).toByte() }.toByteArray()
    }

    private fun ByteArray.toHex(): String =
        joinToString("") { "%02x".format(it) }
}
