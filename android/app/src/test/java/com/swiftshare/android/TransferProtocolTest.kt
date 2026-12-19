package com.swiftshare.android

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.InvalidObjectException

class TransferProtocolTest {
    @Test
    fun headerRoundTripsWithSha256() {
        val digest = ByteArray(32) { it.toByte() }
        val bytes = ByteArrayOutputStream()
        TransferProtocol.writeHeader(DataOutputStream(bytes), "report.pdf", 123456L, digest)

        val decoded = TransferProtocol.readHeader(DataInputStream(ByteArrayInputStream(bytes.toByteArray())))
        assertEquals("report.pdf", decoded.fileName)
        assertEquals(123456L, decoded.fileSize)
        assertArrayEquals(digest, decoded.sha256)
    }

    @Test
    fun filenamePathsAreReducedToBasename() {
        val digest = ByteArray(32)
        val bytes = ByteArrayOutputStream()
        TransferProtocol.writeHeader(DataOutputStream(bytes), "../folder/report.txt", 0L, digest)
        val decoded = TransferProtocol.readHeader(DataInputStream(ByteArrayInputStream(bytes.toByteArray())))
        assertEquals("report.txt", decoded.fileName)
    }

    @Test
    fun longUnicodeFilenameIsLimitedByUtf8BytesWithoutSplittingCharacters() {
        val longName = "م".repeat(140) + ".pdf"
        val safeName = TransferProtocol.sanitizeFileName(longName)
        assertTrue(safeName.toByteArray(Charsets.UTF_8).size <= 255)
        assertEquals(safeName, String(safeName.toByteArray(Charsets.UTF_8), Charsets.UTF_8))

        val bytes = ByteArrayOutputStream()
        TransferProtocol.writeHeader(DataOutputStream(bytes), longName, 0L, ByteArray(32))
        val decoded = TransferProtocol.readHeader(DataInputStream(ByteArrayInputStream(bytes.toByteArray())))
        assertEquals(safeName, decoded.fileName)
    }

    @Test
    fun unsupportedProtocolVersionIsRejected() {
        val bytes = ByteArrayOutputStream()
        val output = DataOutputStream(bytes)
        output.write(byteArrayOf(83, 87, 70, 84))
        output.writeInt(1)
        output.writeLong(0)
        output.writeInt(1)
        output.writeByte(65)
        output.write(ByteArray(32))

        assertThrows(InvalidObjectException::class.java) {
            TransferProtocol.readHeader(DataInputStream(ByteArrayInputStream(bytes.toByteArray())))
        }
    }

    @Test
    fun oversizedFileIsRejectedBeforeTransfer() {
        assertThrows(IllegalArgumentException::class.java) {
            TransferProtocol.writeHeader(DataOutputStream(ByteArrayOutputStream()), "large.bin",
                TransferProtocol.MAX_FILE_SIZE + 1, ByteArray(32))
        }
    }
}
