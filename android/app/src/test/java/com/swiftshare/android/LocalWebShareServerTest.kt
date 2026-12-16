package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Test

class LocalWebShareServerTest {
    @Test
    fun keepsNormalFileNames() {
        assertEquals("photo.jpg", LocalWebShareServer.sanitizeFileName("photo.jpg"))
    }

    @Test
    fun removesPathSeparatorsAndLeadingDots() {
        assertEquals("_private.txt", LocalWebShareServer.sanitizeFileName("../private.txt"))
        assertEquals("folder_name.txt", LocalWebShareServer.sanitizeFileName("folder/name.txt"))
    }

    @Test
    fun replacesBlankNamesAndLimitsLength() {
        assertEquals("shared-file", LocalWebShareServer.sanitizeFileName("   "))
        assertEquals(180, LocalWebShareServer.sanitizeFileName("a".repeat(250)).length)
    }
}
