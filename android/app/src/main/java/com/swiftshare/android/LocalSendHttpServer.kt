package com.swiftshare.android

import android.content.ContentValues
import android.content.Context
import android.net.Uri
import android.provider.MediaStore
import android.os.Environment
import android.webkit.MimeTypeMap
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.InputStream
import java.io.OutputStream
import java.net.InetAddress
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import javax.net.ssl.SSLServerSocket
import javax.net.ssl.SSLSocket

/** LocalSend v2.2 HTTPS upload API with explicit incoming-file approval and streamed writes. */
internal class LocalSendHttpServer(
    context: Context,
    private val identity: LocalSendTlsIdentity,
    private val localInfo: LocalSendDeviceInfo,
    private val approveIncoming: suspend (String, List<LocalSendFileInfo>) -> Boolean,
    private val onFileReceived: (String) -> Unit
) : AutoCloseable {
    private data class IncomingFile(val metadata: LocalSendFileInfo, val token: String)
    private data class IncomingSession(
        val remoteAddress: InetAddress,
        val files: ConcurrentHashMap<String, IncomingFile>
    )

    private val appContext = context.applicationContext
    private val serverSocket: SSLServerSocket = identity.createServerSocket(LocalSendProtocol.DEFAULT_PORT)
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val sessions = ConcurrentHashMap<String, IncomingSession>()
    private var acceptJob: Job? = null
    @Volatile private var closed = false

    fun start() {
        check(!closed)
        if (acceptJob?.isActive == true) return
        acceptJob = scope.launch {
            while (isActive && !closed) {
                try {
                    val client = serverSocket.accept() as SSLSocket
                    launch { handleClient(client) }
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (error: Exception) {
                    if (!closed) DiagnosticLogger.error("LocalSend HTTP", "HTTPS accept failed.", error)
                }
            }
        }
    }

    private suspend fun handleClient(socket: SSLSocket) {
        socket.use { client ->
            try {
                withContext(Dispatchers.IO) {
                    client.soTimeout = 120_000
                    client.startHandshake()
                }
                val input = BufferedInputStream(client.inputStream)
                val output = client.outputStream
                val requestLine = readLine(input) ?: return
                val parts = requestLine.split(' ', limit = 3)
                if (parts.size != 3 || !parts[2].startsWith("HTTP/1.")) {
                    respond(output, 400, "Bad Request")
                    return
                }
                val headers = readHeaders(input)
                val uri = java.net.URI(parts[1])
                val remoteAddress = client.inetAddress
                when ("${parts[0].uppercase()} ${uri.path}") {
                    "POST ${LocalSendProtocol.REGISTER}" -> handleRegister(input, output, headers)
                    "POST ${LocalSendProtocol.PREPARE_UPLOAD}" ->
                        handlePrepareUpload(input, output, headers, remoteAddress)
                    "POST ${LocalSendProtocol.UPLOAD}" ->
                        handleUpload(input, output, headers, uri, remoteAddress)
                    "POST ${LocalSendProtocol.CANCEL}" -> {
                        parseQuery(uri.rawQuery)["sessionId"]?.let(sessions::remove)
                        respond(output, 200, "OK")
                    }
                    "GET ${LocalSendProtocol.INFO}" ->
                        respondJson(output, 200, localInfo.toRegisterJson().toString())
                    else -> respond(output, 404, "Not Found")
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                if (!closed) DiagnosticLogger.error("LocalSend HTTP", "Request was rejected.", error)
                runCatching { respond(client.outputStream, 500, "Internal Server Error") }
            }
        }
    }

    private suspend fun handleRegister(
        input: InputStream,
        output: OutputStream,
        headers: Map<String, String>
    ) {
        val body = readBody(input, headers, MAX_METADATA_BYTES)
        val remote = LocalSendDeviceInfo.parseRegisterResponse(body.toString(Charsets.UTF_8))
        if (remote == null) {
            respond(output, 400, "Bad Request")
            return
        }
        respondJson(output, 200, localInfo.toRegisterJson().toString())
    }

    private suspend fun handlePrepareUpload(
        input: InputStream,
        output: OutputStream,
        headers: Map<String, String>,
        remoteAddress: InetAddress
    ) {
        val body = readBody(input, headers, MAX_METADATA_BYTES)
        val root = runCatching { JSONObject(body.toString(Charsets.UTF_8)) }.getOrNull()
        val remoteInfo = root?.optJSONObject("info")?.let {
            LocalSendDeviceInfo.parseRegisterResponse(it.toString())
        }
        val filesObject = root?.optJSONObject("files")
        val files = linkedMapOf<String, LocalSendFileInfo>()
        if (remoteInfo == null || filesObject == null || filesObject.length() !in 1..100) {
            respond(output, 400, "Bad Request")
            return
        }
        val iterator = filesObject.keys()
        while (iterator.hasNext()) {
            val key = iterator.next()
            val item = filesObject.optJSONObject(key) ?: run {
                respond(output, 400, "Bad Request")
                return
            }
            val metadata = LocalSendFileInfo.fromJson(item)
            if (metadata == null || metadata.id != key || metadata.size > TransferProtocol.MAX_FILE_SIZE) {
                respond(output, 400, "Bad Request")
                return
            }
            files[key] = metadata
        }

        val approved = approveIncoming(remoteInfo.alias, files.values.toList())
        if (!approved) {
            respond(output, 403, "Forbidden")
            return
        }

        val tokens = JSONObject()
        val sessionFiles = ConcurrentHashMap<String, IncomingFile>()
        files.forEach { (id, metadata) ->
            val tokenBytes = ByteArray(24).also { SecureRandom().nextBytes(it) }
            val token = tokenBytes.joinToString("") { "%02X".format(it) }
            tokens.put(id, token)
            sessionFiles[id] = IncomingFile(metadata, token)
        }
        val sessionId = UUID.randomUUID().toString().replace("-", "")
        sessions[sessionId] = IncomingSession(remoteAddress, sessionFiles)
        respondJson(output, 200, JSONObject().put("sessionId", sessionId).put("files", tokens).toString())
    }

    private suspend fun handleUpload(
        input: InputStream,
        output: OutputStream,
        headers: Map<String, String>,
        uri: java.net.URI,
        remoteAddress: InetAddress
    ) {
        val query = parseQuery(uri.rawQuery)
        val sessionId = query["sessionId"]
        val fileId = query["fileId"]
        val token = query["token"]
        val session = sessionId?.let(sessions::get)
        val incoming = fileId?.let { session?.files?.get(it) }
        if (session == null || incoming == null ||
            !session.remoteAddress.address.contentEquals(remoteAddress.address) ||
            token == null || !constantTimeEquals(incoming.token, token)
        ) {
            respond(output, 403, "Forbidden")
            return
        }

        val contentLength = headers["content-length"]?.toLongOrNull()
        if (contentLength == null || contentLength != incoming.metadata.size ||
            contentLength < 0L || contentLength > TransferProtocol.MAX_FILE_SIZE
        ) {
            respond(output, 400, "Bad Request")
            return
        }

        val temp = File.createTempFile("localsend-", ".part", appContext.cacheDir)
        try {
            val digest = MessageDigest.getInstance("SHA-256")
            FileOutputStream(temp).use { fileOutput ->
                val buffer = ByteArray(128 * 1024)
                var remaining = contentLength
                while (remaining > 0) {
                    val wanted = minOf(buffer.size.toLong(), remaining).toInt()
                    val count = input.read(buffer, 0, wanted)
                    if (count < 0) throw java.io.EOFException("Upload ended before its declared size.")
                    fileOutput.write(buffer, 0, count)
                    digest.update(buffer, 0, count)
                    remaining -= count
                }
                fileOutput.fd.sync()
            }

            val expectedHash = incoming.metadata.sha256
            val actualHash = digest.digest().joinToString("") { "%02x".format(it) }
            if (expectedHash != null && !actualHash.equals(expectedHash, ignoreCase = true)) {
                respond(output, 422, "Unprocessable Content")
                return
            }

            publishToDownloads(temp, incoming.metadata)
            session.files.remove(fileId)
            if (session.files.isEmpty()) sessions.remove(sessionId)
            onFileReceived(incoming.metadata.fileName)
            DiagnosticLogger.info("LocalSend HTTP", "Verified and stored incoming file: ${incoming.metadata.fileName}")
            respond(output, 200, "OK")
        } finally {
            temp.delete()
        }
    }

    private fun publishToDownloads(temp: File, metadata: LocalSendFileInfo): Uri {
        val safeName = sanitizeFileName(metadata.fileName)
        val extension = safeName.substringAfterLast('.', "").lowercase()
        val mime = metadata.fileType.takeIf { it.isNotBlank() }
            ?: MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension)
            ?: "application/octet-stream"
        val values = ContentValues().apply {
            put(MediaStore.Downloads.DISPLAY_NAME, safeName)
            put(MediaStore.Downloads.MIME_TYPE, mime)
            put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Swift Share")
            put(MediaStore.Downloads.IS_PENDING, 1)
        }
        val destination = appContext.contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
            ?: throw IllegalStateException("Could not create the destination file.")
        try {
            appContext.contentResolver.openOutputStream(destination).use { output ->
                val sink = requireNotNull(output) { "The destination stream is unavailable." }
                FileInputStream(temp).use { source -> source.copyTo(sink, 128 * 1024) }
                sink.flush()
            }
            val completed = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
            check(appContext.contentResolver.update(destination, completed, null, null) == 1) {
                "Could not finalize the received file."
            }
            return destination
        } catch (error: Exception) {
            appContext.contentResolver.delete(destination, null, null)
            throw error
        }
    }

    private fun readHeaders(input: InputStream): Map<String, String> {
        val headers = linkedMapOf<String, String>()
        var total = 0
        while (true) {
            val line = readLine(input) ?: throw java.io.EOFException("Incomplete HTTP headers.")
            total += line.length + 2
            require(total <= MAX_HEADER_BYTES) { "HTTP headers are too large." }
            if (line.isEmpty()) return headers
            val separator = line.indexOf(':')
            require(separator > 0) { "Malformed HTTP header." }
            headers[line.substring(0, separator).trim().lowercase()] =
                line.substring(separator + 1).trim()
        }
    }

    private fun readLine(input: InputStream): String? {
        val bytes = ByteArrayOutputStream()
        while (bytes.size() <= MAX_HEADER_BYTES) {
            val value = input.read()
            if (value < 0) return if (bytes.size() == 0) null else bytes.toString(Charsets.US_ASCII.name())
            if (value == 10) return bytes.toString(Charsets.US_ASCII.name()).trimEnd('\r')
            bytes.write(value)
        }
        throw IllegalArgumentException("HTTP line is too long.")
    }

    private fun readBody(input: InputStream, headers: Map<String, String>, maxBytes: Int): ByteArray {
        val length = headers["content-length"]?.toLongOrNull()
            ?: throw IllegalArgumentException("Missing HTTP content length.")
        require(length in 0..maxBytes.toLong()) { "HTTP body size is invalid." }
        val bytes = ByteArray(length.toInt())
        var offset = 0
        while (offset < bytes.size) {
            val count = input.read(bytes, offset, bytes.size - offset)
            if (count < 0) throw java.io.EOFException("HTTP request body was interrupted.")
            offset += count
        }
        return bytes
    }

    private fun parseQuery(query: String?): Map<String, String> =
        query.orEmpty().split('&').mapNotNull { part ->
            val index = part.indexOf('=')
            if (index <= 0) null
            else java.net.URLDecoder.decode(part.substring(0, index), "UTF-8") to
                java.net.URLDecoder.decode(part.substring(index + 1), "UTF-8")
        }.toMap()

    private fun constantTimeEquals(left: String, right: String): Boolean =
        MessageDigest.isEqual(left.toByteArray(Charsets.UTF_8), right.toByteArray(Charsets.UTF_8))

    private fun sanitizeFileName(value: String): String =
        value.substringAfterLast('/').substringAfterLast('\\')
            .filter { it.code >= 32 && it !in "<>:\"/\\|?*" }
            .trim().trim('.').take(180).ifBlank { "received-file" }

    private fun respondJson(output: OutputStream, status: Int, body: String) =
        respond(output, status, if (status == 200) "OK" else "Bad Request", body, "application/json; charset=utf-8")

    private fun respond(output: OutputStream, status: Int, reason: String, body: String = "", contentType: String = "text/plain; charset=utf-8") {
        val bytes = body.toByteArray(Charsets.UTF_8)
        val header = "HTTP/1.1 $status $reason\r\nContent-Type: $contentType\r\nContent-Length: ${bytes.size}\r\nConnection: close\r\n\r\n"
            .toByteArray(Charsets.US_ASCII)
        output.write(header)
        if (bytes.isNotEmpty()) output.write(bytes)
        output.flush()
    }

    override fun close() {
        if (closed) return
        closed = true
        acceptJob?.cancel()
        try { serverSocket.close() } catch (_: Exception) { }
        sessions.clear()
        scope.cancel()
    }

    companion object {
        private const val MAX_HEADER_BYTES = 16 * 1024
        private const val MAX_METADATA_BYTES = 2 * 1024 * 1024
    }
}
