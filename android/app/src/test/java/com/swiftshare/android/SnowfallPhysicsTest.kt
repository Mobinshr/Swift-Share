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
        assertTrue(scoop.removedMass > 0f)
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
    fun depthAtXInterpolatesBetweenAdjacentSnowSegments() {
        val profile = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
        profile[10] = 2f
        profile[11] = 6f
        assertEquals(4f, SnowfallPhysics.depthAtX(profile, 10.5f, 0f, 63f), 0.0001f)
    }

    @Test
    fun risingSnowTurnsTheThreeWifiArcsRedFromBottomToTop() {
        val iconTop = 100f
        val iconHeight = 20f

        assertEquals(0, SnowfallPhysics.coveredWifiArcCount(120f, iconTop, iconHeight))
        assertEquals(1, SnowfallPhysics.coveredWifiArcCount(113f, iconTop, iconHeight))
        assertEquals(2, SnowfallPhysics.coveredWifiArcCount(109f, iconTop, iconHeight))
        assertEquals(3, SnowfallPhysics.coveredWifiArcCount(105f, iconTop, iconHeight))
    }

    @Test
    fun wifiSnowCoverageIgnoresInvalidIconBounds() {
        assertEquals(0, SnowfallPhysics.coveredWifiArcCount(10f, 0f, 0f))
        assertEquals(0, SnowfallPhysics.coveredWifiArcCount(Float.NaN, 0f, 20f))
    }

    @Test
    fun landingFractionPlacesAFlakeExactlyOnTheSurface() {
        assertEquals(0.25f, SnowfallPhysics.landingFraction(70f, 90f, 10f, 85f)!!, 0.0001f)
        assertEquals(null, SnowfallPhysics.landingFraction(90f, 100f, 10f, 85f))
    }

    @Test
    fun collectedSnowMassCanBeDepositedBackAtTheImpactPoint() {
        val empty = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
        val restored = SnowfallPhysics.depositSnowMassAt(empty, 31.5f, 0f, 63f, 12f, 42f, 10f)
        assertEquals(12f, restored.sum(), 0.001f)
        assertTrue(restored[31] > restored[24])
        assertTrue(restored[31] > restored[40])
    }

    @Test
    fun snowflakesEnterFromAboveTheViewportInAStaggeredStream() {
        assertEquals(0f, SnowfallPhysics.staggeredSnowflakeSpawnY(0, 4, 800f), 0.0001f)
        assertEquals(-200f, SnowfallPhysics.staggeredSnowflakeSpawnY(1, 4, 800f), 0.0001f)
        assertEquals(-600f, SnowfallPhysics.staggeredSnowflakeSpawnY(3, 4, 800f), 0.0001f)
        assertEquals(0f, SnowfallPhysics.staggeredSnowflakeSpawnY(2, 4, -10f), 0.0001f)
    }

    @Test
    fun snowballTextureSpotsAreIrregularAndStayInsideTheSphere() {
        val spots = (0 until 20).map { SnowfallPhysics.snowballTextureSpot(it) }
        assertTrue(spots.all { kotlin.math.sqrt(it.x * it.x + it.y * it.y) <= 0.8f })
        assertTrue(spots.map { it.size }.distinct().size > 1)
        assertEquals(20, spots.map { it.x to it.y }.distinct().size)
    }

    @Test
    fun aPartiallyBuiltSnowballIsKeptAtTheMinimumVisibleSizeWhenSnowWasCollected() {
        assertEquals(6f, SnowfallPhysics.retainedSnowballRadius(2f, 0.4f, 6f)!!, 0.0001f)
        assertEquals(12f, SnowfallPhysics.retainedSnowballRadius(12f, 0f, 6f)!!, 0.0001f)
        assertEquals(null, SnowfallPhysics.retainedSnowballRadius(2f, 0f, 6f))
    }

    @Test
    fun snowballImpactRedistributesMassWhenTheCenterIsAlreadyPacked() {
        val profile = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
        for (index in 27..36) profile[index] = 42f
        val before = profile.sum()
        val restored = SnowfallPhysics.depositSnowMassAt(profile, 31.5f, 0f, 63f, 12f, 42f, 10f)
        assertEquals(12f, restored.sum() - before, 0.001f)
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
    fun fallingSnowballHitsTheConnectionCardTopAtTheInterpolatedImpactPoint() {
        val impactX = SnowfallPhysics.cardTopImpactX(
            previousX = 50f,
            previousY = 50f,
            nextX = 70f,
            nextY = 90f,
            radius = 10f,
            cardLeft = 20f,
            cardTop = 80f,
            cardRight = 100f
        )
        assertEquals(60f, impactX!!, 0.0001f)
    }

    @Test
    fun snowballDoesNotHitCardWhenMovingUpOrOutsideItsRoundedTopSpan() {
        assertEquals(
            null,
            SnowfallPhysics.cardTopImpactX(50f, 90f, 50f, 50f, 10f, 20f, 80f, 100f)
        )
        assertEquals(
            null,
            SnowfallPhysics.cardTopImpactX(5f, 50f, 5f, 90f, 10f, 20f, 80f, 100f)
        )
    }

    @Test
    fun horizontalSnowballThrowsExitInsteadOfBouncingAtTheScreenEdges() {
        assertTrue(SnowfallPhysics.hasExitedHorizontally(-12f, 10f, 300f))
        assertTrue(SnowfallPhysics.hasExitedHorizontally(312f, 10f, 300f))
        assertFalse(SnowfallPhysics.hasExitedHorizontally(150f, 10f, 300f))
    }

    @Test
    fun upwardThrowHasEnoughSpeedToLeaveTheTopAndReturnsWithReversedHorizontalMotion() {
        val launchY = SnowfallPhysics.upwardExitVelocity(420f, 16f, -500f)
        val returnVelocity = SnowfallPhysics.returnVelocityAtTop(700f, -1_400f)
        assertTrue(launchY < -1_000f)
        assertEquals(-574f, returnVelocity.x, 0.0001f)
        assertEquals(1_148f, returnVelocity.y, 0.0001f)
    }

    @Test
    fun recognizedSnowGesturesConsumeTheirPointerEvents() {
        assertTrue(SnowfallPhysics.shouldConsumeDrag(1))
        assertTrue(SnowfallPhysics.shouldConsumeDrag(2))
        assertTrue(SnowfallPhysics.shouldConsumeDrag(3))
    }
}
