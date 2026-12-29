package com.swiftshare.android

internal data class SnowScoopResult(val profile: FloatArray, val removedDepth: Float)
internal data class SnowReturnVelocity(val x: Float, val y: Float)

internal object SnowfallPhysics {
    const val PROFILE_SEGMENTS = 64

    fun surfaceY(groundY: Float, snowDepth: Float): Float =
        (groundY - snowDepth.coerceAtLeast(0f)).coerceAtLeast(0f)

    fun roundedGroundY(
        groundY: Float,
        x: Float,
        left: Float,
        right: Float,
        cornerRadius: Float
    ): Float {
        if (right <= left || cornerRadius <= 0f) return groundY
        val radius = cornerRadius.coerceAtMost((right - left) * 0.5f)
        val distanceFromLeft = (x - left).coerceIn(0f, radius)
        val distanceFromRight = (right - x).coerceIn(0f, radius)
        val leftOffset = radius - kotlin.math.sqrt(
            (radius * radius - (radius - distanceFromLeft) * (radius - distanceFromLeft))
                .coerceAtLeast(0f)
        )
        val rightOffset = radius - kotlin.math.sqrt(
            (radius * radius - (radius - distanceFromRight) * (radius - distanceFromRight))
                .coerceAtLeast(0f)
        )
        return groundY + maxOf(leftOffset, rightOffset)
    }

    fun accumulate(currentDepth: Float, depositedSnow: Float, maximumDepth: Float): Float =
        (currentDepth.coerceAtLeast(0f) + depositedSnow.coerceAtLeast(0f))
            .coerceIn(0f, maximumDepth.coerceAtLeast(0f))

    fun hasLanded(particleCenterY: Float, particleRadius: Float, surfaceY: Float): Boolean =
        particleCenterY + particleRadius.coerceAtLeast(0f) >= surfaceY

    fun isInsideSupport(x: Float, left: Float, right: Float): Boolean =
        right > left && x >= left && x <= right

    fun edgeFadeAlpha(y: Float, groundY: Float, fadeDistance: Float): Float {
        if (fadeDistance <= 0f) return if (y < groundY) 1f else 0f
        return ((groundY - y) / fadeDistance).coerceIn(0f, 1f)
    }

    fun segmentIndex(x: Float, left: Float, right: Float, segmentCount: Int = PROFILE_SEGMENTS): Int? {
        if (segmentCount <= 0 || right <= left || x < left || x > right) return null
        val normalized = ((x - left) / (right - left)).coerceIn(0f, 0.999999f)
        return (normalized * segmentCount).toInt().coerceIn(0, segmentCount - 1)
    }

    fun depthAt(profile: FloatArray, index: Int): Float =
        profile.getOrNull(index)?.coerceAtLeast(0f) ?: 0f

    fun depthAtX(profile: FloatArray, x: Float, left: Float, right: Float): Float {
        val index = segmentIndex(x, left, right, profile.size) ?: return 0f
        return depthAt(profile, index)
    }

    fun surfaceYAt(groundY: Float, profile: FloatArray, x: Float, left: Float, right: Float): Float =
        surfaceY(groundY, depthAtX(profile, x, left, right))

    fun accumulateAt(
        profile: FloatArray,
        index: Int,
        depositedSnow: Float,
        maximumDepth: Float
    ): FloatArray {
        if (index !in profile.indices || depositedSnow <= 0f) return profile
        val next = profile.copyOf()
        for (offset in -2..2) {
            val target = index + offset
            if (target !in next.indices) continue
            val spread = when (kotlin.math.abs(offset)) {
                0 -> 1f
                1 -> 0.30f
                else -> 0.10f
            }
            // Fade the mound over the rounded card corners instead of ending in a hard vertical edge.
            val edgeDistance = minOf(target, next.lastIndex - target).toFloat()
            val edgeProgress = (edgeDistance / 4f).coerceIn(0f, 1f)
            val edgeTaper = edgeProgress * edgeProgress * (3f - 2f * edgeProgress)
            // Small exposure differences create wind-swept patches and sheltered drifts.
            val exposure = (0.72f + 0.28f * kotlin.math.cos(target * 0.83f)).coerceIn(0.44f, 1f)
            next[target] = accumulate(
                next[target],
                depositedSnow * spread * exposure * edgeTaper,
                maximumDepth
            )
        }
        return next
    }

    fun eraseAt(
        profile: FloatArray,
        index: Int,
        amount: Float
    ): FloatArray {
        if (index !in profile.indices || amount <= 0f) return profile
        val next = profile.copyOf()
        for (offset in -2..2) {
            val target = index + offset
            if (target !in next.indices) continue
            val spread = when (kotlin.math.abs(offset)) {
                0 -> 1f
                1 -> 0.62f
                else -> 0.24f
            }
            next[target] = (next[target] - amount * spread).coerceAtLeast(0f)
        }
        return next
    }

    fun scoopAt(
        profile: FloatArray,
        centerX: Float,
        left: Float,
        right: Float,
        snowballRadius: Float,
        traveledDistance: Float,
        scoopRate: Float = 0.20f
    ): SnowScoopResult {
        if (profile.isEmpty() || right <= left || traveledDistance <= 0f || scoopRate <= 0f) {
            return SnowScoopResult(profile, 0f)
        }

        val segmentWidth = (right - left) / profile.size
        val footprintRadius = maxOf(
            snowballRadius.coerceAtLeast(0f) * 0.82f,
            segmentWidth * 0.75f
        )
        val next = profile.copyOf()
        var removedWeighted = 0f
        var totalWeight = 0f

        for (index in next.indices) {
            val segmentCenter = left + (index + 0.5f) * segmentWidth
            val normalizedDistance = kotlin.math.abs(segmentCenter - centerX) / footprintRadius
            if (normalizedDistance > 1f) continue

            val weight = (1f - normalizedDistance * normalizedDistance).coerceAtLeast(0f)
            if (weight <= 0f) continue

            val available = next[index].coerceAtLeast(0f)
            val requested = traveledDistance * scoopRate * weight
            val removed = minOf(available, requested)
            next[index] = (available - removed).coerceAtLeast(0f)
            removedWeighted += removed * weight
            totalWeight += weight
        }

        val removedDepth = if (totalWeight > 0f) removedWeighted / totalWeight else 0f
        return SnowScoopResult(next, removedDepth)
    }

    fun maximumDepth(profile: FloatArray): Float =
        profile.maxOrNull()?.coerceAtLeast(0f) ?: 0f

    fun hasExitedHorizontally(centerX: Float, radius: Float, width: Float): Boolean =
        centerX + radius < 0f || centerX - radius > width

    fun cardTopImpactX(
        previousX: Float,
        previousY: Float,
        nextX: Float,
        nextY: Float,
        radius: Float,
        cardLeft: Float,
        cardTop: Float,
        cardRight: Float
    ): Float? {
        if (nextY <= previousY || cardRight - cardLeft <= radius * 2f) return null
        val previousBottom = previousY + radius
        val nextBottom = nextY + radius
        if (previousBottom > cardTop || nextBottom < cardTop) return null
        val fraction = ((cardTop - previousBottom) / (nextY - previousY)).coerceIn(0f, 1f)
        val impactX = previousX + (nextX - previousX) * fraction
        return impactX.takeIf { it >= cardLeft + radius && it <= cardRight - radius }
    }

    fun upwardExitVelocity(
        centerY: Float,
        radius: Float,
        velocityY: Float,
        gravity: Float = 1_600f,
        maximumSpeed: Float = 2_800f
    ): Float {
        if (velocityY >= -280f) return velocityY
        val distanceToExit = (centerY + radius + 12f).coerceAtLeast(0f)
        val requiredSpeed = kotlin.math.sqrt(2f * gravity.coerceAtLeast(1f) * distanceToExit)
        return -maxOf(kotlin.math.abs(velocityY), requiredSpeed).coerceAtMost(maximumSpeed)
    }

    fun returnVelocityAtTop(velocityX: Float, velocityY: Float, retention: Float = 0.82f) =
        SnowReturnVelocity(
            x = -velocityX * retention.coerceIn(0f, 1f),
            y = kotlin.math.abs(velocityY) * retention.coerceIn(0f, 1f)
        )

    fun shouldConsumeDrag(gestureMode: Int): Boolean = gestureMode in 1..3
}
