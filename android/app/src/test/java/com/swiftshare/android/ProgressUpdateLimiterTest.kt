package com.swiftshare.android

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ProgressUpdateLimiterTest {
    @Test
    fun limitsUpdatesToConfiguredInterval() {
        val limiter = ProgressUpdateLimiter(120L)

        assertTrue(limiter.shouldUpdate(1_000L))
        assertFalse(limiter.shouldUpdate(1_050L))
        assertFalse(limiter.shouldUpdate(1_119L))
        assertTrue(limiter.shouldUpdate(1_120L))
    }

    @Test
    fun completionCanAlwaysBeReportedImmediately() {
        val limiter = ProgressUpdateLimiter(120L)

        assertTrue(limiter.shouldUpdate(1_000L))
        assertTrue(limiter.shouldUpdate(1_001L, force = true))
    }

    @Test
    fun rejectsNonPositiveIntervals() {
        org.junit.Assert.assertThrows(IllegalArgumentException::class.java) {
            ProgressUpdateLimiter(0L)
        }
    }
}
