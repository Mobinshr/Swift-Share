package com.swiftshare.android

import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.InvalidObjectException
import java.nio.ByteBuffer
import java.nio.charset.CodingErrorAction

internal object TransferProtocol {
    const val VERSION = 2
    const val ACK_OK = 0x06
    const val MAX_FILE_SIZE = 107_374_182_400L
    private const val MAX_NAME_BYTES = 255
    private val MAGIC = byteArrayOf(83, 87, 70, 84)
    private const val SHA256_LENGTH = 32

    data class Header(
        val fileName: String,
        val fileSize: Long,
        val sha256: ByteArray
    )

    fun writeHeader(
        output: DataOutputStream,
        fileName: String,
        fileSize: Long,
        sha256: ByteArray
    ) {
        require(fileSize in 0..MAX_FILE_SIZE) { "اندازه فایل پشتیبانی نمی‌شود." }
        require(sha256.size == SHA256_LENGTH) { "هش فایل نامعتبر است." }
        val safeName = sanitizeFileName(fileName)
        val nameBytes = safeName.toByteArray(Charsets.UTF_8)
        require(nameBytes.isNotEmpty() && nameBytes.size <= MAX_NAME_BYTES) {
            "نام فایل بیش از حد طولانی است."
        }

        output.write(MAGIC)
        output.writeInt(VERSION)
        output.writeLong(fileSize)
        output.writeInt(nameBytes.size)
        output.write(nameBytes)
        output.write(sha256)
    }

    fun readHeader(input: DataInputStream): Header {
        val magic = ByteArray(MAGIC.size)
        input.readFully(magic)
        if (!magic.contentEquals(MAGIC)) throw InvalidObjectException("شناسه پروتکل نامعتبر است.")

        val version = input.readInt()
        if (version != VERSION) throw InvalidObjectException("نسخه پروتکل پشتیبانی نمی‌شود.")

        val fileSize = input.readLong()
        if (fileSize !in 0..MAX_FILE_SIZE) throw InvalidObjectException("اندازه فایل نامعتبر است.")

        val nameLength = input.readInt()
        if (nameLength !in 1..MAX_NAME_BYTES) throw InvalidObjectException("نام فایل نامعتبر است.")

        val nameBytes = ByteArray(nameLength)
        input.readFully(nameBytes)
        val decodedName = Charsets.UTF_8.newDecoder()
            .onMalformedInput(CodingErrorAction.REPORT)
            .onUnmappableCharacter(CodingErrorAction.REPORT)
            .decode(ByteBuffer.wrap(nameBytes))
            .toString()
        val fileName = sanitizeFileName(decodedName)
        if (fileName.isBlank()) throw InvalidObjectException("نام فایل خالی است.")

        val digest = ByteArray(SHA256_LENGTH)
        input.readFully(digest)
        return Header(fileName, fileSize, digest)
    }

    fun sanitizeFileName(value: String): String {
        val cleaned = value.substringAfterLast('/').substringAfterLast('\\')
            .filter { it.code >= 32 && it !in "<>:\"/\\|?*" }
            .trim()
            .trim('.')
        if (cleaned.isBlank()) return "received-file"

        // The wire protocol limits UTF-8 bytes, not UTF-16 characters.
        // Iterate complete Unicode code points so truncation never splits a surrogate pair.
        val safe = StringBuilder()
        var bytes = 0
        var offset = 0
        while (offset < cleaned.length) {
            val codePoint = cleaned.codePointAt(offset)
            val character = String(Character.toChars(codePoint))
            val encodedLength = character.toByteArray(Charsets.UTF_8).size
            if (bytes + encodedLength > MAX_NAME_BYTES) break
            safe.append(character)
            bytes += encodedLength
            offset += Character.charCount(codePoint)
        }
        return safe.toString().ifBlank { "received-file" }
    }
}
