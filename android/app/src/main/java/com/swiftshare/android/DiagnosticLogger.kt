package com.swiftshare.android

import android.content.Context
import android.os.Build
import java.io.File
import java.time.Instant

/**
 * Small, privacy-aware on-device diagnostic journal.
 * Logs are stored in app-private storage and are never uploaded automatically.
 */
internal object DiagnosticLogger {
    private const val PREFS = "swift_share_settings"
    private const val KEY_ENABLED = "diagnostics_enabled"
    private const val KEY_LEVEL = "diagnostics_level"
    private const val LOG_NAME = "swift-share.log"
    private const val MAX_BYTES = 1_500_000L
    private const val MAX_BACKUPS = 3

    private val gate = Any()
    @Volatile private var appContext: Context? = null
    @Volatile private var handlerInstalled = false

    fun initialize(context: Context) {
        val app = context.applicationContext
        appContext = app
        if (!handlerInstalled) {
            synchronized(gate) {
                if (!handlerInstalled) {
                    val previous = Thread.getDefaultUncaughtExceptionHandler()
                    Thread.setDefaultUncaughtExceptionHandler { thread, throwable ->
                        error("Crash", "Uncaught exception on thread ${thread.name}", throwable)
                        previous?.uncaughtException(thread, throwable)
                    }
                    handlerInstalled = true
                }
            }
        }
        info(
            "App",
            "Startup. Version=${BuildConfig.VERSION_NAME}; Android=${Build.VERSION.RELEASE}; " +
                "API=${Build.VERSION.SDK_INT}; Device=${Build.MANUFACTURER} ${Build.MODEL}"
        )
    }

    fun isEnabled(): Boolean = preferences()?.getBoolean(KEY_ENABLED, true) ?: true

    fun setEnabled(enabled: Boolean) {
        preferences()?.edit()?.putBoolean(KEY_ENABLED, enabled)?.apply()
        if (enabled) info("Diagnostics", "Diagnostic logging enabled by user.")
    }

    fun minimumLevel(): String =
        normalizeLevel(preferences()?.getString(KEY_LEVEL, "INFO"))

    fun setMinimumLevel(level: String) {
        val normalized = normalizeLevel(level)
        preferences()?.edit()?.putString(KEY_LEVEL, normalized)?.apply()
        info("Diagnostics", "Minimum log level changed to $normalized.")
    }

    fun verbose(category: String, message: String) = write("VERBOSE", 0, category, message, null)
    fun info(category: String, message: String) = write("INFO", 1, category, message, null)
    fun warning(category: String, message: String, throwable: Throwable? = null) =
        write("WARNING", 2, category, message, throwable)
    fun error(category: String, message: String, throwable: Throwable? = null) =
        write("ERROR", 3, category, message, throwable)

    fun readRecent(maxEntries: Int = 100): String {
        val context = appContext ?: return ""
        return try {
            synchronized(gate) {
                val lines = mutableListOf<String>()
                orderedLogFiles(context).filter { it.isFile }.forEach { file ->
                    lines.addAll(file.readLines(Charsets.UTF_8))
                }
                lines.takeLast(maxEntries.coerceIn(1, 1500)).joinToString("\n")
            }
        } catch (error: Exception) {
            "Could not read diagnostic log: ${error.javaClass.simpleName}"
        }
    }

    fun summary(): String {
        val context = appContext ?: return "Diagnostics unavailable"
        return try {
            synchronized(gate) {
                val files = orderedLogFiles(context).filter { it.isFile }
                val bytes = files.sumOf { it.length() }
                val latest = files.maxOfOrNull { it.lastModified() } ?: 0L
                "${files.size} log file(s) · ${bytes / 1024} KB · " +
                    if (latest == 0L) "No entries yet" else "Updated ${Instant.ofEpochMilli(latest)}"
            }
        } catch (_: Exception) {
            "Diagnostic summary unavailable"
        }
    }

    fun clear() {
        val context = appContext ?: return
        try {
            synchronized(gate) {
                orderedLogFiles(context).forEach { if (it.exists()) it.delete() }
            }
        } catch (_: Exception) {
            // Diagnostics must not interrupt file transfers or app startup.
        }
    }

    fun exportReportText(maxCharacters: Int = 48 * 1024): String {
        val context = appContext ?: throw IllegalStateException("Diagnostics are not initialized")
        val limit = maxCharacters.coerceIn(4 * 1024, 96 * 1024)
        return synchronized(gate) {
            val header = buildString {
                appendLine("Swift Share diagnostic report")
                appendLine("Application: Swift Share ${BuildConfig.VERSION_NAME}")
                appendLine("Created UTC: ${Instant.now()}")
                appendLine("Android: ${Build.VERSION.RELEASE} (API ${Build.VERSION.SDK_INT})")
                appendLine("Device: ${Build.MANUFACTURER} ${Build.MODEL}")
                appendLine("Privacy: transfer contents, filenames, Wi-Fi passwords, pairing secrets and device addresses are not intentionally collected.")
                appendLine()
                appendLine("===== RECENT LOG ENTRIES =====")
            }
            val recentLines = orderedLogFiles(context)
                .filter { it.isFile }
                .flatMap { it.readLines(Charsets.UTF_8) }
                .takeLast(500)
            val body = recentLines.joinToString("\n", postfix = if (recentLines.isEmpty()) "" else "\n")
            val fullReport = header + body
            if (fullReport.length <= limit) {
                fullReport
            } else {
                val marker = "[Earlier log entries omitted to keep the report shareable.]\n"
                val remaining = (limit - header.length - marker.length).coerceAtLeast(0)
                header + marker + body.takeLast(remaining)
            }
        }
    }

    fun exportToCache(): File {
        val context = appContext ?: throw IllegalStateException("Diagnostics are not initialized")
        return File(context.cacheDir, "Swift-Share-diagnostics.txt").apply {
            writeText(exportReportText(), Charsets.UTF_8)
        }
    }

    private fun write(
        level: String,
        priority: Int,
        category: String,
        message: String,
        throwable: Throwable?
    ) {
        val context = appContext ?: return
        if (!isEnabled() || priority < levelPriority(minimumLevel())) return
        try {
            val file = logFile(context)
            synchronized(gate) {
                rotateIfNeeded(file)
                val safeMessage = sanitize(context, message)
                val detail = throwable?.let {
                    val frames = it.stackTrace.take(24).joinToString(" <- ") { frame ->
                        "${frame.className}.${frame.methodName}:${frame.lineNumber}"
                    }
                    " | Exception=${it.javaClass.name}: ${sanitize(context, it.message.orEmpty())}" +
                        if (frames.isBlank()) "" else " | Stack=$frames"
                }.orEmpty()
                file.parentFile?.mkdirs()
                file.appendText(
                    "${Instant.now()} [$level] [${sanitize(context, category)}] $safeMessage$detail\n",
                    Charsets.UTF_8
                )
            }
        } catch (_: Exception) {
            // Logging is best-effort and must never break app functionality.
        }
    }

    private fun logFile(context: Context) = File(File(context.filesDir, "diagnostics"), LOG_NAME)

    private fun orderedLogFiles(context: Context): List<File> {
        val current = logFile(context)
        return (MAX_BACKUPS downTo 1).map { File(current.parentFile, "$LOG_NAME.$it") } + current
    }

    private fun rotateIfNeeded(file: File) {
        if (!file.exists() || file.length() < MAX_BYTES) return
        val oldest = File(file.parentFile, "$LOG_NAME.$MAX_BACKUPS")
        if (oldest.exists()) oldest.delete()
        for (index in MAX_BACKUPS - 1 downTo 1) {
            val source = File(file.parentFile, "$LOG_NAME.$index")
            if (source.exists()) source.renameTo(File(file.parentFile, "$LOG_NAME.${index + 1}"))
        }
        file.renameTo(File(file.parentFile, "$LOG_NAME.1"))
    }

    private fun preferences() = appContext?.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    private fun normalizeLevel(value: String?): String =
        value?.uppercase()?.takeIf { it in setOf("VERBOSE", "INFO", "WARNING", "ERROR") } ?: "INFO"

    private fun levelPriority(level: String) = when (level) {
        "VERBOSE" -> 0
        "WARNING" -> 2
        "ERROR" -> 3
        else -> 1
    }

    private fun sanitize(context: Context, value: String): String {
        var safe = value.replace('\r', ' ').replace('\n', ' ').replace('\u0000', ' ')
        safe = safe.replace(context.filesDir.absolutePath, "<APP_FILES>")
        safe = safe.replace(context.cacheDir.absolutePath, "<APP_CACHE>")
        safe = Regex("""(?i)\b(?:[0-9a-f]{2}:){5}[0-9a-f]{2}\b""").replace(safe, "<device-address>")
        safe = Regex("""\b(?:\d{1,3}\.){3}\d{1,3}\b""").replace(safe, "<ip-address>")
        return if (safe.length <= 700) safe else safe.take(700) + "…"
    }
}
