package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Test
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

class WifiSecureSessionTest {
    @Test
    fun rejectsLegacyPlaintextPeerWithoutFallback() {
        val listener = ServerSocket(0)
        val executor = Executors.newSingleThreadExecutor()
        try {
            val serverFuture = executor.submit {
                listener.accept().use { accepted ->
                    accepted.getOutputStream().apply {
                        write(byteArrayOf(83, 87, 70, 84)) // Legacy SWFT file-frame magic.
                        flush()
                    }
                }
            }
            Socket("127.0.0.1", listener.localPort).use { client ->
                client.soTimeout = 5_000
                org.junit.Assert.assertThrows(SecurityException::class.java) {
                    WifiSecureSession.establish(client, initiator = true)
                }
            }
            serverFuture.get(5, TimeUnit.SECONDS)
        } finally {
            listener.close()
            executor.shutdownNow()
        }
    }

    @Test
    fun peersDeriveTheSameCodeAndExchangeEncryptedRecordsInBothDirections() {
        val listener = ServerSocket(0)
        val executor = Executors.newSingleThreadExecutor()
        var clientSocket: Socket? = null
        var serverSocket: Socket? = null
        try {
            val serverFuture = executor.submit<Pair<Socket, WifiSecureSession>> {
                val accepted = listener.accept()
                accepted.soTimeout = 5_000
                accepted to WifiSecureSession.establish(accepted, initiator = false)
            }

            clientSocket = Socket("127.0.0.1", listener.localPort).apply { soTimeout = 5_000 }
            val clientSession = WifiSecureSession.establish(clientSocket!!, initiator = true)
            val serverResult = serverFuture.get(10, TimeUnit.SECONDS)
            serverSocket = serverResult.first
            val serverSession = serverResult.second

            assertEquals(clientSession.verificationCode, serverSession.verificationCode)
            assertEquals(8, clientSession.verificationCode.length)

            val message = "encrypted Android to Windows payload".toByteArray(Charsets.UTF_8)
            clientSession.output.write(message)
            clientSession.output.flush()
            val received = ByteArray(message.size)
            var offset = 0
            while (offset < received.size) {
                val count = serverSession.input.read(received, offset, received.size - offset)
                check(count > 0) { "Encrypted peer stream ended early." }
                offset += count
            }
            assertArrayEquals(message, received)

            val reply = "encrypted Windows to Android acknowledgement".toByteArray(Charsets.UTF_8)
            serverSession.output.write(reply)
            serverSession.output.flush()
            val returned = ByteArray(reply.size)
            offset = 0
            while (offset < returned.size) {
                val count = clientSession.input.read(returned, offset, returned.size - offset)
                check(count > 0) { "Encrypted reply stream ended early." }
                offset += count
            }
            assertArrayEquals(reply, returned)
        } finally {
            try { clientSocket?.close() } catch (_: Exception) { }
            try { serverSocket?.close() } catch (_: Exception) { }
            try { listener.close() } catch (_: Exception) { }
            executor.shutdownNow()
        }
    }
}
