package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class SnowfallPhysicsTest {
    @Test
    fun accumulatedSnowRaisesTheCollisionSurface() {
        val depth = SnowfallPhysics.accumulate(4f, 2f, 18f)

        assertEquals(6f, depth, 0.0001f)
        assertEquals(94f, SnowfallPhysics.surfaceY(100f, depth), 0.0001f)
    }

    @Test
    fun accumulationCannotExceedTheConfiguredMaximum() {
        assertEquals(18f, SnowfallPhysics.accumulate(17.8f, 2f, 18f), 0.0001f)
    }

    @Test
    fun negativeDepositsDoNotRemoveExistingSnow() {
        assertEquals(5f, SnowfallPhysics.accumulate(5f, -3f, 18f), 0.0001f)
    }

    @Test
    fun particleOnlyLandsWhenItsLowerEdgeReachesTheSnowSurface() {
        assertFalse(SnowfallPhysics.hasLanded(80f, 4f, 85f))
        assertTrue(SnowfallPhysics.hasLanded(81f, 4f, 85f))
    }

    @Test
    fun inactiveGesturesDoNotConsumeScrollingTouches() {
        assertFalse(SnowfallPhysics.shouldConsumeDrag(-1))
        assertFalse(SnowfallPhysics.shouldConsumeDrag(0))
    }

    @Test
    fun recognizedSnowGesturesConsumeTheirPointerEvents() {
        assertTrue(SnowfallPhysics.shouldConsumeDrag(1))
        assertTrue(SnowfallPhysics.shouldConsumeDrag(2))
        assertTrue(SnowfallPhysics.shouldConsumeDrag(3))
    }
}
