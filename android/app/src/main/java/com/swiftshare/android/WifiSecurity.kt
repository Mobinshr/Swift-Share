package com.swiftshare.android

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.Closeable
import java.net.InetSocketAddress
import java.net.Socket
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.SecureRandom
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.security.interfaces.RSAPublicKey
import java.util.Date
import java.util.Locale
import java.util.UUID
import javax.net.ssl.KeyManagerFactory
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLPeerUnverifiedException
import javax.net.ssl.SSLServerSocket
import javax.net.ssl.SSLSocket
import javax.net.ssl.SSLSocketFactory
import javax.net.ssl.X509TrustManager
import javax.security.auth.x500.X500Principal
import java.math.BigInteger
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.charset.StandardCharsets
import java.security.MessageDigest
import java.util.concurrent.TimeUnit
import java.util.regex.Pattern

internal data class SecureWifiPeer(
    val deviceId: String,
    val fingerprint: String,
    val pairingCode: String,
    val wasAlreadyTrusted: Boolean
)

internal class SecureWifiSession(
    val socket: SSLSocket,
    val peer: SecureWifiPeer
) : Closeable {
    val input get() = socket.inputStream
    val output get() = socket.outputStream
    override fun close() = socket.close()
}

internal object WifiSecurity {
    const val PROTOCOL_VERSION = 3
    const val REQUIRED_TLS_PROTOCOL = "TLSv1.2"
    const val REQUIRED_CIPHER_SUITE = "TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256"

    private const val IDENTITY_ALIAS = "swift_share_wifi_identity_v3"
    private const val SECURITY_PREFS = "swift_share_wifi_security"
    private const val DEVICE_ID_KEY = "device_id"
    private const val PAIRING_LABEL = "SwiftShare-WiFi-Pair-v3"
    private const val TRUSTED_STATE = 0x31
    private const val UNTRUSTED_STATE = 0x30
    private const val ACCEPTED_DECISION = 0x41
    private const val REJECTED_DECISION = 0x40
    private const val HANDSHAKE_TIMEOUT_MS = 15_000
    private const val PAIRING_TIMEOUT_MS = 60_000
    private const val TRANSFER_IDLE_TIMEOUT_MS = 120_000
    private const val APPLICATION_PROTOCOL_MARKER = "SWIFT-SHARE-WIFI/3"
    private const val CONNECT_TIMEOUT_MS = 12_000

    private val deviceIdPattern = Pattern.compile(
        "CN=Swift Share Device ([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})",
        Pattern.CASE_INSENSITIVE
    )
    @Volatile private var cachedContext: SSLContext? = null

    fun createServerSocket(context: Context, port: Int): SSLServerSocket {
        val server = sslContext(context).serverSocketFactory.createServerSocket() as SSLServerSocket
        try {
            server.reuseAddress = true
            server.needClientAuth = true
            configure(server)
            server.bind(InetSocketAddress(port))
            return server
        } catch (error: Exception) {
            try { server.close() } catch (_: Exception) { }
            throw error
        }
    }

    suspend fun connect(
        context: Context,
        host: String,
        port: Int,
        onSocketReady: (SSLSocket) -> Unit = {},
        onConfirmPairing: suspend (SecureWifiPeer) -> Boolean
    ): SecureWifiSession = withContext(Dispatchers.IO) {
        val raw = Socket()
        var secure: SSLSocket? = null
        try {
            raw.tcpNoDelay = true
            raw.connect(InetSocketAddress(host, port), CONNECT_TIMEOUT_MS)
            secure = sslContext(context).socketFactory
                .createSocket(raw, host, port, true) as SSLSocket
            configure(secure)
            secure.useClientMode = true
            onSocketReady(secure)
            secure.soTimeout = HANDSHAKE_TIMEOUT_MS
            secure.startHandshake()
            secure.soTimeout = TRANSFER_IDLE_TIMEOUT_MS
            ensureStrongTls(secure)
            val remote = getRemoteCertificate(secure)
            val peer = establishMutualTrust(
                secure, secure.session.localCertificates?.firstOrNull() as? X509Certificate
                    ?: throw SSLPeerUnverifiedException("Local Wi-Fi identity certificate was not sent."),
                remote, context, onConfirmPairing
            )
            SecureWifiSession(secure, peer)
        } catch (error: Exception) {
            try { secure?.close() } catch (_: Exception) { }
            try { raw.close() } catch (_: Exception) { }
            throw error
        }
    }

    suspend fun authenticateAccepted(
        context: Context,
        socket: Socket,
        onConfirmPairing: suspend (SecureWifiPeer) -> Boolean
    ): SecureWifiSession = withContext(Dispatchers.IO) {
        val secure = socket as? SSLSocket
            ?: throw SSLPeerUnverifiedException("Incoming Wi-Fi socket is not an SSL socket.")
        try {
            configure(secure)
            secure.useClientMode = false
            secure.needClientAuth = true
            secure.soTimeout = HANDSHAKE_TIMEOUT_MS
            secure.startHandshake()
            ensureStrongTls(secure)
            val remote = getRemoteCertificate(secure)
            val peer = establishMutualTrust(
                secure, secure.session.localCertificates?.firstOrNull() as? X509Certificate
                    ?: throw SSLPeerUnverifiedException("Local Wi-Fi identity certificate was not sent."),
                remote, context, onConfirmPairing
            )
            SecureWifiSession(secure, peer)
        } catch (error: Exception) {
            try { secure.close() } catch (_: Exception) { }
            throw error
        }
    }

    internal fun createPairingCode(firstFingerprint: String, secondFingerprint: String): String {
        val first = firstFingerprint.chunked(2).map { it.toInt(16).toByte() }.toByteArray()
        val second = secondFingerprint.chunked(2).map { it.toInt(16).toByte() }.toByteArray()
        require(first.size == 32 && second.size == 32) { "A Wi-Fi identity fingerprint is invalid." }

        val ordered = if (firstFingerprint.compareTo(secondFingerprint, ignoreCase = true) <= 0) {
            first to second
        } else {
            second to first
        }
        val digest = MessageDigest.getInstance("SHA-256").digest(
            PAIRING_LABEL.toByteArray(StandardCharsets.US_ASCII) + ordered.first + ordered.second
        )
        val number = ByteBuffer.wrap(digest, 0, 8).order(ByteOrder.BIG_ENDIAN).long
        val code = java.lang.Long.remainderUnsigned(number, 100_000_000L)
        return String.format(Locale.ROOT, "%08d", code)
    }

    private fun sslContext(context: Context): SSLContext {
        cachedContext?.let { return it }
        synchronized(this) {
            cachedContext?.let { return it }
            val keyStore = loadOrCreateIdentity(context.applicationContext)
            val keyManagerFactory = KeyManagerFactory.getInstance(KeyManagerFactory.getDefaultAlgorithm())
            keyManagerFactory.init(keyStore, null)
            val sslContext = SSLContext.getInstance(REQUIRED_TLS_PROTOCOL)
            sslContext.init(
                keyManagerFactory.keyManagers,
                arrayOf(PeerIdentityTrustManager()),
                SecureRandom()
            )
            cachedContext = sslContext
            return sslContext
        }
    }

    private fun loadOrCreateIdentity(context: Context): KeyStore {
        val preferences = context.getSharedPreferences(SECURITY_PREFS, Context.MODE_PRIVATE)
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val storedCertificate = store.getCertificate(IDENTITY_ALIAS) as? X509Certificate
        val storedId = storedCertificate?.let(::getDeviceIdOrNull)
        val savedId = preferences.getString(DEVICE_ID_KEY, null)

        val identityValid = storedCertificate != null &&
            storedId != null &&
            storedCertificate.notAfter.after(Date()) &&
            storedCertificate.notBefore.before(Date(System.currentTimeMillis() + TimeUnit.MINUTES.toMillis(5))) &&
            isValidIdentityCertificate(storedCertificate) &&
            (savedId.isNullOrBlank() || savedId == storedId)

        if (identityValid) {
            if (savedId.isNullOrBlank()) {
                preferences.edit().putString(DEVICE_ID_KEY, storedId).apply()
            }
            return store
        }

        // If a key has expired or changed, rotate the identity rather than silently reusing a pin.
        store.deleteEntry(IDENTITY_ALIAS)
        val deviceId = UUID.randomUUID().toString()
        val now = System.currentTimeMillis()
        val keyPairGenerator = KeyPairGenerator.getInstance(
            KeyProperties.KEY_ALGORITHM_RSA, "AndroidKeyStore"
        )
        val spec = KeyGenParameterSpec.Builder(
            IDENTITY_ALIAS,
            KeyProperties.PURPOSE_SIGN
        )
            .setKeySize(2048)
            .setDigests(KeyProperties.DIGEST_SHA256)
            .setSignaturePaddings(KeyProperties.SIGNATURE_PADDING_RSA_PKCS1)
            .setCertificateSubject(X500Principal("CN=Swift Share Device $deviceId"))
            .setCertificateSerialNumber(BigInteger(63, SecureRandom()).max(BigInteger.ONE))
            .setCertificateNotBefore(Date(now - TimeUnit.MINUTES.toMillis(5)))
            .setCertificateNotAfter(Date(now + TimeUnit.DAYS.toMillis(3650)))
            .build()
        keyPairGenerator.initialize(spec)
        keyPairGenerator.generateKeyPair()
        preferences.edit().putString(DEVICE_ID_KEY, deviceId).apply()
        return KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
    }

    private fun configure(socket: SSLSocket) {
        val supported = socket.supportedCipherSuites.toSet()
        check(REQUIRED_CIPHER_SUITE in supported) {
            "This Android device does not support the required TLS 1.2 ECDHE/AES-GCM cipher suite."
        }
        socket.enabledProtocols = arrayOf(REQUIRED_TLS_PROTOCOL)
        socket.enabledCipherSuites = arrayOf(REQUIRED_CIPHER_SUITE)
        socket.enableSessionCreation = true
    }

    private fun configure(socket: SSLServerSocket) {
        val supported = socket.supportedCipherSuites.toSet()
        check(REQUIRED_CIPHER_SUITE in supported) {
            "This Android device does not support the required TLS 1.2 ECDHE/AES-GCM cipher suite."
        }
        socket.enabledProtocols = arrayOf(REQUIRED_TLS_PROTOCOL)
        socket.enabledCipherSuites = arrayOf(REQUIRED_CIPHER_SUITE)
        socket.enableSessionCreation = true
    }

    private fun ensureStrongTls(socket: SSLSocket) {
        check(socket.session.protocol == REQUIRED_TLS_PROTOCOL) {
            "Swift Share requires TLS 1.2 for secure Wi-Fi."
        }
        check(socket.session.cipherSuite == REQUIRED_CIPHER_SUITE) {
            "The negotiated Wi-Fi cipher suite is not allowed."
        }
    }

    private fun getRemoteCertificate(socket: SSLSocket): X509Certificate {
        val certificate = socket.session.peerCertificates.firstOrNull() as? X509Certificate
            ?: throw SSLPeerUnverifiedException("The other device did not present a valid identity certificate.")
        if (!isValidIdentityCertificate(certificate))
            throw SSLPeerUnverifiedException("The Wi-Fi peer identity certificate is invalid.")
        return certificate
    }

    private suspend fun establishMutualTrust(
        socket: SSLSocket,
        localCertificate: X509Certificate,
        remoteCertificate: X509Certificate,
        context: Context,
        onConfirmPairing: suspend (SecureWifiPeer) -> Boolean
    ): SecureWifiPeer = kotlinx.coroutines.withTimeout(PAIRING_TIMEOUT_MS.toLong()) {
        socket.soTimeout = PAIRING_TIMEOUT_MS
        val peerId = getDeviceIdOrNull(remoteCertificate)
            ?: throw SSLPeerUnverifiedException("The peer device identity could not be read.")
        val fingerprint = getFingerprint(remoteCertificate)
        val preferences = context.getSharedPreferences(SECURITY_PREFS, Context.MODE_PRIVATE)
        val pinnedFingerprint = preferences.getString("peer_$peerId", null)
        if (pinnedFingerprint != null && !pinnedFingerprint.equals(fingerprint, ignoreCase = true)) {
            throw SSLPeerUnverifiedException(
                "The saved Wi-Fi device identity has changed. Remove the old pairing before trusting it again."
            )
        }

        val wasAlreadyTrusted = pinnedFingerprint != null
        exchangeByte(socket, if (wasAlreadyTrusted) TRUSTED_STATE else UNTRUSTED_STATE)
        val remoteState = socket.inputStream.read()
        if (remoteState != TRUSTED_STATE && remoteState != UNTRUSTED_STATE)
            throw SSLPeerUnverifiedException("The peer sent an invalid Wi-Fi trust-state message.")

        val needsPairing = !wasAlreadyTrusted || remoteState == UNTRUSTED_STATE
        val localFingerprint = getFingerprint(localCertificate)
        val pairingCode = createPairingCode(localFingerprint, fingerprint)
        val peer = SecureWifiPeer(peerId, fingerprint, pairingCode, wasAlreadyTrusted)

        if (needsPairing) {
            val accepted = onConfirmPairing(peer)
            exchangeByte(socket, if (accepted) ACCEPTED_DECISION else REJECTED_DECISION)
            val remoteDecision = socket.inputStream.read()
            if (!accepted || remoteDecision != ACCEPTED_DECISION) {
                throw SSLPeerUnverifiedException(
                    "Wi-Fi device pairing was rejected or the verification code did not match."
                )
            }
        }

        verifyApplicationProtocol(socket)
        socket.soTimeout = TRANSFER_IDLE_TIMEOUT_MS
        // Do not permanently trust this fingerprint until the protocol-v3 marker also matches.
        if (needsPairing) {
            preferences.edit().putString("peer_$peerId", fingerprint).apply()
        }

        peer
    }

    private fun verifyApplicationProtocol(socket: SSLSocket) {
        val marker = APPLICATION_PROTOCOL_MARKER.toByteArray(StandardCharsets.US_ASCII)
        socket.outputStream.write(marker)
        socket.outputStream.flush()

        val remote = ByteArray(marker.size)
        var offset = 0
        while (offset < remote.size) {
            val count = socket.inputStream.read(remote, offset, remote.size - offset)
            if (count < 0) {
                throw SSLPeerUnverifiedException("The secure Wi-Fi protocol negotiation was interrupted.")
            }
            offset += count
        }
        if (!MessageDigest.isEqual(marker, remote)) {
            throw SSLPeerUnverifiedException(
                "The peer does not support secure Swift Share Wi-Fi protocol v3."
            )
        }
    }

    private fun exchangeByte(socket: SSLSocket, value: Int) {
        socket.outputStream.write(value)
        socket.outputStream.flush()
    }

    private fun getFingerprint(certificate: X509Certificate): String =
        MessageDigest.getInstance("SHA-256")
            .digest(certificate.encoded)
            .joinToString("") { "%02X".format(Locale.ROOT, it) }

    private fun getDeviceIdOrNull(certificate: X509Certificate): String? {
        val matcher = deviceIdPattern.matcher(certificate.subjectX500Principal.name)
        if (!matcher.find()) return null
        return try {
            UUID.fromString(matcher.group(1)).toString()
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    private fun isValidIdentityCertificate(certificate: X509Certificate): Boolean {
        return try {
            certificate.checkValidity()
            if (certificate.subjectX500Principal != certificate.issuerX500Principal) return false
            if (getDeviceIdOrNull(certificate) == null) return false
            val publicKey = certificate.publicKey as? RSAPublicKey ?: return false
            if (publicKey.modulus.bitLength() < 2048) return false
            if (certificate.sigAlgOID != "1.2.840.113549.1.1.11") return false
            if (certificate.basicConstraints >= 0) return false
            val keyUsage = certificate.keyUsage
            if (keyUsage != null && (keyUsage.isEmpty() || !keyUsage[0])) return false
            certificate.verify(publicKey)
            true
        } catch (_: Exception) {
            false
        }
    }

    private class PeerIdentityTrustManager : X509TrustManager {
        override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()

        override fun checkClientTrusted(chain: Array<out X509Certificate>, authType: String) {
            validateChain(chain)
        }

        override fun checkServerTrusted(chain: Array<out X509Certificate>, authType: String) {
            validateChain(chain)
        }

        private fun validateChain(chain: Array<out X509Certificate>) {
            if (chain.isEmpty() || !isValidIdentityCertificate(chain[0])) {
                throw CertificateException("The Wi-Fi peer did not present a valid Swift Share identity.")
            }
        }
    }
}
