package com.swiftshare.android

import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.ByteArrayOutputStream
import java.io.Closeable
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.InputStream
import java.io.OutputStream
import java.net.Socket
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.charset.StandardCharsets
import java.security.KeyFactory
import java.security.KeyPair
import java.security.KeyPairGenerator
import java.security.AlgorithmParameters
import java.security.SecureRandom
import java.security.interfaces.ECPublicKey
import java.security.spec.ECGenParameterSpec
import java.security.spec.X509EncodedKeySpec
import javax.crypto.Cipher
import javax.crypto.KeyAgreement
import javax.crypto.Mac
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

/**
 * An ephemeral P-256 ECDH session for Wi-Fi transfers.
 *
 * Initial unpaired handshakes expose an eight-digit verification string. Once
 * QR pairing stores a secret, HMAC authenticates both peers and AES-256-GCM
 * record keys are derived without repeating the verification-code prompt.
 */
internal class WifiSecureSession private constructor(
    val input: InputStream,
    val output: OutputStream,
    val verificationCode: String
) : Closeable {
    override fun close() {
        try {
            input.close()
        } finally {
            output.close()
        }
    }

    companion object {
        private val MAGIC = byteArrayOf(83, 87, 70, 83) // SWFS
        private const val VERSION = 1
        private const val MAX_PUBLIC_KEY_BYTES = 512
        private const val MAX_RECORD_BYTES = 64 * 1024
        internal const val IO_BUFFER_SIZE_BYTES = MAX_RECORD_BYTES
        private const val GCM_TAG_BYTES = 16
        private val random = SecureRandom()
        private val INFO = "SwiftShare-WiFi-v1".toByteArray(StandardCharsets.US_ASCII)
        private val VERIFY_LABEL = "SwiftShare-Verify-v1".toByteArray(StandardCharsets.US_ASCII)

        fun establish(
            socket: Socket,
            initiator: Boolean,
            pairingSecret: ByteArray? = null
        ): WifiSecureSession {
            require(pairingSecret == null || pairingSecret.size == 32) {
                "کلید جفت‌سازی باید دقیقاً ۲۵۶ بیت باشد."
            }
            val networkInput = DataInputStream(BufferedInputStream(socket.getInputStream()))
            val networkOutput = DataOutputStream(BufferedOutputStream(socket.getOutputStream()))
            val localKeyPair = createKeyPair()
            val localNonce = ByteArray(32).also(random::nextBytes)
            val localPublicKey = localKeyPair.public.encoded

            val clientNonce: ByteArray
            val serverNonce: ByteArray
            val peerPublicKey: ByteArray

            if (initiator) {
                writeHello(networkOutput, localNonce, localPublicKey)
                val peer = readHello(networkInput)
                clientNonce = localNonce
                serverNonce = peer.first
                peerPublicKey = peer.second
            } else {
                val peer = readHello(networkInput)
                writeHello(networkOutput, localNonce, localPublicKey)
                clientNonce = peer.first
                serverNonce = localNonce
                peerPublicKey = peer.second
            }

            val remoteKey = KeyFactory.getInstance("EC")
                .generatePublic(X509EncodedKeySpec(peerPublicKey)) as? ECPublicKey
                ?: throw SecurityException("کلید دستگاه مقابل از نوع معتبر نیست.")
            val expectedParameters = AlgorithmParameters.getInstance("EC").apply {
                init(ECGenParameterSpec("secp256r1"))
            }.getParameterSpec(java.security.spec.ECParameterSpec::class.java)
            require(
                remoteKey.params.curve == expectedParameters.curve &&
                    remoteKey.params.generator == expectedParameters.generator &&
                    remoteKey.params.order == expectedParameters.order &&
                    remoteKey.params.cofactor == expectedParameters.cofactor
            ) {
                "فقط کلید ECDH منحنی P-256 پذیرفته می‌شود."
            }

            val clientPublicKey = if (initiator) localPublicKey else peerPublicKey
            val serverPublicKey = if (initiator) peerPublicKey else localPublicKey
            if (pairingSecret != null) {
                val transcript = "SwiftShare-PairAuth-v1|".toByteArray(StandardCharsets.US_ASCII) +
                    clientNonce + serverNonce + clientPublicKey + serverPublicKey
                val localRole = if (initiator) "client" else "server"
                val remoteRole = if (initiator) "server" else "client"
                val localProof = createPairAuthenticationProof(pairingSecret, transcript, localRole)
                networkOutput.write(localProof)
                networkOutput.flush()
                val remoteProof = ByteArray(32)
                networkInput.readFully(remoteProof)
                val expectedProof = createPairAuthenticationProof(pairingSecret, transcript, remoteRole)
                if (!java.security.MessageDigest.isEqual(remoteProof, expectedProof)) {
                    throw SecurityException("احراز هویت دستگاه جفت‌شده ناموفق بود.")
                }
            }

            val agreement = KeyAgreement.getInstance("ECDH")
            agreement.init(localKeyPair.private)
            agreement.doPhase(remoteKey, true)
            val sharedSecret = agreement.generateSecret()
            val salt = clientNonce + serverNonce
            val inputKeyMaterial = if (pairingSecret == null) sharedSecret else sharedSecret + pairingSecret
            val pseudoRandomKey = hmac(salt, inputKeyMaterial)
            if (inputKeyMaterial !== sharedSecret) inputKeyMaterial.fill(0)
            val material = hkdfExpand(pseudoRandomKey, INFO, 72)

            val clientToServerKey = material.copyOfRange(0, 32)
            val serverToClientKey = material.copyOfRange(32, 64)
            val clientNoncePrefix = material.copyOfRange(64, 68)
            val serverNoncePrefix = material.copyOfRange(68, 72)

            val verificationInput = VERIFY_LABEL + clientNonce + serverNonce
            val verificationHash = hmac(pseudoRandomKey, verificationInput)
            val number = (ByteBuffer.wrap(verificationHash, 0, 4)
                .order(ByteOrder.BIG_ENDIAN).int.toLong() and 0xffffffffL) % 100_000_000L
            val code = if (pairingSecret == null) number.toString().padStart(8, '0') else ""

            val outgoingKey = if (initiator) clientToServerKey else serverToClientKey
            val incomingKey = if (initiator) serverToClientKey else clientToServerKey
            val outgoingPrefix = if (initiator) clientNoncePrefix else serverNoncePrefix
            val incomingPrefix = if (initiator) serverNoncePrefix else clientNoncePrefix

            return WifiSecureSession(
                AeadInput(networkInput, incomingKey, incomingPrefix),
                AeadOutput(networkOutput, outgoingKey, outgoingPrefix),
                code
            )
        }

        private fun createKeyPair(): KeyPair =
            KeyPairGenerator.getInstance("EC").apply {
                initialize(ECGenParameterSpec("secp256r1"), random)
            }.generateKeyPair()

        private fun writeHello(output: DataOutputStream, nonce: ByteArray, publicKey: ByteArray) {
            require(publicKey.size in 1..MAX_PUBLIC_KEY_BYTES)
            output.write(MAGIC)
            output.writeInt(VERSION)
            output.write(nonce)
            output.writeInt(publicKey.size)
            output.write(publicKey)
            output.flush()
        }

        private fun readHello(input: DataInputStream): Pair<ByteArray, ByteArray> {
            val magic = ByteArray(MAGIC.size)
            input.readFully(magic)
            if (!magic.contentEquals(MAGIC)) {
                throw SecurityException("دستگاه مقابل از اتصال امن Wi-Fi پشتیبانی نمی‌کند؛ ارتباط ناامن پذیرفته نمی‌شود.")
            }
            if (input.readInt() != VERSION) {
                throw SecurityException("نسخه دست‌دهی امن Wi-Fi پشتیبانی نمی‌شود.")
            }
            val nonce = ByteArray(32)
            input.readFully(nonce)
            val length = input.readInt()
            if (length !in 1..MAX_PUBLIC_KEY_BYTES) {
                throw SecurityException("طول کلید عمومی دستگاه مقابل نامعتبر است.")
            }
            val publicKey = ByteArray(length)
            input.readFully(publicKey)
            return nonce to publicKey
        }

        internal fun createPairAuthenticationProof(
            pairingSecret: ByteArray,
            transcript: ByteArray,
            role: String
        ): ByteArray {
            require(pairingSecret.size == 32) { "A paired Wi-Fi key must contain exactly 256 bits." }
            require(role == "client" || role == "server") { "The secure-session role must be client or server." }
            return hmac(
                pairingSecret,
                transcript + "|$role".toByteArray(StandardCharsets.US_ASCII)
            )
        }

        private fun hmac(key: ByteArray, data: ByteArray): ByteArray {
            val mac = Mac.getInstance("HmacSHA256")
            mac.init(SecretKeySpec(key, "HmacSHA256"))
            return mac.doFinal(data)
        }

        private fun hkdfExpand(prk: ByteArray, info: ByteArray, length: Int): ByteArray {
            val result = ByteArrayOutputStream(length)
            var previous = ByteArray(0)
            var counter = 1
            while (result.size() < length) {
                previous = hmac(prk, previous + info + byteArrayOf(counter.toByte()))
                result.write(previous)
                counter++
            }
            return result.toByteArray().copyOf(length)
        }

        private fun nonce(prefix: ByteArray, sequence: Long): ByteArray =
            ByteBuffer.allocate(12).order(ByteOrder.BIG_ENDIAN)
                .put(prefix).putLong(sequence).array()

        private fun sequenceBytes(sequence: Long): ByteArray =
            ByteBuffer.allocate(8).order(ByteOrder.BIG_ENDIAN).putLong(sequence).array()

        private class AeadInput(
            private val source: DataInputStream,
            private val key: ByteArray,
            private val noncePrefix: ByteArray
        ) : InputStream() {
            private var sequence = 0L
            private var clear = ByteArray(0)
            private var position = 0

            override fun read(): Int {
                val one = ByteArray(1)
                val count = read(one, 0, 1)
                return if (count < 0) -1 else one[0].toInt() and 0xff
            }

            override fun read(buffer: ByteArray, offset: Int, length: Int): Int {
                if (offset < 0 || length < 0 || length > buffer.size - offset) {
                    throw IndexOutOfBoundsException()
                }
                if (length == 0) return 0
                if (position >= clear.size && !loadRecord()) return -1
                val count = minOf(length, clear.size - position)
                System.arraycopy(clear, position, buffer, offset, count)
                position += count
                return count
            }

            private fun loadRecord(): Boolean {
                val first = source.read()
                if (first < 0) return false
                val remaining = ByteArray(3)
                source.readFully(remaining)
                val encryptedLength = (first shl 24) or
                    ((remaining[0].toInt() and 0xff) shl 16) or
                    ((remaining[1].toInt() and 0xff) shl 8) or
                    (remaining[2].toInt() and 0xff)
                if (encryptedLength !in (GCM_TAG_BYTES + 1)..(MAX_RECORD_BYTES + GCM_TAG_BYTES)) {
                    throw SecurityException("بسته رمزنگاری‌شده اندازه نامعتبر دارد.")
                }
                val encrypted = ByteArray(encryptedLength)
                source.readFully(encrypted)
                if (sequence == Long.MAX_VALUE) throw SecurityException("شمارنده بسته‌ها تمام شده است.")

                val cipher = Cipher.getInstance("AES/GCM/NoPadding")
                cipher.init(
                    Cipher.DECRYPT_MODE,
                    SecretKeySpec(key, "AES"),
                    GCMParameterSpec(128, nonce(noncePrefix, sequence))
                )
                cipher.updateAAD(sequenceBytes(sequence))
                clear = cipher.doFinal(encrypted)
                sequence++
                position = 0
                return true
            }

            override fun close() {
                key.fill(0)
                noncePrefix.fill(0)
                clear.fill(0)
                source.close()
            }
        }

        private class AeadOutput(
            private val destination: DataOutputStream,
            private val key: ByteArray,
            private val noncePrefix: ByteArray
        ) : OutputStream() {
            private var sequence = 0L

            override fun write(value: Int) {
                write(byteArrayOf(value.toByte()), 0, 1)
            }

            override fun write(buffer: ByteArray, offset: Int, length: Int) {
                if (offset < 0 || length < 0 || length > buffer.size - offset) {
                    throw IndexOutOfBoundsException()
                }
                var consumed = 0
                while (consumed < length) {
                    if (sequence == Long.MAX_VALUE) throw SecurityException("شمارنده بسته‌ها تمام شده است.")
                    val count = minOf(MAX_RECORD_BYTES, length - consumed)
                    val cipher = Cipher.getInstance("AES/GCM/NoPadding")
                    cipher.init(
                        Cipher.ENCRYPT_MODE,
                        SecretKeySpec(key, "AES"),
                        GCMParameterSpec(128, nonce(noncePrefix, sequence))
                    )
                    cipher.updateAAD(sequenceBytes(sequence))
                    val clear = buffer.copyOfRange(offset + consumed, offset + consumed + count)
                    val encrypted = cipher.doFinal(clear)
                    destination.writeInt(encrypted.size)
                    destination.write(encrypted)
                    sequence++
                    consumed += count
                }
            }

            override fun flush() {
                destination.flush()
            }

            override fun close() {
                key.fill(0)
                noncePrefix.fill(0)
                destination.close()
            }
        }
    }
}
