package com.swiftshare.android

internal data class SnowScoopResult(val profile: FloatArray, val removedDepth: Float, val removedMass: Float)
internal data class SnowReturnVelocity(val x: Float, val y: Float)
internal data class SnowballTextureSpot(val x: Float, val y: Float, val size: Float, val opacity: Float)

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

    fun landingFraction(
        previousCenterY: Float,
        nextCenterY: Float,
        particleRadius: Float,
        surfaceY: Float
    ): Float? {
        if (nextCenterY <= previousCenterY) return null
        val previousBottom = previousCenterY + particleRadius.coerceAtLeast(0f)
        val nextBottom = nextCenterY + particleRadius.coerceAtLeast(0f)
        if (previousBottom > surfaceY || nextBottom < surfaceY) return null
        val travel = nextBottom - previousBottom
        if (travel <= 0f) return null
        return ((surfaceY - previousBottom) / travel).coerceIn(0f, 1f)
    }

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
        if (profile.isEmpty() || right <= left || x < left || x > right) return 0f
        if (profile.size == 1) return depthAt(profile, 0)
        val position = ((x - left) / (right - left) * (profile.lastIndex)).coerceIn(0f, profile.lastIndex.toFloat())
        val lower = position.toInt().coerceIn(0, profile.lastIndex)
        val upper = (lower + 1).coerceAtMost(profile.lastIndex)
        val fraction = position - lower
        return depthAt(profile, lower) * (1f - fraction) + depthAt(profile, upper) * fraction
    }

    fun surfaceYAt(groundY: Float, profile: FloatArray, x: Float, left: Float, right: Float): Float =
        surfaceY(groundY, depthAtX(profile, x, left, right))

    /**
     * Counts the Wi-Fi arcs reached by a rising snow surface, from the lowest arc upward.
     * Coordinates use the same top-down pixel space as Compose layout bounds.
     */
    fun coveredWifiArcCount(snowSurfaceY: Float, iconTopY: Float, iconHeight: Float): Int {
        if (!snowSurfaceY.isFinite() || !iconTopY.isFinite() ||
            !iconHeight.isFinite() || iconHeight <= 0f
        ) return 0

        val arcLevelsFromBottom = floatArrayOf(0.74f, 0.54f, 0.34f)
        return arcLevelsFromBottom.count { level ->
            snowSurfaceY <= iconTopY + iconHeight * level
        }
    }

    fun accumulateAt(
        profile: FloatArray,
        index: Int,
        depositedSnow: Float,
        maximumDepth: Float
    ): FloatArray {
        if (index !in profile.indices || depositedSnow <= 0f) return profile
        val next = profile.copyOf()
        val weights = FloatArray(9)
        var totalWeight = 0f
        for (offset in -4..4) {
            val target = index + offset
            if (target !in next.indices) continue
            val distance = offset.toFloat() / 1.5f
            val gaussian = kotlin.math.exp(-0.5f * distance * distance)
            val edgeDistance = minOf(target, next.lastIndex - target).toFloat()
            val edgeProgress = (edgeDistance / 4f).coerceIn(0f, 1f)
            val edgeTaper = edgeProgress * edgeProgress * (3f - 2f * edgeProgress)
            val exposure = (0.94f + 0.06f * kotlin.math.cos(target * 0.53f)).coerceIn(0.86f, 1f)
            val weight = gaussian * exposure * edgeTaper
            weights[offset + 4] = weight
            totalWeight += weight
        }
        if (totalWeight <= 0f) return next
        for (offset in -4..4) {
            val target = index + offset
            if (target !in next.indices) continue
            val amount = depositedSnow * weights[offset + 4] / totalWeight
            next[target] = accumulate(next[target], amount, maximumDepth)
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
            return SnowScoopResult(profile, 0f, 0f)
        }

        val segmentWidth = (right - left) / profile.size
        val footprintRadius = maxOf(
            snowballRadius.coerceAtLeast(0f) * 0.82f,
            segmentWidth * 0.75f
        )
        val next = profile.copyOf()
        var removedWeighted = 0f
        var totalWeight = 0f
        var removedMass = 0f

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
            removedMass += removed
            totalWeight += weight
        }

        val removedDepth = if (totalWeight > 0f) removedWeighted / totalWeight else 0f
        return SnowScoopResult(next, removedDepth, removedMass)
    }

    fun depositSnowMassAt(
        profile: FloatArray,
        x: Float,
        left: Float,
        right: Float,
        snowMass: Float,
        maximumDepth: Float,
        snowballRadius: Float
    ): FloatArray {
        if (profile.isEmpty() || right <= left || snowMass <= 0f) return profile
        val center = segmentIndex(x, left, right, profile.size) ?: return profile
        val segmentWidth = (right - left) / profile.size
        val sigma = (snowballRadius.coerceAtLeast(1f) / segmentWidth.coerceAtLeast(0.5f) * 0.55f)
            .coerceIn(0.9f, 3.2f)
        val reach = kotlin.math.ceil(sigma * 3f).toInt().coerceIn(2, 10)
        val next = profile.copyOf()
        val weights = FloatArray(profile.size)
        var totalWeight = 0f
        for (index in (center - reach).coerceAtLeast(0)..(center + reach).coerceAtMost(profile.lastIndex)) {
            val distance = (index - center).toFloat() / sigma
            val gaussian = kotlin.math.exp(-0.5f * distance * distance)
            val edgeDistance = minOf(index, profile.lastIndex - index).toFloat()
            val edgeProgress = (edgeDistance / 4f).coerceIn(0f, 1f)
            val edgeTaper = 0.78f + 0.22f * edgeProgress * edgeProgress * (3f - 2f * edgeProgress)
            val weight = gaussian * edgeTaper
            weights[index] = weight
            totalWeight += weight
        }
        if (totalWeight <= 0f) return next
        var remainingMass = snowMass
        for (pass in next.indices) {
            if (remainingMass <= 0.0001f) break
            var availableWeight = 0f
            for (index in weights.indices) {
                if (weights[index] > 0f && next[index] < maximumDepth) {
                    availableWeight += weights[index]
                }
            }
            if (availableWeight <= 0f) break
            var distributed = 0f
            for (index in weights.indices) {
                if (weights[index] <= 0f || next[index] >= maximumDepth) continue
                val requested = remainingMass * weights[index] / availableWeight
                val added = minOf(requested, (maximumDepth - next[index]).coerceAtLeast(0f))
                next[index] += added
                distributed += added
            }
            if (distributed <= 0.0001f) break
            remainingMass -= distributed
        }
        return next
    }

    fun staggeredSnowflakeSpawnY(index: Int, count: Int, viewportHeight: Float): Float {
        require(count > 0 && index in 0 until count)
        return -viewportHeight.coerceAtLeast(0f) * index / count.toFloat()
    }

    fun snowballTextureSpot(index: Int, count: Int = 20): SnowballTextureSpot {
        require(count > 0 && index in 0 until count)
        val angle = index * 2.3999631f + kotlin.math.sin(index * 1.71f) * 0.14f
        val radialJitter = 0.93f + 0.07f * kotlin.math.cos(index * 2.17f)
        val radial = kotlin.math.sqrt((index + 0.5f) / count.toFloat()) * 0.78f * radialJitter
        return SnowballTextureSpot(
            x = kotlin.math.cos(angle) * radial,
            y = kotlin.math.sin(angle) * radial,
            size = 0.018f + (index * 7 % 6) * 0.004f,
            opacity = 0.20f + (index * 5 % 7) * 0.025f
        )
    }

    fun retainedSnowballRadius(currentRadius: Float, collectedSnowMass: Float, minimumVisibleRadius: Float): Float? {
        val safeRadius = currentRadius.coerceAtLeast(0f)
        val minimumRadius = minimumVisibleRadius.coerceAtLeast(0f)
        if (safeRadius < minimumRadius && collectedSnowMass <= 0.0001f) return null
        return safeRadius.coerceAtLeast(minimumRadius)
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
