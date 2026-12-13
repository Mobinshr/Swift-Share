package com.swiftshare.android

/**
 * Limits progress callbacks during large transfers to avoid excessive UI-thread work.
 * The final update is always allowed through.
 */
internal class ProgressUpdateLimiter(
    private val minimumIntervalMs: Long = 120L
) {
    private var lastUpdateAtMs: Long? = null

    init {
        require(minimumIntervalMs > 0L) { "The progress interval must be positive." }
    }

    fun shouldUpdate(nowMs: Long, force: Boolean = false): Boolean {
        val last = lastUpdateAtMs
        if (force || last == null || nowMs - last >= minimumIntervalMs) {
            lastUpdateAtMs = nowMs
            return true
        }
        return false
    }
}
