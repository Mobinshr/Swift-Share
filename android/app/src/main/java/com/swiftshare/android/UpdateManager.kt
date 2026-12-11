package com.swiftshare.android

import org.json.JSONObject
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import android.content.Context
import android.os.Build
import android.os.SystemClock
import java.net.HttpURLConnection
import java.net.SocketTimeoutException
import java.net.URL
import java.security.MessageDigest
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

internal data class AppUpdate(
    val version: String,
    val versionCode: Long,
    val notes: String,
    val downloadUrl: String,
    val sha256: String
)

internal data class UpdateReleaseAsset(
    val name: String,
    val downloadUrl: String,
    val digest: String
)

internal data class UpdateReleaseMetadata(
    val version: String,
    val tagName: String,
    val packageName: String,
    val versionCode: Long,
    val body: String,
    val draft: Boolean,
    val prerelease: Boolean,
    val assets: List<UpdateReleaseAsset>
)

internal fun selectAndroidUpdate(
    release: UpdateReleaseMetadata,
    currentVersion: String,
    currentVersionCode: Long,
    installedPackageName: String
): AppUpdate? {
    if (release.draft || release.prerelease) return null

    if (release.packageName != installedPackageName) {
        throw SecurityException("این به‌روزرسانی برای این برنامه ساخته نشده است.")
    }

    if (!release.version.matches(Regex("""\d+\.\d+\.\d+""")) ||
        release.tagName != "v${release.version}") {
        throw IOException("اطلاعات نسخهٔ انتشار معتبر نیست.")
    }
    if (release.versionCode <= 0) {
        throw IOException("کد نسخهٔ انتشار معتبر نیست.")
    }
    if (!isNewerVersion(release.version, currentVersion) ||
        release.versionCode <= currentVersionCode) {
        return null
    }

    val declaredApkName = Regex(
        """(?m)^\\s*(?:[-*]\\s*)?(?:\\*\\*)?APK file:(?:\\*\\*)?\\s*(\\S+\\.apk)\\s*$""",
        RegexOption.IGNORE_CASE
    ).find(release.body)?.groupValues?.getOrNull(1)
        ?: throw IOException("نام فایل APK در اطلاعات انتشار مشخص نیست.")
    val expectedAssetName = "Swift-Share-v${release.version}.apk"
    if (declaredApkName != expectedAssetName) {
        throw IOException("نام APK با شمارهٔ نسخه هماهنگ نیست.")
    }
    val asset = release.assets.firstOrNull { it.name == declaredApkName }
        ?: throw IOException("فایل APK نسخهٔ جدید در انتشار پیدا نشد.")

    if (!asset.downloadUrl.startsWith(
            "https://github.com/Mobinshr/Swift-Share/releases/download/",
            ignoreCase = true
        )) {
        throw SecurityException("نشانی فایل به‌روزرسانی معتبر نیست.")
    }

    val sha256 = asset.digest.removePrefix("sha256:").lowercase()
    if (!sha256.matches(Regex("[a-f0-9]{64}"))) {
        throw IOException("شناسهٔ صحت فایل APK در اطلاعات انتشار معتبر نیست.")
    }

    return AppUpdate(
        version = release.version,
        versionCode = release.versionCode,
        notes = extractReleaseNotes(release.body),
        downloadUrl = asset.downloadUrl,
        sha256 = sha256
    )
}

internal fun isNewerVersion(remote: String, local: String): Boolean {
    fun parts(value: String): List<Int> =
        Regex("""\d+""").findAll(value).mapNotNull { it.value.toIntOrNull() }.toList()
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

internal fun extractReleaseNotes(body: String): String {
    val lines = body.lineSequence().toList()
    val changesHeaderIndex = lines.indexOfFirst { line ->
        line.trim().matches(
            Regex("""#{1,6}\\s*(?:تغییرات|changes|what's changed)\\s*""", RegexOption.IGNORE_CASE)
        )
    }
    if (changesHeaderIndex >= 0) {
        val changes = lines.drop(changesHeaderIndex + 1)
            .takeWhile { !it.trim().startsWith("#") }
            .joinToString("\\n")
            .trim()
        if (changes.isNotBlank()) return changes
    }

    return lines.map { it.trim() }
        .filter { line ->
            line.isNotBlank() &&
                !line.startsWith("#") &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("App version:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Package:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Version code:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Minimum Android:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Release tag:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("APK file:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Windows Setup file:", ignoreCase = true) &&
                !line.removePrefix("- ").removePrefix("* ").startsWith("Commit:", ignoreCase = true)
        }
        .joinToString("\\n")
        .ifBlank { "بهبود عملکرد و رفع اشکال‌های برنامه." }
}

internal object UpdateManager {
    private const val RELEASES_API =
        "https://api.github.com/repos/Mobinshr/Swift-Share/releases/latest"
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

    fun checkForUpdate(currentVersion: String, context: Context): AppUpdate? {
        val release = JSONObject(readUrl(RELEASES_API))
        val body = release.optString("body")
        val version = capture(
            body,
            Regex("""(?m)^\s*(?:[-*]\s*)?(?:\*\*)?App version:(?:\*\*)?\s*(\S+)\s*$""")
        ) ?: throw IOException("شمارهٔ نسخه در اطلاعات انتشار پیدا نشد")
        val packageName = capture(
            body,
            Regex("""(?m)^\s*(?:[-*]\s*)?(?:\*\*)?Package:(?:\*\*)?\s*(\S+)\s*$""")
        ) ?: throw IOException("شناسهٔ برنامه در اطلاعات انتشار پیدا نشد")
        val versionCode = capture(
            body,
            Regex("""(?m)^\s*(?:[-*]\s*)?(?:\*\*)?Version code:(?:\*\*)?\s*(\d+)\s*$""")
        )?.toLongOrNull() ?: throw IOException("کد نسخه در اطلاعات انتشار پیدا نشد")

        val tagName = release.optString("tag_name")
        if (tagName != "v$version") {
            throw IOException("برچسب انتشار با شماره نسخه هماهنگ نیست.")
        }

        val assets = release.optJSONArray("assets")
            ?: throw IOException("فهرست فایل‌های انتشار موجود نیست.")
        val releaseAssets = (0 until assets.length()).mapNotNull { index ->
            val item = assets.optJSONObject(index) ?: return@mapNotNull null
            UpdateReleaseAsset(
                name = item.optString("name"),
                downloadUrl = item.optString("browser_download_url"),
                digest = item.optString("digest")
            )
        }

        @Suppress("DEPRECATION")
        val installed = context.packageManager.getPackageInfo(context.packageName, 0)
        val installedVersionCode = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            installed.longVersionCode
        } else {
            @Suppress("DEPRECATION")
            installed.versionCode.toLong()
        }

        return selectAndroidUpdate(
            release = UpdateReleaseMetadata(
                version = version,
                tagName = tagName,
                packageName = packageName,
                versionCode = versionCode,
                body = body,
                draft = release.optBoolean("draft", false),
                prerelease = release.optBoolean("prerelease", false),
                assets = releaseAssets
            ),
            currentVersion = currentVersion,
            currentVersionCode = installedVersionCode,
            installedPackageName = context.packageName
        )
    }

    private fun capture(source: String, pattern: Regex): String? =
        pattern.find(source)?.groupValues?.getOrNull(1)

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

}
