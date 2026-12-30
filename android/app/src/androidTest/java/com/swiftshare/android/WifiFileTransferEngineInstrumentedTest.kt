package com.swiftshare.android

import android.content.ContentResolver
import android.content.Context
import android.os.Environment
import android.provider.MediaStore
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.DataOutputStream
import java.security.MessageDigest
import java.util.UUID

@RunWith(AndroidJUnit4::class)
class WifiFileTransferEngineInstrumentedTest {
    private val context: Context
        get() = InstrumentationRegistry.getInstrumentation().targetContext

    @Test
    fun receivePublishesOnlyVerifiedMediaStoreDownloadAndAcknowledgesIt() = runBlocking(Dispatchers.IO) {
        val name = uniqueName()
        val payload = ByteArray(48 * 1024) { (it % 239).toByte() }
        val request = transferFrame(name, payload, MessageDigest.getInstance("SHA-256").digest(payload))
        val acknowledgement = ByteArrayOutputStream()
        var receivedUri: android.net.Uri? = null

        try {
            val received = WifiFileTransferEngine(context) { }.receive(
                ByteArrayInputStream(request),
                acknowledgement
            )
            receivedUri = received.uri

            assertEquals(name, received.fileName)
            assertEquals(payload.size.toLong(), received.fileSize)
            assertArrayEquals(payload, context.contentResolver.openInputStream(received.uri)!!.use { it.readBytes() })
            assertEquals(1, acknowledgement.size())
            assertEquals(TransferProtocol.ACK_OK, acknowledgement.toByteArray().single().toInt() and 0xff)

            context.contentResolver.query(
                received.uri,
                arrayOf(MediaStore.Downloads.IS_PENDING),
                null,
                null,
                null
            )?.use { cursor ->
                assertTrue(cursor.moveToFirst())
                assertEquals(0, cursor.getInt(0))
            } ?: throw AssertionError("The committed MediaStore download could not be queried.")
        } finally {
            receivedUri?.let { context.contentResolver.delete(it, null, null) }
            assertEquals(0, countByName(context.contentResolver, name))
        }
    }

    @Test
    fun invalidDigestDeletesPendingMediaStoreDownloadAndDoesNotAcknowledge() {
        val name = uniqueName()
        val payload = "digest-mismatch-regression".toByteArray()
        val wrongDigest = MessageDigest.getInstance("SHA-256").digest(payload).also {
            it[0] = (it[0].toInt() xor 0xff).toByte()
        }
        val request = transferFrame(name, payload, wrongDigest)
        val acknowledgement = ByteArrayOutputStream()

        assertThrows(IllegalStateException::class.java) {
            runBlocking(Dispatchers.IO) {
                WifiFileTransferEngine(context) { }.receive(
                    ByteArrayInputStream(request),
                    acknowledgement
                )
            }
        }

        assertEquals(0, acknowledgement.size())
        assertEquals(0, countByName(context.contentResolver, name))
    }

    private fun transferFrame(name: String, payload: ByteArray, digest: ByteArray): ByteArray =
        ByteArrayOutputStream().also { bytes ->
            DataOutputStream(bytes).use { output ->
                TransferProtocol.writeHeader(output, name, payload.size.toLong(), digest)
                output.write(payload)
            }
        }.toByteArray()

    private fun uniqueName(): String = "swift-share-it-" + UUID.randomUUID().toString() + ".bin"

    private fun countByName(resolver: ContentResolver, name: String): Int {
        val selection = "${MediaStore.MediaColumns.DISPLAY_NAME}=? AND ${MediaStore.MediaColumns.RELATIVE_PATH}=?"
        val arguments = arrayOf(name, Environment.DIRECTORY_DOWNLOADS + "/Swift Share")
        return resolver.query(
            MediaStore.Downloads.EXTERNAL_CONTENT_URI,
            arrayOf(MediaStore.MediaColumns._ID),
            selection,
            arguments,
            null
        )?.use { it.count } ?: 0
    }
}
