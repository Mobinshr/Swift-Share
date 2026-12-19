package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Test
import java.io.DataInputStream
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

class WifiPlainSessionTest {
    @Test
    fun sendsAndReceivesUnmodifiedPlaintextBytesInBothDirections() {
        val listener = ServerSocket(0)
        val executor = Executors.newSingleThreadExecutor()
        var clientSocket: Socket? = null
        var serverSocket: Socket? = null
        try {
            val serverFuture = executor.submit<Pair<Socket, WifiPlainSession>> {
                val accepted = listener.accept()
                accepted.soTimeout = 5_000
                accepted to WifiPlainSession.open(accepted)
            }
            clientSocket = Socket("127.0.0.1", listener.localPort).apply { soTimeout = 5_000 }
            val clientSession = WifiPlainSession.open(clientSocket!!)
            val serverResult = serverFuture.get(10, TimeUnit.SECONDS)
            serverSocket = serverResult.first
            val serverSession = serverResult.second

            val message = "plain Android to Windows payload".toByteArray()
            clientSession.output.write(message)
            clientSession.output.flush()
            val received = ByteArray(message.size)
            DataInputStream(serverSession.input).readFully(received)
            assertArrayEquals(message, received)

            val reply = "plain Windows to Android reply".toByteArray()
            serverSession.output.write(reply)
            serverSession.output.flush()
            val returned = ByteArray(reply.size)
            DataInputStream(clientSession.input).readFully(returned)
            assertArrayEquals(reply, returned)

            clientSession.close()
            serverSession.close()
        } finally {
            try { clientSocket?.close() } catch (_: Exception) { }
            try { serverSocket?.close() } catch (_: Exception) { }
            try { listener.close() } catch (_: Exception) { }
            executor.shutdownNow()
        }
    }

    @Test
    fun acceptsLegacyPlaintextBytesWithoutAnEncryptionHandshake() {
        val listener = ServerSocket(0)
        val executor = Executors.newSingleThreadExecutor()
        try {
            val serverFuture = executor.submit {
                listener.accept().use { accepted ->
                    accepted.getOutputStream().apply {
                        write(byteArrayOf(83, 87, 70, 84)) // SWFT file-frame magic.
                        flush()
                    }
                }
            }
            Socket("127.0.0.1", listener.localPort).use { client ->
                client.soTimeout = 5_000
                val session = WifiPlainSession.open(client)
                val received = ByteArray(4)
                DataInputStream(session.input).readFully(received)
                assertArrayEquals(byteArrayOf(83, 87, 70, 84), received)
            }
            serverFuture.get(5, TimeUnit.SECONDS)
        } finally {
            listener.close()
            executor.shutdownNow()
        }
    }
}
