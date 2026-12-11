package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

class UpdateTimeoutPolicyTest {
    @Test
    fun downloadTimeoutPolicyUsesFifteenMinutesAndThreeMinutes() {
        assertEquals(15 * 60 * 1000L, UpdateManager.DOWNLOAD_TOTAL_TIMEOUT_MS)
        assertEquals(3 * 60 * 1000, UpdateManager.DOWNLOAD_IDLE_TIMEOUT_MS)
    }

    @Test
    fun idleReadTimeoutNeverExceedsRemainingTotalTime() {
        assertEquals(180_000, UpdateManager.readTimeoutForRemainingMillis(600_000))
        assertEquals(12_345, UpdateManager.readTimeoutForRemainingMillis(12_345))
    }

    @Test
    fun noTimeRemainingIsRejected() {
        assertThrows(IllegalArgumentException::class.java) {
            UpdateManager.readTimeoutForRemainingMillis(0)
        }
    }
}
