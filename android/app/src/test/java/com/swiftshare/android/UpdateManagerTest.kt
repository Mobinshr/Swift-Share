package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException

class UpdateManagerTest {
    private val packageName = "com.swiftshare.android"
    private val validHash = "a".repeat(64)

    private fun release(
        draft: Boolean = false,
        prerelease: Boolean = false,
        assets: List<UpdateReleaseAsset> = listOf(
            UpdateReleaseAsset(
                name = "Swift-Share-v1.0.3-win-x64-Setup.exe",
                downloadUrl = "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3-win-x64-Setup.exe",
                digest = "sha256:$validHash"
            ),
            UpdateReleaseAsset(
                name = "Swift-Share-v1.0.3.apk",
                downloadUrl = "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3.apk",
                digest = "sha256:$validHash"
            )
        )
    ) = UpdateReleaseMetadata(
            version = "1.0.3",
            tagName = "v1.0.3",
            packageName = packageName,
            versionCode = 1_000_301L,
            body = "App version: 1.0.3\nPackage: $packageName\nVersion code: 1000301\nAPK file: Swift-Share-v1.0.3.apk\nWindows Setup file: Swift-Share-v1.0.3-win-x64-Setup.exe\n\n## Changes\n- Unified updater.",
            draft = draft,
            prerelease = prerelease,
            assets = assets
        )

    @Test
    fun selectsOnlyTheMatchingVersionedApkAndUsesReleaseDigest() {
        val update = selectAndroidUpdate(
            release(),
            currentVersion = "1.0.2",
            currentVersionCode = 1_000_201L,
            installedPackageName = packageName
        )

        assertEquals("1.0.3", update?.version)
        assertEquals(1_000_301L, update?.versionCode)
        assertTrue(update?.downloadUrl?.endsWith("Swift-Share-v1.0.3.apk") == true)
        assertEquals(validHash, update?.sha256)
        assertEquals("- Unified updater.", update?.notes)
    }

    @Test
    fun ignoresDraftAndPrereleaseReleases() {
        assertNull(
            selectAndroidUpdate(
                release(draft = true),
                "1.0.2",
                1_000_201L,
                packageName
            )
        )
        assertNull(
            selectAndroidUpdate(
                release(prerelease = true),
                "1.0.2",
                1_000_201L,
                packageName
            )
        )
    }

    @Test
    fun refusesReleaseForAnotherAndroidPackage() {
        val invalid = release().copy(packageName = "com.other.app")
        assertThrows(SecurityException::class.java) {
            selectAndroidUpdate(invalid, "1.0.2", 1_000_201L, packageName)
        }
    }

    @Test
    fun refusesApkWithoutValidSha256Digest() {
        val invalid = release(
            assets = listOf(
                UpdateReleaseAsset(
                    name = "Swift-Share-v1.0.3.apk",
                    downloadUrl = "https://github.com/Mobinshr/Swift-Share/releases/download/v1.0.3/Swift-Share-v1.0.3.apk",
                    digest = "sha256:not-a-valid-digest"
                )
            )
        )
        assertThrows(IOException::class.java) {
            selectAndroidUpdate(invalid, "1.0.2", 1_000_201L, packageName)
        }
    }

    @Test
    fun reportsUpToDateWhenVersionCodeHasNotAdvanced() {
        assertNull(
            selectAndroidUpdate(
                release(),
                currentVersion = "1.0.3",
                currentVersionCode = 1_000_301L,
                installedPackageName = packageName
            )
        )
    }

    @Test
    fun semanticVersionComparisonHandlesPatchUpdates() {
        assertTrue(isNewerVersion("1.0.3", "1.0.2"))
        assertFalse(isNewerVersion("1.0.2", "1.0.3"))
    }
    @Test
    fun extractsShortPersianReleaseNotesWithoutIncludingOtherSections() {
        val notes = extractReleaseNotes(
            """
            App version: 3.1.1

            ## تغییرات
            - توضیحات بروزرسانی فارسی و خلاصه شد.
            - نوار پیشرفت دانلود بهبود یافت.

            ## جزئیات فنی
            - این بخش نباید در پنجره بروزرسانی نمایش داده شود.
            """.trimIndent()
        )

        assertEquals(
            "- توضیحات بروزرسانی فارسی و خلاصه شد.\n- نوار پیشرفت دانلود بهبود یافت.",
            notes
        )
    }

}
