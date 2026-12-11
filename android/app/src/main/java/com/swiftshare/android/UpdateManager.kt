package com.swiftshare.android

import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.FileOutputStream
import android.os.SystemClock
import java.net.HttpURLConnection
import java.net.SocketTimeoutException
import java.net.URL
import java.security.MessageDigest
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

internal data class AppUpdate(
    val version: String,
    val notes: String,
    val downloadUrl: String,
    val sha256: String
)

internal object UpdateManager {
    private const val RELEASES_API =
        "https://api.github.com/repos/Mobinshr/Swift-Share/releases?per_page=20"
    private const val USER_AGENT = "Swift-Share-Android-Updater"
    private const val MAX_APK_BYTES = 300L * 1024L * 1024L

    internal const val DOWNLOAD_TOTAL_TIMEOUT_MS = 15 * 60 * 1000L
    internal const val DOWNLOAD_IDLE_TIMEOUT_MS = 3 * 60 * 1000

    internal fun readTimeoutForRemainingMillis(remainingMillis: Long): Int {
        require(remainingMillis > 0) { "زمان باقی‌مانده دانلود باید مثبت باشد." }
        return minOf(DOWNLOAD_IDLE_TIMEOUT_MS.toLong(), remainingMillis)
            .coerceAtLeast(1L)
            .toInt()
    }

    private fun downloadTimeoutException(
        deadline: Long,
        cause: SocketTimeoutException
    ): SocketTimeoutException {
        val message = if (SystemClock.elapsedRealtime() >= deadline) {
            "دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد."
        } else {
            "به مدت ۳ دقیقه داده‌ای دریافت نشد؛ برای تلاش دوباره، بررسی نسخه را بزنید."
        }
        return SocketTimeoutException(message).apply { initCause(cause) }
    }

    fun checkForUpdate(currentVersion: String): AppUpdate? {
        val releases = JSONArray(readUrl(RELEASES_API))
        for (index in 0 until releases.length()) {
            val release = releases.getJSONObject(index)
            if (release.optBoolean("draft", false)) continue
            val assets = release.optJSONArray("assets") ?: continue
            val manifestAsset = (0 until assets.length())
                .map { assets.getJSONObject(it) }
                .firstOrNull { it.optString("name") == "swift-share-update.json" } ?: continue

            val manifest = JSONObject(readUrl(manifestAsset.getString("browser_download_url")))
            val version = manifest.optString("version")
            if (!isNewerVersion(version, currentVersion)) return null

            val android = manifest.optJSONObject("android") ?: continue
            val downloadUrl = android.optString("url")
            val sha256 = android.optString("sha256").lowercase()
            require(downloadUrl.startsWith("https://github.com/Mobinshr/Swift-Share/releases/download/")) {
                "نشانی فایل به‌روزرسانی معتبر نیست."
            }
            require(sha256.matches(Regex("[a-f0-9]{64}"))) { "شناسه صحت فایل معتبر نیست." }
            return AppUpdate(
                version = version,
                notes = manifest.optString("notes", "بهبودهای پایداری و انتقال فایل"),
                downloadUrl = downloadUrl,
                sha256 = sha256
            )
        }
        return null
    }

    fun downloadVerified(update: AppUpdate, destination: File, onProgress: (Float) -> Unit): File {
        destination.parentFile?.mkdirs()
        val partial = File(destination.parentFile, destination.name + ".partial")
        if (partial.exists()) partial.delete()

        val connection = URL(update.downloadUrl).openConnection() as HttpURLConnection
        val deadline = SystemClock.elapsedRealtime() + DOWNLOAD_TOTAL_TIMEOUT_MS
        connection.connectTimeout = 20_000
        connection.readTimeout = DOWNLOAD_IDLE_TIMEOUT_MS
        connection.instanceFollowRedirects = true
        connection.setRequestProperty("User-Agent", USER_AGENT)
        connection.setRequestProperty("Accept", "application/octet-stream")
        val timeoutExecutor = Executors.newSingleThreadScheduledExecutor { task ->
            Thread(task, "SwiftShare-update-timeout").apply { isDaemon = true }
        }
        val timeoutTask = timeoutExecutor.schedule(
            { connection.disconnect() },
            DOWNLOAD_TOTAL_TIMEOUT_MS,
            TimeUnit.MILLISECONDS
        )
        try {
            connection.connect()
            val remainingBeforeHeaders = deadline - SystemClock.elapsedRealtime()
            if (remainingBeforeHeaders <= 0) {
                throw SocketTimeoutException("دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد.")
            }
            connection.readTimeout = readTimeoutForRemainingMillis(remainingBeforeHeaders)
            val responseCode = try {
                connection.responseCode
            } catch (error: SocketTimeoutException) {
                throw downloadTimeoutException(deadline, error)
            }
            check(responseCode in 200..299) { "دریافت APK از گیت‌هاب ناموفق بود." }
            val length = connection.contentLengthLong
            require(length <= MAX_APK_BYTES) { "حجم فایل به‌روزرسانی غیرعادی است." }

            val digest = MessageDigest.getInstance("SHA-256")
            var received = 0L
            connection.inputStream.use { input ->
                FileOutputStream(partial).use { output ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
                        val remaining = deadline - SystemClock.elapsedRealtime()
                        if (remaining <= 0) {
                            throw SocketTimeoutException("دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد.")
                        }
                        connection.readTimeout = readTimeoutForRemainingMillis(remaining)
                        val count = try {
                            input.read(buffer)
                        } catch (error: SocketTimeoutException) {
                            throw downloadTimeoutException(deadline, error)
                        }
                        if (count < 0) break
                        if (SystemClock.elapsedRealtime() >= deadline) {
                            throw SocketTimeoutException("دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد.")
                        }
                        received += count
                        require(received <= MAX_APK_BYTES) { "حجم APK از حد مجاز بیشتر است." }
                        digest.update(buffer, 0, count)
                        output.write(buffer, 0, count)
                        if (length > 0) onProgress((received.toDouble() / length).toFloat().coerceIn(0f, 1f))
                    }
                    output.fd.sync()
                }
            }
            if (SystemClock.elapsedRealtime() >= deadline) {
                throw SocketTimeoutException("دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد.")
            }
            val actualHash = digest.digest().joinToString("") { "%02x".format(it) }
            check(actualHash == update.sha256) { "صحت APK تأیید نشد؛ فایل نصب نخواهد شد." }
            if (destination.exists()) destination.delete()
            check(partial.renameTo(destination)) { "ذخیره فایل به‌روزرسانی ناموفق بود." }
            onProgress(1f)
            return destination
        } catch (error: Exception) {
            partial.delete()
            if (SystemClock.elapsedRealtime() >= deadline) {
                throw SocketTimeoutException(
                    "دانلود پس از رسیدن به محدودیت ۱۵ دقیقه متوقف شد."
                ).apply { initCause(error) }
            }
            throw error
        } finally {
            timeoutTask.cancel(true)
            timeoutExecutor.shutdownNow()
            connection.disconnect()
        }
    }

    private fun readUrl(address: String): String {
        val connection = URL(address).openConnection() as HttpURLConnection
        connection.connectTimeout = 15_000
        connection.readTimeout = 20_000
        connection.instanceFollowRedirects = true
        connection.setRequestProperty("User-Agent", USER_AGENT)
        connection.setRequestProperty("Accept", "application/vnd.github+json")
        try {
            check(connection.responseCode in 200..299) { "ارتباط با سرویس انتشار گیت‌هاب برقرار نشد." }
            return connection.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }
        } finally {
            connection.disconnect()
        }
    }

    private fun isNewerVersion(remote: String, local: String): Boolean {
        fun parts(value: String): List<Int> =
            Regex("\\d+").findAll(value).mapNotNull { it.value.toIntOrNull() }.toList()
        val left = parts(remote)
        val right = parts(local)
        if (left.isEmpty() || right.isEmpty()) return false
        for (index in 0 until maxOf(left.size, right.size)) {
            val a = left.getOrElse(index) { 0 }
            val b = right.getOrElse(index) { 0 }
            if (a != b) return a > b
        }
        return false
    }
}
