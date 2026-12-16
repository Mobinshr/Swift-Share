package com.swiftshare.android

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import java.math.BigInteger
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.MessageDigest
import java.security.SignatureException
import java.security.cert.X509Certificate
import java.util.Date
import javax.net.ssl.KeyManager
import javax.net.ssl.KeyManagerFactory
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLServerSocket
import javax.net.ssl.TrustManager
import javax.net.ssl.X509TrustManager

/**
 * Persistent LocalSend-compatible RSA-2048 device identity backed by Android
 * Keystore. The generated self-signed certificate is the device identity;
 * its SHA-256 DER fingerprint is advertised during discovery.
 */
internal class LocalSendTlsIdentity(context: Context) {
    private val appContext = context.applicationContext

    private val androidKeyStore: KeyStore
        get() = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }

    val certificate: X509Certificate
        get() = (androidKeyStore.getCertificate(KEY_ALIAS) as? X509Certificate)
            ?: throw IllegalStateException("LocalSend identity certificate is unavailable.")

    val fingerprint: String
        get() = certificateFingerprint(certificate)

    init {
        ensureIdentity()
        validateSelfSignedCertificate(certificate)
    }

    fun keyManagers(): Array<KeyManager> {
        val keyStore = androidKeyStore
        val factory = KeyManagerFactory.getInstance(KeyManagerFactory.getDefaultAlgorithm())
        factory.init(keyStore, null)
        return factory.keyManagers
    }

    fun createClientSslContext(expectedPeerFingerprint: String? = null): SSLContext =
        createSslContext(expectedPeerFingerprint)

    fun createServerSslContext(): SSLContext =
        createSslContext(expectedPeerFingerprint = null)

    fun createClientSocket(host: String, port: Int, expectedPeerFingerprint: String?): javax.net.ssl.SSLSocket {
        val socket = createClientSslContext(expectedPeerFingerprint)
            .socketFactory.createSocket(host, port) as javax.net.ssl.SSLSocket
        socket.enabledProtocols = supportedProtocols(socket.supportedProtocols)
        socket.startHandshake()
        return socket
    }

    fun createServerSocket(port: Int): SSLServerSocket {
        val socket = createServerSslContext().serverSocketFactory
            .createServerSocket(port) as SSLServerSocket
        socket.enabledProtocols = supportedProtocols(socket.supportedProtocols)
        socket.needClientAuth = false
        return socket
    }

    private fun createSslContext(expectedPeerFingerprint: String?): SSLContext {
        val trustManager = LocalSendTrustManager(expectedPeerFingerprint)
        return SSLContext.getInstance("TLS").apply {
            init(keyManagers(), arrayOf<TrustManager>(trustManager), null)
        }
    }

    private fun ensureIdentity() {
        val store = androidKeyStore
        if (store.containsAlias(KEY_ALIAS)) {
            val existing = store.getCertificate(KEY_ALIAS) as? X509Certificate
            if (existing != null) {
                try {
                    validateSelfSignedCertificate(existing)
                    return
                } catch (_: Exception) {
                    store.deleteEntry(KEY_ALIAS)
                }
            } else {
                store.deleteEntry(KEY_ALIAS)
            }
        }

        val generator = KeyPairGenerator.getInstance(
            KeyProperties.KEY_ALGORITHM_RSA,
            "AndroidKeyStore"
        )
        val notBefore = Date(VALID_FROM_MILLIS)
        val notAfter = Date(VALID_UNTIL_MILLIS)
        generator.initialize(
            KeyGenParameterSpec.Builder(
                KEY_ALIAS,
                KeyProperties.PURPOSE_SIGN or KeyProperties.PURPOSE_VERIFY
            )
                .setKeySize(2048)
                .setDigests(KeyProperties.DIGEST_SHA256)
                .setSignaturePaddings(KeyProperties.SIGNATURE_PADDING_RSA_PKCS1)
                .setCertificateSubject(javax.security.auth.x500.X500Principal(CERTIFICATE_SUBJECT))
                .setCertificateSerialNumber(BigInteger.ONE)
                .setCertificateNotBefore(notBefore)
                .setCertificateNotAfter(notAfter)
                .setUserAuthenticationRequired(false)
                .build()
        )
        generator.generateKeyPair()

        val generated = androidKeyStore.getCertificate(KEY_ALIAS) as? X509Certificate
            ?: throw IllegalStateException("Android Keystore did not create an X.509 certificate.")
        validateSelfSignedCertificate(generated)
        DiagnosticLogger.info(
            "LocalSend TLS",
            "Created a persistent RSA-2048 identity. Fingerprint=\${certificateFingerprint(generated)}."
        )
    }

    private class LocalSendTrustManager(
        private val expectedFingerprint: String?
    ) : X509TrustManager {
        override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()

        override fun checkClientTrusted(chain: Array<X509Certificate>, authType: String) {
            validatePeerChain(chain, null)
        }

        override fun checkServerTrusted(chain: Array<X509Certificate>, authType: String) {
            validatePeerChain(chain, expectedFingerprint)
        }

        private fun validatePeerChain(chain: Array<X509Certificate>, expected: String?) {
            val leaf = chain.firstOrNull()
                ?: throw java.security.cert.CertificateException("The peer did not present a certificate.")
            try {
                validateSelfSignedCertificate(leaf)
            } catch (error: Exception) {
                throw java.security.cert.CertificateException("The peer certificate is invalid.", error)
            }
            if (expected != null) {
                val actual = certificateFingerprint(leaf)
                if (!actual.equals(expected.replace(":", ""), ignoreCase = true)) {
                    throw java.security.cert.CertificateException("The peer certificate fingerprint does not match the discovered device.")
                }
            }
        }
    }

    companion object {
        private const val KEY_ALIAS = "SwiftShare.LocalSend.RSA.v1"
        private const val CERTIFICATE_SUBJECT = "CN=LocalSend User"
        private const val VALID_FROM_MILLIS = -157766400000L // 1965-01-01 UTC
        private const val VALID_UNTIL_MILLIS = 67108896000000L // 4096-01-01 UTC

        fun certificateFingerprint(certificate: X509Certificate): String =
            MessageDigest.getInstance("SHA-256")
                .digest(certificate.encoded)
                .joinToString("") { byte -> "%02X".format(byte) }

        fun validateSelfSignedCertificate(certificate: X509Certificate) {
            certificate.checkValidity()
            if (certificate.subjectX500Principal != certificate.issuerX500Principal) {
                throw SignatureException("LocalSend peer certificate is not self-signed.")
            }
            certificate.verify(certificate.publicKey)
        }

        private fun supportedProtocols(available: Array<String>): Array<String> {
            val preferred = available.filter { it == "TLSv1.3" || it == "TLSv1.2" }
            if (preferred.isEmpty()) {
                throw IllegalStateException("This Android device does not support TLS 1.2 or newer.")
            }
            return preferred.toTypedArray()
        }
    }
}
