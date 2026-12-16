package com.swiftshare.android

import android.webkit.MimeTypeMap
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.HostnameVerifier

/** LocalSend v2.2 send flow: prepare-upload, then one streamed upload per file. */
internal object LocalSendTransferClient {
    suspend fun sendFile(
        peer: LocalSendDiscoveredDevice,
        localInfo: LocalSendDeviceInfo,
        identity: LocalSendTlsIdentity,
        file: File,
        onProgress: (Float) -> Unit
    ) = withContext(Dispatchers.IO) {
        require(file.isFile && file.canRead()) { "فایل برای ارسال در دسترس نیست." }
        val fileId = java.util.UUID.randomUUID().toString().replace("-", "")
        val digest = java.security.MessageDigest.getInstance("SHA-256")
        file.inputStream().buffered(128 * 1024).use { input ->
            val buffer = ByteArray(128 * 1024)
            while (true) {
                currentCoroutineContext().ensureActive()
                val count = input.read(buffer)
                if (count < 0) break
                digest.update(buffer, 0, count)
            }
        }
        val sha256 = digest.digest().joinToString("") { "%02x".format(it) }
        val extension = file.extension.lowercase()
        val metadata = LocalSendFileInfo(
            id = fileId,
            fileName = file.name,
            size = file.length(),
            fileType = MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension) ?: "application/octet-stream",
            sha256 = sha256
        )
        val request = LocalSendPrepareUploadRequest(localInfo, mapOf(fileId to metadata))
        val base = "${peer.protocol}://${peer.host}:${peer.port}"
        val preparationConnection = openConnection(
            URL(base + LocalSendProtocol.PREPARE_UPLOAD), identity, peer.fingerprint
        )
        var sessionId: String? = null
        try {
            preparationConnection.requestMethod = "POST"
            preparationConnection.doOutput = true
            preparationConnection.setRequestProperty("Content-Type", "application/json; charset=utf-8")
            val body = request.toJson().toString().toByteArray(Charsets.UTF_8)
            preparationConnection.setFixedLengthStreamingMode(body.size)
            preparationConnection.outputStream.use { it.write(body) }
            val prepareCode = preparationConnection.responseCode
            if (prepareCode == 204) return@withContext
            check(prepareCode in 200..299) {
                "دستگاه مقصد درخواست ارسال را نپذیرفت (HTTP $prepareCode)."
            }
            val responseBody = preparationConnection.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }
            val prepared = LocalSendPrepareUploadResponse.fromJson(JSONObject(responseBody))
                ?: throw IllegalStateException("پاسخ آماده‌سازی LocalSend معتبر نیست.")
            val token = prepared.files[fileId]
                ?: throw IllegalStateException("توکن بارگذاری برای فایل صادر نشد.")
            sessionId = prepared.sessionId

            val uploadUrl = URL(
                base + LocalSendProtocol.UPLOAD +
                    "?sessionId=" + java.net.URLEncoder.encode(prepared.sessionId, "UTF-8") +
                    "&fileId=" + java.net.URLEncoder.encode(fileId, "UTF-8") +
                    "&token=" + java.net.URLEncoder.encode(token, "UTF-8")
            )
            val uploadConnection = openConnection(uploadUrl, identity, peer.fingerprint)
            try {
                uploadConnection.requestMethod = "POST"
                uploadConnection.doOutput = true
                uploadConnection.setRequestProperty("Content-Type", metadata.fileType)
                uploadConnection.setFixedLengthStreamingMode(file.length())
                file.inputStream().buffered(128 * 1024).use { input ->
                    uploadConnection.outputStream.buffered(128 * 1024).use { output ->
                        val buffer = ByteArray(128 * 1024)
                        var sent = 0L
                        while (true) {
                            currentCoroutineContext().ensureActive()
                            val count = input.read(buffer)
                            if (count < 0) break
                            output.write(buffer, 0, count)
                            sent += count
                            onProgress(if (file.length() == 0L) 1f else
                                (sent.toDouble() / file.length()).toFloat().coerceIn(0f, 1f))
                        }
                        output.flush()
                        check(sent == file.length()) { "اندازه فایل هنگام ارسال تغییر کرد." }
                    }
                }
                val uploadCode = uploadConnection.responseCode
                check(uploadCode in 200..299) {
                    "مقصد صحت فایل را تأیید نکرد (HTTP $uploadCode)."
                }
                onProgress(1f)
            } finally {
                uploadConnection.disconnect()
            }
        } catch (error: Exception) {
            if (sessionId != null) {
                runCatching {
                    val cancel = openConnection(
                        URL(base + LocalSendProtocol.CANCEL + "?sessionId=" +
                            java.net.URLEncoder.encode(sessionId, "UTF-8")),
                        identity, peer.fingerprint
                    )
                    cancel.requestMethod = "POST"
                    cancel.responseCode
                    cancel.disconnect()
                }
            }
            throw error
        } finally {
            preparationConnection.disconnect()
        }
    }

    private fun openConnection(url: URL, identity: LocalSendTlsIdentity, expectedFingerprint: String): HttpURLConnection {
        val connection = url.openConnection() as HttpURLConnection
        connection.connectTimeout = 12_000
        connection.readTimeout = 120_000
        connection.setRequestProperty("Connection", "close")
        if (connection is HttpsURLConnection) {
            connection.sslSocketFactory = identity.createClientSslContext(expectedFingerprint).socketFactory
            connection.hostnameVerifier = HostnameVerifier { _, _ -> true }
        }
        return connection
    }
}
