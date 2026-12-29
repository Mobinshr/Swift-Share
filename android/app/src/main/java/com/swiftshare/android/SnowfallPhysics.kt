package com.swiftshare.android

internal object SnowfallPhysics {
    fun surfaceY(groundY: Float, snowDepth: Float): Float =
        (groundY - snowDepth.coerceAtLeast(0f)).coerceAtLeast(0f)

    fun accumulate(currentDepth: Float, depositedSnow: Float, maximumDepth: Float): Float =
        (currentDepth.coerceAtLeast(0f) + depositedSnow.coerceAtLeast(0f))
            .coerceIn(0f, maximumDepth.coerceAtLeast(0f))

    fun hasLanded(particleCenterY: Float, particleRadius: Float, surfaceY: Float): Boolean =
        particleCenterY + particleRadius.coerceAtLeast(0f) >= surfaceY

    fun shouldConsumeDrag(gestureMode: Int): Boolean = gestureMode in 1..3
}
