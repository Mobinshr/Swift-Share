package com.swiftshare.android

import kotlin.math.ceil

/**
 * Estimates remaining payload-transfer time from the actual elapsed transfer time
 * and the latest sent-byte fraction. Returns null until there is enough progress
 * to make a useful estimate, or while the destination acknowledgement is pending.
 */
internal fun estimateRemainingSeconds(
    progress: Float,
    startedAtElapsedMs: Long,
    nowElapsedMs: Long
): Long? {
    if (startedAtElapsedMs <= 0L || !progress.isFinite()) return null
    val fraction = progress.coerceIn(0f, 1f)
    if (fraction < 0.015f || fraction >= 0.999f) return null

    val elapsedMs = nowElapsedMs - startedAtElapsedMs
    if (elapsedMs <= 0L) return null

    val remainingMs = elapsedMs.toDouble() * (1f - fraction) / fraction
    return ceil(remainingMs / 1_000.0).toLong().coerceAtLeast(1L)
}
