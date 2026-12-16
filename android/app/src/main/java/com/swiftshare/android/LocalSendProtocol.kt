package com.swiftshare.android

import org.json.JSONObject

/**
 * LocalSend Protocol v2.2 wire contract.
 *
 * This file contains DTOs and validation only. Socket, TLS and UI integration
 * live in separate services so the contract can be tested independently.
 */
internal object LocalSendProtocol {
    const val VERSION = "2.2"
    const val MAX_FILE_SIZE = 107_374_182_400L
    const val DEFAULT_PORT = 53317
    const val MULTICAST_ADDRESS = "224.0.0.167"
    const val MULTICAST_PORT = 53317
    const val API_BASE = "/api/localsend/v2"

    const val REGISTER = "$API_BASE/register"
    const val PREPARE_UPLOAD = "$API_BASE/prepare-upload"
    const val UPLOAD = "$API_BASE/upload"
    const val CANCEL = "$API_BASE/cancel"
    const val PREPARE_DOWNLOAD = "$API_BASE/prepare-download"
    const val DOWNLOAD = "$API_BASE/download"
    const val INFO = "$API_BASE/info"

    fun isSupportedProtocol(value: String?): Boolean =
        value == "http" || value == "https"

    fun isSupportedVersion(value: String?): Boolean =
        value?.matches(Regex("""2\.\d+""")) == true

    fun normalizeDeviceType(value: String?): String =
        when (value) {
            "mobile", "desktop", "web", "headless", "server" -> value
            null, "" -> "desktop"
            else -> "desktop"
        }

    fun isValidFingerprint(value: String?): Boolean =
        !value.isNullOrBlank() && value.length <= 256
}

internal data class LocalSendDeviceInfo(
    val alias: String,
    val version: String,
    val fingerprint: String,
    val deviceModel: String? = null,
    val deviceType: String? = null,
    val port: Int? = null,
    val protocol: String? = null,
    val download: Boolean = false,
    val announce: Boolean? = null
) {
    fun toJson(): JSONObject = JSONObject().apply {
        put("alias", alias)
        put("version", version)
        if (deviceModel != null) put("deviceModel", deviceModel)
        if (deviceType != null) put("deviceType", LocalSendProtocol.normalizeDeviceType(deviceType))
        put("fingerprint", fingerprint)
        if (port != null) put("port", port)
        if (protocol != null) put("protocol", protocol)
        put("download", download)
        if (announce != null) put("announce", announce)
    }

    fun toAnnouncementJson(): JSONObject = copy(announce = true).toJson()

    fun toRegisterJson(): JSONObject = copy(announce = null).toJson()

    fun isValidAnnouncement(): Boolean =
        alias.isNotBlank() &&
            LocalSendProtocol.isSupportedVersion(version) &&
            LocalSendProtocol.isValidFingerprint(fingerprint) &&
            port != null && port in 1..65535 &&
            LocalSendProtocol.isSupportedProtocol(protocol) &&
            announce == true

    fun isValidRegisterResponse(): Boolean =
        alias.isNotBlank() &&
            LocalSendProtocol.isSupportedVersion(version) &&
            LocalSendProtocol.isValidFingerprint(fingerprint)

    companion object {
        fun fromJson(json: JSONObject): LocalSendDeviceInfo? = try {
            val result = LocalSendDeviceInfo(
                alias = json.getString("alias"),
                version = json.getString("version"),
                fingerprint = json.getString("fingerprint"),
                deviceModel = json.optionalString("deviceModel"),
                deviceType = LocalSendProtocol.normalizeDeviceType(json.optionalString("deviceType")),
                port = if (json.has("port") && !json.isNull("port")) json.getInt("port") else null,
                protocol = json.optionalString("protocol"),
                download = json.optBoolean("download", false),
                announce = if (json.has("announce") && !json.isNull("announce")) json.getBoolean("announce") else null
            )
            result.takeIf { it.isValidRegisterResponse() }
        } catch (_: Exception) {
            null
        }

        fun parseAnnouncement(json: String): LocalSendDeviceInfo? {
            val result = try { fromJson(JSONObject(json)) } catch (_: Exception) { null }
            return result?.takeIf { it.isValidAnnouncement() }
        }

        fun parseRegisterResponse(json: String): LocalSendDeviceInfo? {
            val result = try { fromJson(JSONObject(json)) } catch (_: Exception) { null }
            return result?.takeIf { it.isValidRegisterResponse() }
        }
    }
}

internal data class LocalSendFileMetadata(
    val modified: String? = null,
    val accessed: String? = null
) {
    fun toJson(): JSONObject = JSONObject().apply {
        if (modified != null) put("modified", modified)
        if (accessed != null) put("accessed", accessed)
    }

    companion object {
        fun fromJson(json: JSONObject?): LocalSendFileMetadata? {
            if (json == null) return null
            return LocalSendFileMetadata(
                modified = json.optionalString("modified"),
                accessed = json.optionalString("accessed")
            ).takeIf { it.modified != null || it.accessed != null }
        }
    }
}

internal data class LocalSendFileInfo(
    val id: String,
    val fileName: String,
    val size: Long,
    val fileType: String,
    val sha256: String? = null,
    val preview: String? = null,
    val metadata: LocalSendFileMetadata? = null
) {
    fun toJson(): JSONObject = JSONObject().apply {
        put("id", id)
        put("fileName", fileName)
        put("size", size)
        put("fileType", fileType)
        if (sha256 != null) put("sha256", sha256)
        if (preview != null) put("preview", preview)
        if (metadata != null) put("metadata", metadata.toJson())
    }

    fun isValid(): Boolean =
        id.isNotBlank() &&
            fileName.isNotBlank() &&
            !fileName.contains('/') &&
            !fileName.contains('\\') &&
            size in 0L..LocalSendProtocol.MAX_FILE_SIZE &&
            fileType.isNotBlank() &&
            (sha256 == null || sha256.matches(Regex("""(?i)[0-9a-f]{64}""")))

    companion object {
        fun fromJson(json: JSONObject): LocalSendFileInfo? = try {
            LocalSendFileInfo(
                id = json.getString("id"),
                fileName = json.getString("fileName"),
                size = json.getLong("size"),
                fileType = json.getString("fileType"),
                sha256 = json.optionalString("sha256"),
                preview = json.optionalString("preview"),
                metadata = LocalSendFileMetadata.fromJson(
                    if (json.has("metadata") && json.optJSONObject("metadata") != null) json.getJSONObject("metadata") else null
                )
            ).takeIf { it.isValid() }
        } catch (_: Exception) {
            null
        }
    }
}

internal data class LocalSendPrepareUploadRequest(
    val info: LocalSendDeviceInfo,
    val files: Map<String, LocalSendFileInfo>
) {
    fun toJson(): JSONObject = JSONObject().apply {
        put("info", info.toRegisterJson())
        val fileMap = JSONObject()
        files.forEach { (id, file) -> fileMap.put(id, file.toJson()) }
        put("files", fileMap)
    }
}

internal data class LocalSendPrepareUploadResponse(
    val sessionId: String,
    val files: Map<String, String>
) {
    companion object {
        fun fromJson(json: JSONObject): LocalSendPrepareUploadResponse? = try {
            val sessionId = json.getString("sessionId")
            val fileTokens = json.getJSONObject("files")
            val files = linkedMapOf<String, String>()
            val keys = fileTokens.keys()
            while (keys.hasNext()) {
                val key = keys.next()
                val token = fileTokens.optString(key)
                if (key.isNotBlank() && token.isNotBlank()) files[key] = token
            }
            if (sessionId.isBlank()) null else LocalSendPrepareUploadResponse(sessionId, files)
        } catch (_: Exception) {
            null
        }
    }
}

private fun JSONObject.optionalString(key: String): String? =
    if (!has(key) || isNull(key)) null else optString(key).takeIf { it.isNotBlank() }
