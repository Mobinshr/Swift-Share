package com.swiftshare.android

import java.io.Closeable
import java.io.InputStream
import java.io.OutputStream
import java.net.Socket

/**
 * Plain TCP stream for the current compatibility diagnostic release.
 *
 * No key exchange, pairing-key authentication, encryption, or encrypted record
 * framing is performed here. The paired-device UI and per-file approval remain
 * application-level checks; they do not make this transport confidential.
 */
internal class WifiPlainSession private constructor(
    private val socket: Socket
) : Closeable {
    val input: InputStream = socket.getInputStream()
    val output: OutputStream = socket.getOutputStream()

    override fun close() {
        socket.close()
    }

    companion object {
        const val IO_BUFFER_SIZE_BYTES = 64 * 1024

        fun open(socket: Socket): WifiPlainSession {
            require(socket.isConnected && !socket.isClosed) {
                "سوکت Wi-Fi پیش از باز کردن جریان آماده نیست."
            }
            return WifiPlainSession(socket)
        }
    }
}
