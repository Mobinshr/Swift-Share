package com.swiftshare.android

import android.annotation.SuppressLint
import android.content.ContentValues
import android.content.Context
import android.net.Uri
import android.os.Environment
import android.os.StatFs
import android.os.SystemClock
import android.provider.MediaStore
import android.provider.OpenableColumns
import android.webkit.MimeTypeMap
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.InputStream
import java.io.OutputStream
import java.security.MessageDigest

internal data class PreparedTransferFile(
    val uri: Uri,
    val name: String,
    val size: Long,
    val sha256: ByteArray,
    val mimeType: String
)

internal data class ReceivedTransferFile(
    val uri: Uri,
    val fileName: String,
    val fileSize: Long,
    val mimeType: String
)

internal data class ReceivedShareItem(
    val name: String,
    val mimeType: String,
    val sizeBytes: Long,
    val uri: Uri,
    val senderName: String,
    val receivedAt: String
)

/** Owns Android content-provider reads and transactional Downloads writes. */
internal class WifiFileTransferEngine(
    context: Context,
    private val onProgress: (Float) -> Unit
) {
    private val resolver = context.applicationContext.contentResolver

    suspend fun prepare(uri: Uri): PreparedTransferFile {
        val coroutineContext = currentCoroutineContext()
        var name = "shared-file"
        resolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { cursor ->
            if (cursor.moveToFirst()) {
                val nameIndex = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (nameIndex >= 0) name = cursor.getString(nameIndex) ?: name
            }
        }

        coroutineContext.ensureActive()
        val digest = MessageDigest.getInstance("SHA-256")
        var total = 0L
        resolver.openInputStream(uri).use { input ->
            requireNotNull(input) { "فایل قابل خواندن نیست." }
            val buffer = ByteArray(128 * 1024)
            while (true) {
                coroutineContext.ensureActive()
                val count = input.read(buffer)
                if (count < 0) break
                total += count
                require(total <= TransferProtocol.MAX_FILE_SIZE) { "اندازه فایل پشتیبانی نمی‌شود." }
                digest.update(buffer, 0, count)
            }
        }
        coroutineContext.ensureActive()
        val safeName = TransferProtocol.sanitizeFileName(name)
        val extension = safeName.substringAfterLast('.', "").lowercase()
        val providerMimeType = resolver.getType(uri)
            ?.substringBefore(';')
            ?.trim()
            ?.lowercase()
            ?.takeIf { it.contains('/') && it != "application/octet-stream" }
        val fallbackMimeType = MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension)
        val mimeType = providerMimeType ?: fallbackMimeType ?: "application/octet-stream"
        return PreparedTransferFile(uri, safeName, total, digest.digest(), mimeType)
    }

    @SuppressLint("MissingPermission")
    suspend fun receive(inputStream: InputStream, outputStream: OutputStream): ReceivedTransferFile {
        val input = DataInputStream(BufferedInputStream(inputStream, WifiPlainSession.IO_BUFFER_SIZE_BYTES))
        val header = TransferProtocol.readHeader(input)
        val extension = header.fileName.substringAfterLast('.', "").lowercase()
        val mimeType = MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension)
            ?: "application/octet-stream"
        val minimumFreeSpace = 16L * 1024L * 1024L
        val availableBytes = StatFs(Environment.getExternalStorageDirectory().absolutePath).availableBytes
        require(availableBytes >= header.fileSize + minimumFreeSpace) {
            "فضای خالی کافی برای دریافت فایل وجود ندارد."
        }

        val values = ContentValues().apply {
            put(MediaStore.Downloads.DISPLAY_NAME, header.fileName)
            put(MediaStore.Downloads.MIME_TYPE, mimeType)
            put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Swift Share")
            put(MediaStore.Downloads.IS_PENDING, 1)
        }
        val destination = resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
            ?: throw IllegalStateException("ساخت فایل مقصد ناموفق بود.")

        try {
            val digest = MessageDigest.getInstance("SHA-256")
            resolver.openOutputStream(destination).use { output ->
                requireNotNull(output) { "مسیر ذخیره‌سازی در دسترس نیست." }
                val buffer = ByteArray(64 * 1024)
                var received = 0L
                val progressLimiter = ProgressUpdateLimiter()
                while (received < header.fileSize) {
                    currentCoroutineContext().ensureActive()
                    val wanted = minOf(buffer.size.toLong(), header.fileSize - received).toInt()
                    val count = input.read(buffer, 0, wanted)
                    if (count < 0) throw IllegalStateException("ارتباط پیش از پایان فایل قطع شد.")
                    output.write(buffer, 0, count)
                    digest.update(buffer, 0, count)
                    received += count
                    val value = (received.toDouble() / header.fileSize).toFloat().coerceIn(0f, 1f)
                    if (progressLimiter.shouldUpdate(SystemClock.elapsedRealtime(), force = received == header.fileSize)) {
                        withContext(Dispatchers.Main) { onProgress(value) }
                    }
                }
                output.flush()
            }

            check(MessageDigest.isEqual(header.sha256, digest.digest())) {
                "هش فایل با مقدار اعلام‌شده مطابقت ندارد؛ فایل حذف شد."
            }
            val completed = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
            check(resolver.update(destination, completed, null, null) == 1) {
                "نهایی‌سازی فایل دریافتی ناموفق بود."
            }

            val acknowledgement = DataOutputStream(BufferedOutputStream(outputStream))
            acknowledgement.writeByte(TransferProtocol.ACK_OK)
            acknowledgement.flush()
            withContext(Dispatchers.Main) { onProgress(1f) }
            return ReceivedTransferFile(destination, header.fileName, header.fileSize, mimeType)
        } catch (error: Exception) {
            resolver.delete(destination, null, null)
            throw error
        }
    }
}
