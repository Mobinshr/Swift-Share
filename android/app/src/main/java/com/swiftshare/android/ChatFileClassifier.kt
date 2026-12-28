package com.swiftshare.android

import java.util.Locale

internal enum class ChatFileType(
    val persianLabel: String,
    val englishLabel: String
) {
    IMAGE("عکس", "Image"),
    VIDEO("ویدیو", "Video"),
    AUDIO("موسیقی", "Music"),
    DOCUMENT("سند", "Document"),
    ARCHIVE("فایل فشرده", "Archive"),
    OTHER("فایل", "File")
}

/**
 * Identifies common share types from the provider MIME type first, then the
 * filename extension. The extension fallback handles providers that report
 * only application/octet-stream or no MIME type at all.
 */
internal fun classifyChatFile(fileName: String, mimeType: String? = null): ChatFileType {
    val normalizedMime = mimeType
        ?.substringBefore(';')
        ?.trim()
        ?.lowercase(Locale.ROOT)
        .orEmpty()

    val mimeMatch = when {
        normalizedMime.startsWith("image/") -> ChatFileType.IMAGE
        normalizedMime.startsWith("video/") -> ChatFileType.VIDEO
        normalizedMime.startsWith("audio/") -> ChatFileType.AUDIO
        normalizedMime.startsWith("text/") -> ChatFileType.DOCUMENT
        normalizedMime in DOCUMENT_MIME_TYPES -> ChatFileType.DOCUMENT
        normalizedMime in ARCHIVE_MIME_TYPES -> ChatFileType.ARCHIVE
        else -> null
    }
    if (mimeMatch != null) return mimeMatch

    val extension = fileName.substringAfterLast('.', "").lowercase(Locale.ROOT)
    return when (extension) {
        "jpg", "jpeg", "png", "gif", "webp", "bmp", "heic", "heif", "avif", "tif", "tiff", "svg" ->
            ChatFileType.IMAGE
        "mp4", "m4v", "mkv", "mov", "avi", "webm", "3gp", "mpeg", "mpg", "wmv", "flv", "ts", "m2ts" ->
            ChatFileType.VIDEO
        "mp3", "wav", "aac", "flac", "ogg", "m4a", "opus", "amr", "wma", "aiff", "aif", "mid", "midi" ->
            ChatFileType.AUDIO
        "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "rtf", "csv", "md",
        "odt", "ods", "odp", "epub", "json", "xml" -> ChatFileType.DOCUMENT
        "zip", "rar", "7z", "tar", "gz", "bz2", "xz" -> ChatFileType.ARCHIVE
        else -> ChatFileType.OTHER
    }
}

private val DOCUMENT_MIME_TYPES = setOf(
    "application/pdf",
    "application/msword",
    "application/rtf",
    "application/vnd.ms-excel",
    "application/vnd.ms-powerpoint",
    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    "application/epub+zip",
    "application/json",
    "application/xml"
)

private val ARCHIVE_MIME_TYPES = setOf(
    "application/zip",
    "application/x-zip-compressed",
    "application/vnd.rar",
    "application/x-rar-compressed",
    "application/x-7z-compressed",
    "application/x-tar",
    "application/gzip",
    "application/x-gzip",
    "application/x-bzip2",
    "application/x-xz"
)
