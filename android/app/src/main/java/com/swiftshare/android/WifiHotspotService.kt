package com.swiftshare.android

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.Service
import android.content.pm.ServiceInfo
import android.content.Context
import android.content.Intent
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import androidx.core.app.NotificationCompat

/**
 * Keeps an active phone-hosted Wi-Fi transfer session alive while the app UI
 * is backgrounded. The service owns the LocalOnlyHotspotReservation once it
 * has been offered by MainActivity and releases it when the session stops.
 *
 * Android can still stop a hotspot or terminate this process; this service
 * reduces avoidable sleep-related interruptions but cannot override the OS.
 */
internal class WifiHotspotService : Service() {
    private var hotspotReservation: WifiManager.LocalOnlyHotspotReservation? = null
    private var wakeLock: PowerManager.WakeLock? = null
    private var wifiLock: WifiManager.WifiLock? = null
    private var running = false

    private val handler = Handler(Looper.getMainLooper())
    private val wakeLockRenewal = object : Runnable {
        override fun run() {
            if (!running) return
            renewWakeLock()
            handler.postDelayed(this, WAKE_LOCK_RENEW_INTERVAL_MS)
        }
    }

    override fun onCreate() {
        super.onCreate()
        synchronized(RESERVATION_LOCK) {
            activeInstance = this
            pendingReservation?.let(::adoptReservation)
            pendingReservation = null
        }
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        ensureNotificationChannel()
        val notification: Notification = NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle("Swift Share")
            .setContentText("Wi-Fi file sharing is active")
            .setSmallIcon(R.drawable.ic_stat_swift_share)
            .setCategory(NotificationCompat.CATEGORY_SERVICE)
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .build()

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            startForeground(
                NOTIFICATION_ID,
                notification,
                ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE
            )
        } else {
            startForeground(NOTIFICATION_ID, notification)
        }

        running = true
        acquireWifiLock()
        handler.removeCallbacks(wakeLockRenewal)
        renewWakeLock()
        handler.postDelayed(wakeLockRenewal, WAKE_LOCK_RENEW_INTERVAL_MS)

        synchronized(RESERVATION_LOCK) {
            pendingReservation?.let(::adoptReservation)
            pendingReservation = null
        }
        return START_NOT_STICKY
    }

    private fun acquireWifiLock() {
        if (wifiLock?.isHeld == true) return
        try {
            val manager = applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager
            val lock = manager.createWifiLock(
                WifiManager.WIFI_MODE_FULL_LOW_LATENCY,
                "SwiftShare:WifiTransfer"
            )
            lock.setReferenceCounted(false)
            if (!lock.isHeld) lock.acquire()
            wifiLock = lock
        } catch (error: Exception) {
            DiagnosticLogger.warning("Wi-Fi", "Could not acquire the Wi-Fi performance lock: ${error.message}")
        }
    }

    private fun renewWakeLock() {
        try {
            val manager = getSystemService(Context.POWER_SERVICE) as PowerManager
            wakeLock?.let { current ->
                if (current.isHeld) current.release()
            }
            wakeLock = manager.newWakeLock(
                PowerManager.PARTIAL_WAKE_LOCK,
                "SwiftShare:TransferWake"
            ).apply {
                setReferenceCounted(false)
                acquire(WAKE_LOCK_TIMEOUT_MS)
            }
        } catch (error: Exception) {
            DiagnosticLogger.warning("Wi-Fi", "Could not acquire the transfer wake lock: ${error.message}")
        }
    }

    private fun adoptReservation(reservation: WifiManager.LocalOnlyHotspotReservation) {
        if (hotspotReservation === reservation) return
        try { hotspotReservation?.close() } catch (_: Exception) { }
        hotspotReservation = reservation
    }

    private fun releaseHotspotReservation() {
        try { hotspotReservation?.close() } catch (_: Exception) { }
        hotspotReservation = null
    }

    private fun ensureNotificationChannel() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) return
        val channel = NotificationChannel(
            CHANNEL_ID,
            "Swift Share Wi-Fi transfer",
            NotificationManager.IMPORTANCE_LOW
        ).apply {
            description = "Keeps an active local Wi-Fi file transfer available in the background."
        }
        getSystemService(NotificationManager::class.java).createNotificationChannel(channel)
    }

    override fun onDestroy() {
        running = false
        handler.removeCallbacks(wakeLockRenewal)
        try { if (wifiLock?.isHeld == true) wifiLock?.release() } catch (_: Exception) { }
        wifiLock = null
        try { if (wakeLock?.isHeld == true) wakeLock?.release() } catch (_: Exception) { }
        wakeLock = null
        releaseHotspotReservation()

        synchronized(RESERVATION_LOCK) {
            if (activeInstance === this) activeInstance = null
            try { pendingReservation?.close() } catch (_: Exception) { }
            pendingReservation = null
        }
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    companion object {
        private const val CHANNEL_ID = "swift_share_hotspot"
        private const val NOTIFICATION_ID = 43820
        private const val WAKE_LOCK_TIMEOUT_MS = 60 * 60 * 1000L
        private const val WAKE_LOCK_RENEW_INTERVAL_MS = 50 * 60 * 1000L

        private val RESERVATION_LOCK = Any()
        @Volatile private var activeInstance: WifiHotspotService? = null
        private var pendingReservation: WifiManager.LocalOnlyHotspotReservation? = null

        fun offerReservation(reservation: WifiManager.LocalOnlyHotspotReservation) {
            synchronized(RESERVATION_LOCK) {
                val active = activeInstance
                if (active != null) {
                    active.adoptReservation(reservation)
                } else {
                    if (pendingReservation !== reservation) {
                        try { pendingReservation?.close() } catch (_: Exception) { }
                        pendingReservation = reservation
                    }
                }
            }
        }

        fun release(context: Context) {
            synchronized(RESERVATION_LOCK) {
                try { pendingReservation?.close() } catch (_: Exception) { }
                pendingReservation = null
                activeInstance?.releaseHotspotReservation()
            }
            context.stopService(Intent(context, WifiHotspotService::class.java))
        }
    }
}
