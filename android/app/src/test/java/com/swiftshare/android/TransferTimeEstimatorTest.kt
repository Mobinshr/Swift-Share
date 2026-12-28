package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class TransferTimeEstimatorTest {
    @Test
    fun estimatesTenSecondsAtHalfProgressAfterTenSeconds() {
        assertEquals(10L, estimateRemainingSeconds(0.5f, 1_000L, 11_000L))
    }

    @Test
    fun estimatesSixtySecondsAtQuarterProgressAfterTwentySeconds() {
        assertEquals(60L, estimateRemainingSeconds(0.25f, 2_000L, 22_000L))
    }

    @Test
    fun returnsNullBeforeEnoughDataHasBeenSent() {
        assertNull(estimateRemainingSeconds(0.01f, 1_000L, 11_000L))
    }

    @Test
    fun returnsNullWhileWaitingForDestinationAcknowledgement() {
        assertNull(estimateRemainingSeconds(1f, 1_000L, 11_000L))
        assertNull(estimateRemainingSeconds(0.999f, 1_000L, 11_000L))
    }

    @Test
    fun returnsNullWhenTransferClockIsNotRunning() {
        assertNull(estimateRemainingSeconds(0.5f, 0L, 11_000L))
        assertNull(estimateRemainingSeconds(0.5f, 5_000L, 4_000L))
    }

    @Test
    fun roundsUpToAtLeastOneSecond() {
        assertEquals(1L, estimateRemainingSeconds(0.9f, 1_000L, 4_000L))
    }
}
