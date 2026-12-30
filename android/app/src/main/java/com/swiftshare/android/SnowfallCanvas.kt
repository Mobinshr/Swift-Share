package com.swiftshare.android

import androidx.compose.foundation.Canvas
import androidx.compose.runtime.Composable
import androidx.compose.runtime.MutableFloatState
import androidx.compose.runtime.MutableIntState
import androidx.compose.runtime.MutableState
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.unit.dp
import kotlin.math.cos
import kotlin.math.sin

internal data class SnowfallFlake(
    var normalizedX: Float,
    var xPx: Float,
    var yPx: Float,
    val speedPxPerSecond: Float,
    val radiusPx: Float,
    val windPxPerSecond: Float,
    val swayPhase: Float,
    val gustAmplitudePx: Float,
    val gustFrequency: Float,
    val verticalFlutterPxPerSecond: Float,
    val rotationSpeedRadiansPerSecond: Float,
    var rotationRadians: Float = 0f,
    var alpha: Float = 1f
)

internal data class InteractiveSnowball(
    var center: Offset,
    val radiusPx: Float,
    var velocity: Offset = Offset.Zero,
    var isFlying: Boolean = false,
    var isOnSnowPile: Boolean = false,
    var rotationRadians: Float = 0f,
    var angularVelocity: Float = 0f,
    var hasExitedTop: Boolean = false,
    var topReturnDelaySeconds: Float = 0f,
    var snowMass: Float = 0f
)

internal data class SnowBurstParticle(
    val position: Offset,
    val velocity: Offset,
    val life: Float
)

@Composable
internal fun SnowfallCanvas(
    modifier: Modifier,
    frameState: androidx.compose.runtime.MutableIntState,
    snowProfileState: androidx.compose.runtime.MutableState<FloatArray>,
    groundYState: androidx.compose.runtime.MutableFloatState,
    groundLeftState: androidx.compose.runtime.MutableFloatState,
    groundRightState: androidx.compose.runtime.MutableFloatState,
    flakes: List<SnowfallFlake>,
    snowballs: List<InteractiveSnowball>,
    particlesState: androidx.compose.runtime.MutableState<List<SnowBurstParticle>>,
    buildingRadiusState: androidx.compose.runtime.MutableFloatState,
    buildingCenterState: androidx.compose.runtime.MutableState<Offset>,
    onSizeChanged: (androidx.compose.ui.unit.IntSize) -> Unit
) {
    val frame = frameState.intValue
    val profile = snowProfileState.value
    val groundY = groundYState.floatValue
    val groundLeft = groundLeftState.floatValue
    val groundRight = groundRightState.floatValue
    val particles = particlesState.value
    val buildingRadius = buildingRadiusState.floatValue
    val buildingCenter = buildingCenterState.value
    Canvas(modifier = modifier.onSizeChanged(onSizeChanged)) {
        val widthPx = size.width.coerceAtLeast(1f)
        val groundLine = groundY.takeIf { it > 0f } ?: (size.height - 44.dp.toPx())
        val safeGroundY = groundLine.coerceIn(44.dp.toPx(), size.height - 4.dp.toPx())
        val left = groundLeft.coerceIn(0f, widthPx)
        val right = groundRight.takeIf { it > left + 1f }?.coerceIn(left + 1f, widthPx) ?: widthPx
        val supportWidth = (right - left).coerceAtLeast(1f)
        val maxDepth = SnowfallPhysics.maximumDepth(profile)
        val snowPath = Path().apply {
            for (index in profile.indices) {
                val x = left + supportWidth * index / (profile.size - 1).coerceAtLeast(1)
                val localGroundY = SnowfallPhysics.roundedGroundY(
                    safeGroundY, x, left, right, 22.dp.toPx()
                )
                val wave = sin(index * 1.18f + frame * 0.018f) * (0.28f + profile[index] * 0.025f)
                val y = (localGroundY - profile[index] + wave).coerceIn(0f, localGroundY + 2.dp.toPx())
                if (index == 0) moveTo(x, y) else lineTo(x, y)
            }
            for (index in profile.indices.reversed()) {
                val x = left + supportWidth * index / (profile.size - 1).coerceAtLeast(1)
                val localGroundY = SnowfallPhysics.roundedGroundY(
                    safeGroundY, x, left, right, 22.dp.toPx()
                )
                lineTo(x, localGroundY + 2.dp.toPx())
            }
            close()
        }

        flakes.forEachIndexed { index, flake ->
            val x = flake.xPx.coerceIn(0f, widthPx)
            val alpha = (flake.alpha * (0.68f + (index % 4) * 0.075f)).coerceIn(0f, 1f)
            if (alpha > 0.01f) {
                val center = Offset(x, flake.yPx)
                if (flake.radiusPx >= 1.25f.dp.toPx()) {
                    drawCircle(
                        Color.White.copy(alpha = alpha * 0.12f),
                        radius = flake.radiusPx * 2.2f,
                        center = center
                    )
                    repeat(3) { arm ->
                        val angle = flake.rotationRadians + arm * (Math.PI.toFloat() / 3f)
                        val armX = cos(angle) * flake.radiusPx * 1.65f
                        val armY = sin(angle) * flake.radiusPx * 1.65f
                        drawLine(
                            Color.White.copy(alpha = alpha * 0.38f),
                            Offset(center.x - armX, center.y - armY),
                            Offset(center.x + armX, center.y + armY),
                            strokeWidth = (flake.radiusPx * 0.22f).coerceAtLeast(0.45f)
                        )
                    }
                    drawLine(
                        Color.White.copy(alpha = alpha * 0.20f),
                        Offset(x - flake.windPxPerSecond * 0.035f, flake.yPx - flake.radiusPx * 2.5f),
                        Offset(x, flake.yPx + flake.radiusPx * 1.7f),
                        strokeWidth = (flake.radiusPx * 0.42f).coerceAtLeast(0.45f)
                    )
                }
                drawCircle(
                    color = Color.White.copy(alpha = alpha),
                    radius = flake.radiusPx,
                    center = center
                )
            }
        }

        drawPath(snowPath, Color(0xFFEAF6FF).copy(alpha = 0.98f))
        for (index in 0 until profile.lastIndex) {
            val x1 = left + supportWidth * index / (profile.size - 1).coerceAtLeast(1)
            val x2 = left + supportWidth * (index + 1) / (profile.size - 1).coerceAtLeast(1)
            val y1 = SnowfallPhysics.roundedGroundY(
                safeGroundY, x1, left, right, 22.dp.toPx()
            ) - profile[index]
            val y2 = SnowfallPhysics.roundedGroundY(
                safeGroundY, x2, left, right, 22.dp.toPx()
            ) - profile[index + 1]
            drawLine(
                Color.White.copy(alpha = 0.90f),
                Offset(x1, y1),
                Offset(x2, y2),
                strokeWidth = 1.2.dp.toPx()
            )
        }

        particles.forEach { particle ->
            drawCircle(
                Color.White.copy(alpha = (particle.life / 0.68f).coerceIn(0f, 1f)),
                radius = 2.2.dp.toPx(),
                center = particle.position
            )
        }

        snowballs.forEach { ball ->
            drawRealisticSnowball(ball.center, ball.radiusPx, ball.rotationRadians, ball.isOnSnowPile)
        }

        if (buildingRadius > 0f) {
            drawRealisticSnowball(buildingCenter, buildingRadius, frame * 0.025f, true)
        }
    }
}

private fun androidx.compose.ui.graphics.drawscope.DrawScope.drawRealisticSnowball(
    center: Offset,
    radius: Float,
    rotationRadians: Float,
    isRestingOnSnow: Boolean
) {
    if (radius <= 0.5f) return

    // Contact shadows belong to resting balls, not to balls currently held or flying.
    if (isRestingOnSnow) {
        drawOval(
            color = Color(0xFF536F80).copy(alpha = 0.22f),
            topLeft = Offset(center.x - radius * 0.94f, center.y + radius * 0.48f),
            size = androidx.compose.ui.geometry.Size(radius * 1.88f, radius * 0.56f)
        )
        drawOval(
            color = Color(0xFF536F80).copy(alpha = 0.16f),
            topLeft = Offset(center.x - radius * 0.66f, center.y + radius * 0.52f),
            size = androidx.compose.ui.geometry.Size(radius * 1.32f, radius * 0.34f)
        )
    }
    drawCircle(
        brush = Brush.radialGradient(
            colors = listOf(
                Color(0xFFFFFFFF),
                Color(0xFFF0F7FC),
                Color(0xFFDCEAF2),
                Color(0xFFC1D3DE),
                Color(0xFF9FB5C3)
            ),
            center = center + Offset(-radius * 0.34f, -radius * 0.38f),
            radius = radius * 1.48f
        ),
        radius = radius,
        center = center
    )

    // A low-contrast underside gives the packed snow some volume without a hard band.
    drawOval(
        color = Color(0xFF819BAB).copy(alpha = 0.18f),
        topLeft = Offset(center.x - radius * 0.55f, center.y + radius * 0.20f),
        size = androidx.compose.ui.geometry.Size(radius * 1.10f, radius * 0.46f)
    )

    val highlightCenter = center + Offset(-radius * 0.34f, -radius * 0.38f)
    drawCircle(
        brush = Brush.radialGradient(
            colors = listOf(
                Color.White.copy(alpha = 0.76f),
                Color.White.copy(alpha = 0.28f),
                Color.Transparent
            ),
            center = highlightCenter,
            radius = radius * 0.31f
        ),
        radius = radius * 0.24f,
        center = highlightCenter
    )

    // Golden-angle spacing avoids the old evenly-spaced polka-dot pattern.
    val spotCount = 20
    repeat(spotCount) { index ->
        val spot = SnowfallPhysics.snowballTextureSpot(index, spotCount)
        val rotationCos = kotlin.math.cos(rotationRadians)
        val rotationSin = kotlin.math.sin(rotationRadians)
        val rotatedX = spot.x * rotationCos - spot.y * rotationSin
        val rotatedY = spot.x * rotationSin + spot.y * rotationCos
        val spotCenter = center + Offset(rotatedX * radius, rotatedY * radius)
        val grainRadius = (radius * spot.size).coerceAtLeast(0.38f)
        drawOval(
            color = Color(0xFF8DA8B8).copy(alpha = spot.opacity),
            topLeft = Offset(
                spotCenter.x - grainRadius * 1.25f,
                spotCenter.y - grainRadius * 0.82f
            ),
            size = androidx.compose.ui.geometry.Size(grainRadius * 2.5f, grainRadius * 1.64f)
        )
        drawCircle(
            Color.White.copy(alpha = 0.54f),
            radius = (grainRadius * 0.34f).coerceAtLeast(0.28f),
            center = spotCenter + Offset(-grainRadius * 0.45f, -grainRadius * 0.48f)
        )
        if (index % 4 == 0) {
            val streakLength = grainRadius * 1.9f
            drawLine(
                Color.White.copy(alpha = 0.24f),
                start = spotCenter + Offset(-streakLength * 0.5f, -grainRadius * 0.18f),
                end = spotCenter + Offset(streakLength * 0.5f, grainRadius * 0.18f),
                strokeWidth = (grainRadius * 0.38f).coerceAtLeast(0.35f)
            )
        }
    }
}
