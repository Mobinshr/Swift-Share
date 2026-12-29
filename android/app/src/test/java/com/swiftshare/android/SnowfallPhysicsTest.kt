package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class SnowfallPhysicsTest {
    @Test
    fun snowGroundFollowsTheRoundedTopCornersOfTheConnectionCard() {
        assertEquals(122f, SnowfallPhysics.roundedGroundY(100f, 0f, 0f, 200f, 22f), 0.0001f)
        assertEquals(100f, SnowfallPhysics.roundedGroundY(100f, 22f, 0f, 200f, 22f), 0.0001f)
        assertEquals(100f, SnowfallPhysics.roundedGroundY(100f, 100f, 0f, 200f, 22f), 0.0001f)
        assertEquals(122f, SnowfallPhysics.roundedGroundY(100f, 200f, 0f, 200f, 22f), 0.0001f)
    }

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
    fun snowOnlyAccumulatesInsideTheMeasuredSupport() {
        assertEquals(null, SnowfallPhysics.segmentIndex(9f, 10f, 90f))
        assertEquals(0, SnowfallPhysics.segmentIndex(10f, 10f, 90f))
        assertEquals(63, SnowfallPhysics.segmentIndex(90f, 10f, 90f))
    }

    @Test
    fun aFlakeBuildsALocalDriftInsteadOfARectangularBlanket() {
        val profile = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
        val next = SnowfallPhysics.accumulateAt(profile, 15, 2f, 18f)

        assertTrue(next[15] > next[14])
        assertTrue(next[15] > next[20])
        assertEquals(0f, profile[15], 0.0001f)
    }

    @Test
    fun snowAccumulationTapersSmoothlyAtBothRoundedCardEdges() {
        val leftEdge = SnowfallPhysics.accumulateAt(
            FloatArray(SnowfallPhysics.PROFILE_SEGMENTS), 2, 10f, 42f
        )
        val rightEdge = SnowfallPhysics.accumulateAt(
            FloatArray(SnowfallPhysics.PROFILE_SEGMENTS),
            SnowfallPhysics.PROFILE_SEGMENTS - 3,
            10f,
            42f
        )

        assertEquals(0f, leftEdge.first(), 0.0001f)
        assertTrue(leftEdge[1] < leftEdge[2])
        assertEquals(0f, rightEdge.last(), 0.0001f)
        assertTrue(rightEdge[rightEdge.lastIndex - 1] < rightEdge[rightEdge.lastIndex - 2])
    }

    @Test
    fun rollingSnowballScoopsOnlyItsRoundedTrackAndLeavesTheOriginalProfileUntouched() {
        val profile = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS) { 8f }
        val centerIndex = SnowfallPhysics.segmentIndex(50f, 0f, 100f)!!

        val scoop = SnowfallPhysics.scoopAt(profile, 50f, 0f, 100f, 12f, 10f)

        assertTrue(scoop.removedDepth > 0f)
        assertTrue(scoop.profile[centerIndex] < profile[centerIndex])
        assertEquals(8f, scoop.profile[0], 0.0001f)
        assertEquals(8f, profile[centerIndex], 0.0001f)
    }

    @Test
    fun rollingOnBareSurfaceCannotCreateSnow() {
        val empty = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)

        val scoop = SnowfallPhysics.scoopAt(empty, 50f, 0f, 100f, 12f, 20f)

        assertEquals(0f, scoop.removedDepth, 0.0001f)
        assertTrue(scoop.profile.all { it == 0f })
    }

    @Test
    fun brushingRemovesSnowLocally() {
        val deposited = SnowfallPhysics.accumulateAt(
            FloatArray(SnowfallPhysics.PROFILE_SEGMENTS), 15, 3f, 18f
        )
        val brushed = SnowfallPhysics.eraseAt(deposited, 15, 2f)

        assertTrue(brushed[15] < deposited[15])
        assertEquals(deposited[2], brushed[2], 0.0001f)
    }

    @Test
    fun snowfallSupportIsLimitedToTheConnectionCardWidth() {
        assertFalse(SnowfallPhysics.isInsideSupport(9f, 10f, 90f))
        assertTrue(SnowfallPhysics.isInsideSupport(50f, 10f, 90f))
        assertFalse(SnowfallPhysics.isInsideSupport(91f, 10f, 90f))
    }

    @Test
    fun unsupportedFlakesFadeBeforeReachingTheCardTopEdge() {
        assertEquals(1f, SnowfallPhysics.edgeFadeAlpha(20f, 100f, 40f), 0.0001f)
        assertEquals(0.5f, SnowfallPhysics.edgeFadeAlpha(80f, 100f, 40f), 0.0001f)
        assertEquals(0f, SnowfallPhysics.edgeFadeAlpha(100f, 100f, 40f), 0.0001f)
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
