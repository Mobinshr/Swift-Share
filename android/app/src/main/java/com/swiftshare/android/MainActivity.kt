package com.swiftshare.android

import android.Manifest
import android.graphics.Bitmap
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.material3.LocalTextStyle
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.Brush
import androidx.compose.animation.animateContentSize
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.draw.clip
import androidx.compose.material3.Icon
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.material.icons.rounded.Update
import androidx.compose.material.icons.rounded.Send
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Info
import androidx.compose.material.icons.rounded.FolderOpen
import androidx.compose.material.icons.rounded.Download
import androidx.compose.material.icons.rounded.Devices
import androidx.compose.material.icons.rounded.CheckCircle
import androidx.compose.material.icons.rounded.QrCodeScanner
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.ArrowBack
import androidx.compose.material.icons.Icons
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.clickable
import androidx.compose.foundation.background
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import android.annotation.SuppressLint
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.ClipboardManager
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.location.LocationManager
import android.net.Uri
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.Bundle
import android.os.Environment
import android.os.StatFs
import android.os.SystemClock
import android.provider.MediaStore
import android.provider.OpenableColumns
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text as MaterialText
import androidx.compose.material3.TextButton
import androidx.compose.material3.Switch
import androidx.compose.material3.Checkbox
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.delay
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.InputStream
import java.io.OutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketException
import java.net.SocketTimeoutException
import java.security.MessageDigest
import kotlin.coroutines.resume
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter

private const val MINIMUM_FREE_SPACE = 16L * 1024L * 1024L
private const val TRANSFER_IDLE_TIMEOUT_MS = 120_000L


private object SharePalette {
    val Background = Color(0xFF0A1020)
    val Surface = Color(0xFF121C2D)
    val SurfaceRaised = Color(0xFF22344D)
    val SurfaceSoft = Color(0xFF293A53)
    val Primary = Color(0xFF8EB9FF)
    val PrimaryDeep = Color(0xFF234A76)
    val Mint = Color(0xFF75E2C3)
    val Text = Color(0xFFF4F7FC)
    val Muted = Color(0xFFA8B7CC)
}

private data class PreparedTransferFile(val file: File, val name: String, val size: Long, val sha256: ByteArray)


private const val UPDATE_PREFS = "swift_share_update"
private const val PENDING_UPDATE_VERSION = "pending_update_version"
private const val UPDATE_APK_FILE = "swift-share-update.apk"
private const val UPDATE_CHECK_INTERVAL_MS = 6L * 60L * 60L * 1000L
private const val PERMISSIONS_INTRO_SEEN = "permissions_intro_seen"

private fun cleanupInstalledUpdate(context: Context) {
    val preferences = context.getSharedPreferences(UPDATE_PREFS, Context.MODE_PRIVATE)
    val pendingVersion = preferences.getString(PENDING_UPDATE_VERSION, null)
    if (pendingVersion == BuildConfig.VERSION_NAME) {
        File(context.cacheDir, UPDATE_APK_FILE).delete()
        preferences.edit().remove(PENDING_UPDATE_VERSION).apply()
    }
}

class UpdateCleanupReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        if (intent?.action == Intent.ACTION_MY_PACKAGE_REPLACED) {
            cleanupInstalledUpdate(context)
        }
    }
}

class MainActivity : ComponentActivity() {
    private val wifiPeers = mutableStateListOf<WifiPeer>()
    private var selectedWifiHost by mutableStateOf("")
    private var wifiStatus by mutableStateOf("هم‌اکنون دستگاهی جست‌وجو نشده است.")
    private var groupInvitation by mutableStateOf("")
    private var showGroupInvitationDialog by mutableStateOf(false)
    private var groupInviteSecret: ByteArray? = null
    private var wifiReceiving by mutableStateOf(false)
    private var showQrScanner by mutableStateOf(false)
    private var pendingWifiUris: List<Uri> = emptyList()
    private var language by mutableStateOf("fa")
    private var showPermissionsIntro by mutableStateOf(false)
    private var dontShowPermissionsIntro by mutableStateOf(false)
    private var appServicesStarted = false
    private var showSettings by mutableStateOf(false)
    private var status by mutableStateOf("در حال آماده‌سازی اتصال مستقیم")
    private var progress by mutableFloatStateOf(0f)
    private var sendInProgress by mutableStateOf(false)
    private var sendJob: Job? = null
    @Volatile private var activePreparedSendFile: File? = null
    private var history by mutableStateOf("هنوز انتقالی انجام نشده است")
    private var incomingDeviceName by mutableStateOf<String?>(null)
    private var incomingApproval: CompletableDeferred<Boolean>? = null
    private var updateStatus by mutableStateOf("نسخه فعلی: " + BuildConfig.VERSION_NAME)
    private var updateBusy by mutableStateOf(false)
    private var updateRetryAvailable by mutableStateOf(false)
    private var updateProgress by mutableFloatStateOf(0f)
    private var availableUpdate by mutableStateOf<AppUpdate?>(null)
    private var showUpdateDialog by mutableStateOf(false)
    private var updateFeedback by mutableStateOf<String?>(null)
    private var downloadedApk by mutableStateOf<File?>(null)
    private var wifiServerSocket: ServerSocket? = null
    private var wifiDiscoverySocket: DatagramSocket? = null
    private var activeWifiSocket: Socket? = null
    private var activeWifiSendSocket: Socket? = null
    private var wifiReceiveJob: Job? = null
    private var wifiMulticastLock: WifiManager.MulticastLock? = null
    private var wifiHotspotReservation: WifiManager.LocalOnlyHotspotReservation? = null
    private var wifiHotspotStartRequested = false
    private var wifiHotspotName by mutableStateOf("")
    private var wifiHotspotPassword by mutableStateOf("")
    private var wifiHotspotStatus by mutableStateOf("در حال آماده‌سازی نقطه اتصال گوشی…")
    private var browserShareRunning by mutableStateOf(false)
    private var browserShareUrl by mutableStateOf("")
    private var browserShareStatus by mutableStateOf("برای اتصال از مرورگر، اشتراک‌گذاری را روشن کن.")
    @Volatile private var browserShareServer: LocalWebShareServer? = null
    private var wifiLocationRequired by mutableStateOf(false)
    private var groupJoinRequested = false
    private var manualHotspotSetupPending = false
    private var groupCreationPending = false
    private var groupManualFallbackAttempted = false
    private var groupManualFallbackActive = false
    private var groupSetupJob: Job? = null

    private val qrPermissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) showQrScanner = true
            else wifiStatus = "برای اسکن کد QR، مجوز دوربین لازم است."
        }
    private val hotspotPermissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) {
                if (groupCreationPending) prepareWifiGroupNetwork() else startWifiHotspot()
            } else {
                wifiHotspotStatus = "برای ایجاد نقطه اتصال مستقیم، مجوز لازم را تأیید کن."
                if (groupCreationPending) {
                    wifiStatus = "ساخت گروه متوقف شد؛ برای ادامه، مجوز Wi-Fi نزدیک را از تنظیمات برنامه فعال کن."
                }
            }
        }
    private val initialPermissionsRequest =
        registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) {
            completePermissionsIntro()
        }
    private val filePicker =
        registerForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
            if (uris.isNotEmpty()) sendWifiFiles(uris)
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        DiagnosticLogger.initialize(this)
        cleanupInstalledUpdate(this)
        val appPreferences = getSharedPreferences("swift_share_settings", MODE_PRIVATE)
        language = appPreferences.getString("language", "fa") ?: "fa"
        AppLanguage.currentLanguage = language
        dontShowPermissionsIntro = appPreferences.getBoolean(PERMISSIONS_INTRO_SEEN, false)
        showPermissionsIntro = !dontShowPermissionsIntro
        setContent {
            CompositionLocalProvider(
                LocalLayoutDirection provides AppLanguage.layoutDirection(language)
            ) {
            MaterialTheme(colorScheme = darkColorScheme(
                primary = SharePalette.Primary,
                onPrimary = SharePalette.Background,
                secondary = SharePalette.Mint,
                background = SharePalette.Background,
                onBackground = SharePalette.Text,
                surface = SharePalette.Surface,
                onSurface = SharePalette.Text,
                surfaceVariant = SharePalette.SurfaceRaised,
                onSurfaceVariant = SharePalette.Muted
            )) {
                Surface(Modifier.fillMaxSize(), color = SharePalette.Background) {
                    if (showSettings) {
                        SettingsScreen(
                            language = language,
                            version = BuildConfig.VERSION_NAME,
                            updateStatus = updateStatus,
                            updateBusy = updateBusy,
                            retryAvailable = updateRetryAvailable,
                            updateProgress = updateProgress,
                            hasDownloadedUpdate = downloadedApk?.exists() == true,
                            onLanguageChange = { saveLanguage(it) },
                            onBack = { showSettings = false },
                            onCheckUpdates = { checkForUpdates(showFeedback = true) },
                            onInstallUpdate = { installDownloadedUpdate() }
                        )
                    } else {
                        MainScreen(
                            progress = progress,
                            sending = sendInProgress,
                            onCancelSend = { cancelSend() },
                            history = history,
                            browserShareUrl = browserShareUrl,
                            browserShareRunning = browserShareRunning,
                            browserShareStatus = browserShareStatus,
                            onStartBrowserShare = { startBrowserShare() },
                            onStopBrowserShare = { stopBrowserShare() },
                            onCopyBrowserShareUrl = { copyBrowserShareUrl() },
                            updateAvailable = availableUpdate != null,
                            onOpenUpdates = {
                                if (availableUpdate != null) showUpdateDialog = true
                                else checkForUpdates(showFeedback = true)
                            },
                            incomingDeviceName = incomingDeviceName,
                            wifiDevices = wifiPeers,
                            selectedWifiHost = selectedWifiHost,
                            wifiStatus = wifiStatus,
                            wifiReceiving = wifiReceiving,
                            wifiHotspotName = wifiHotspotName,
                            wifiHotspotPassword = wifiHotspotPassword,
                            wifiHotspotStatus = wifiHotspotStatus,
                            wifiLocationRequired = wifiLocationRequired,
                            onCopyHotspotPassword = { copyHotspotPassword() },
                            onRetryHotspot = { openHotspotLocationSettings() },
                            onManualHotspotSetup = { openManualHotspotSettings() },
                            onSend = { chooseWifiFile() },
                            onSelectWifi = { selectWifiPeer(it) },
                            onOpenSettings = { showSettings = true },
                            onCreateGroup = { createWifiGroup() },
                            onJoinGroup = { prepareToJoinGroup() },
                            groupInvitation = groupInvitation,
                            showGroupInvitationDialog = showGroupInvitationDialog,
                            onDismissGroupInvitation = { showGroupInvitationDialog = false },
                            onCopyGroupInvitation = { copyGroupInvitation() },
                            onAcceptIncoming = { answerIncoming(true) },
                            onRejectIncoming = { answerIncoming(false) },
                        )
                    }
                    if (showUpdateDialog && availableUpdate != null) {
                        UpdatePromptDialog(
                            info = availableUpdate!!,
                            currentVersion = BuildConfig.VERSION_NAME,
                            currentVersionCode = BuildConfig.VERSION_CODE.toLong(),
                            busy = updateBusy,
                            progress = updateProgress,
                            status = updateStatus,
                            onDownload = { downloadAndInstallUpdate() },
                            onDismiss = { if (!updateBusy) showUpdateDialog = false }
                        )
                    }
                    if (showQrScanner) {
                        WifiQrScannerDialog(
                            onQrDetected = { handleWifiQrInvitation(it) },
                            onDismiss = { showQrScanner = false }
                        )
                    }
                    updateFeedback?.let { message ->
                        AlertDialog(
                            onDismissRequest = { updateFeedback = null },
                            title = { Text("Swift Share") },
                            text = { Text(message) },
                            confirmButton = {
                                TextButton(onClick = { updateFeedback = null }) { Text("باشه") }
                            }
                        )
                    }
                    if (showPermissionsIntro) {
                        PermissionsIntroDialog(
                            dontShowAgain = dontShowPermissionsIntro,
                            onDontShowAgainChange = { dontShowPermissionsIntro = it },
                            onContinue = { requestInitialPermissions() },
                            onDismiss = { completePermissionsIntro() }
                        )
                    }
                }
            }
            }
        }
        if (!showPermissionsIntro) startAppServices()
        lifecycleScope.launch {
            while (isActive) {
                delay(20_000L)
                if (!sendInProgress && !showQrScanner) {
                    discoverWifiPeers(silent = true)
                }
            }
        }
        val lastCheck = appPreferences.getLong("last_update_check", 0L)
        val updateWasAvailable = appPreferences.getBoolean("update_available", false)
        if (updateWasAvailable || System.currentTimeMillis() - lastCheck >= UPDATE_CHECK_INTERVAL_MS) {
            checkForUpdates(showFeedback = false)
        }
        lifecycleScope.launch {
            while (isActive) {
                delay(60L * 60L * 1000L)
                val preferences = getSharedPreferences(UPDATE_PREFS, MODE_PRIVATE)
                val checkedAt = preferences.getLong("last_update_check", 0L)
                if (System.currentTimeMillis() - checkedAt >= UPDATE_CHECK_INTERVAL_MS) {
                    checkForUpdates(showFeedback = false)
                }
            }
        }
    }

    private fun requestInitialPermissions() {
        DiagnosticLogger.info("Permissions", "Requesting initial runtime permissions.")
        val requested = buildList {
            add(Manifest.permission.CAMERA)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                add(Manifest.permission.NEARBY_WIFI_DEVICES)
            } else {
                add(Manifest.permission.ACCESS_FINE_LOCATION)
            }
        }.distinct().filter {
            ContextCompat.checkSelfPermission(this, it) != PackageManager.PERMISSION_GRANTED
        }
        if (requested.isEmpty()) completePermissionsIntro()
        else initialPermissionsRequest.launch(requested.toTypedArray())
    }

    private fun completePermissionsIntro() {
        DiagnosticLogger.info("Permissions", "Initial permission flow completed.")
        getSharedPreferences("swift_share_settings", MODE_PRIVATE)
            .edit().putBoolean(PERMISSIONS_INTRO_SEEN, dontShowPermissionsIntro).apply()
        showPermissionsIntro = false
        startAppServices()
    }

    private fun startAppServices() {
        if (appServicesStarted) return
        appServicesStarted = true
        DiagnosticLogger.info("App", "Starting device services. Transport=Wi-Fi; API=${Build.VERSION.SDK_INT}")
        startWifiReceiving()
        // Do not request LocalOnlyHotspot at startup: it conflicts with an already-active
        // Android tethering hotspot and is unnecessary when this phone is joining a PC host.
        // Hosting starts only after the user explicitly chooses Create group.
        wifiHotspotStatus = "برای میزبانی گروه، گزینه «ایجاد گروه» را بزن."
        discoverWifiPeers()
    }



    private fun chooseWifiFile() {
        filePicker.launch(arrayOf("*/*"))
    }

    private fun createWifiGroup() {
        groupJoinRequested = false
        manualHotspotSetupPending = false
        groupManualFallbackActive = false
        groupManualFallbackAttempted = false
        groupCreationPending = true
        groupSetupJob?.cancel()
        showGroupInvitationDialog = true
        groupInvitation = ""
        groupInviteSecret = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }
        wifiStatus = "در حال آماده‌سازی گروه و ساخت کد اتصال امن…"
        DiagnosticLogger.info("Group", "Automatic group creation requested.")
        prepareWifiGroupNetwork()
    }

    private fun prepareWifiGroupNetwork() {
        if (!groupCreationPending || isFinishing || isDestroyed) return

        val permission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            Manifest.permission.NEARBY_WIFI_DEVICES
        } else {
            Manifest.permission.ACCESS_FINE_LOCATION
        }
        if (ContextCompat.checkSelfPermission(this, permission) != PackageManager.PERMISSION_GRANTED) {
            wifiHotspotStatus = "برای ساخت نقطه اتصال، مجوز Wi-Fi یا مکان‌یابی لازم است."
            wifiStatus = "در انتظار تأیید مجوز لازم برای ایجاد گروه…"
            hotspotPermissionRequest.launch(permission)
            return
        }

        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU && !isWifiLocationModeEnabled()) {
            wifiLocationRequired = true
            wifiHotspotStatus = "برای ساخت هات‌اسپات محلی، سرویس مکان‌یابی گوشی را روشن کن. برنامه مختصات GPS را نمی‌خواند."
            wifiStatus = "گروه آماده است؛ پس از روشن‌کردن مکان‌یابی، ساخت اتصال به‌صورت خودکار ادامه پیدا می‌کند."
            return
        }

        wifiLocationRequired = false
        startWifiReceiving()
        startWifiHotspot()

        groupSetupJob?.cancel()
        groupSetupJob = lifecycleScope.launch {
            repeat(60) {
                if (!groupCreationPending) return@launch
                val host = withContext(Dispatchers.IO) { findLocalWifiIpv4Address() }
                if (wifiHotspotReservation != null && wifiServerSocket != null && !host.isNullOrBlank()) {
                    completeWifiGroupSetup(host, manualHotspot = false)
                    return@launch
                }
                delay(500L)
            }

            if (!groupCreationPending) return@launch
            if (wifiHotspotReservation == null && !groupManualFallbackAttempted) {
                fallbackToManualHotspotSettings(
                    "هات‌اسپات خودکار توسط گوشی شروع نشد؛ تنظیمات نقطه اتصال باز می‌شود تا پس از روشن‌کردن آن، گروه آماده شود."
                )
            } else {
                wifiStatus = "هات‌اسپات شروع شده، اما نشانی شبکه یا سرویس دریافت هنوز آماده نیست. یک‌بار Wi-Fi را خاموش و روشن کن و دوباره تلاش کن."
            }
        }
    }

    private fun fallbackToManualHotspotSettings(message: String) {
        if (!groupCreationPending || groupManualFallbackAttempted) return
        groupManualFallbackAttempted = true
        groupSetupJob?.cancel()
        openManualHotspotSettings()
        wifiHotspotStatus = message
        DiagnosticLogger.warning("Group", "Falling back to Android hotspot settings.")
    }

    private fun completeWifiGroupSetup(host: String, manualHotspot: Boolean) {
        if (!groupCreationPending || host.isBlank()) return
        val secret = groupInviteSecret ?: return
        val deviceName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
        groupInvitation = WifiTransport.createConnectionInvitation(
            deviceName,
            WifiPairingStore.localDeviceId(this),
            host,
            secret
        )
        groupCreationPending = false
        groupManualFallbackActive = false
        manualHotspotSetupPending = false
        groupSetupJob?.cancel()
        wifiHotspotStatus = if (manualHotspot) {
            "هات‌اسپات گوشی شناسایی شد و گروه آماده است."
        } else {
            "هات‌اسپات خودکار گوشی آماده است."
        }
        wifiStatus = "گروه آماده است؛ رایانه را به هات‌اسپات گوشی وصل کنید و در Swift Share گزینه «پیوستن به گروه» را بزنید."
        DiagnosticLogger.info(
            "Group",
            "Group invitation created. ManualHotspot=$manualHotspot; Host=$host."
        )
    }

    private fun findLocalWifiIpv4Address(targetHost: String? = null): String? {
        return try {
            val target = targetHost?.let {
                java.net.InetAddress.getByName(it) as? java.net.Inet4Address
            }
            val interfaces = java.net.NetworkInterface.getNetworkInterfaces() ?: return null
            val addresses = mutableListOf<Triple<Int, String, Boolean>>()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual) continue
                val preferredInterface = network.name.contains("wlan", ignoreCase = true) ||
                    network.name.contains("ap", ignoreCase = true) ||
                    network.name.contains("softap", ignoreCase = true) ||
                    network.name.contains("tether", ignoreCase = true)
                for (interfaceAddress in network.interfaceAddresses) {
                    val address = interfaceAddress.address as? java.net.Inet4Address ?: continue
                    if (address.isLoopbackAddress || address.isLinkLocalAddress ||
                        address.isMulticastAddress) continue
                    val host = address.hostAddress ?: continue
                    val prefix = interfaceAddress.networkPrefixLength.toInt()
                    val matchesTargetSubnet = target != null &&
                        isSameIpv4Subnet(address.address, target.address, prefix)
                    val score = when {
                        matchesTargetSubnet -> 200
                        host == "192.168.49.1" -> 100
                        host.startsWith("192.168.") && preferredInterface -> 90
                        host.startsWith("192.168.") -> 80
                        preferredInterface -> 50
                        else -> 10
                    }
                    addresses += Triple(score, host, matchesTargetSubnet)
                }
            }
            // When joining a QR invitation, never bind to an unrelated interface
            // (for example cellular or a second Wi-Fi network). Let Android choose
            // the route if no local interface shares the target's subnet.
            if (target != null) {
                addresses.filter { it.third }.maxByOrNull { it.first }?.second
            } else {
                addresses.maxByOrNull { it.first }?.second
            }
        } catch (_: Exception) {
            null
        }
    }

    private fun isSameIpv4Subnet(local: ByteArray, remote: ByteArray, prefixLength: Int): Boolean {
        if (local.size != 4 || remote.size != 4 || prefixLength !in 1..32) return false
        var remaining = prefixLength
        for (index in 0 until 4) {
            val bits = remaining.coerceIn(0, 8)
            val mask = if (bits == 0) 0 else (0xff shl (8 - bits)) and 0xff
            if ((local[index].toInt() and 0xff and mask) !=
                (remote[index].toInt() and 0xff and mask)
            ) return false
            remaining -= 8
        }
        return true
    }

    private fun copyGroupInvitation() {
        if (groupInvitation.isBlank()) return
        val clipboard = getSystemService(CLIPBOARD_SERVICE) as ClipboardManager
        clipboard.setPrimaryClip(ClipData.newPlainText("Swift Share group invitation", groupInvitation))
        wifiStatus = "کد دعوت گروه کپی شد؛ آن را در ویندوز در بخش «پیوستن به گروه» وارد کنید."
    }

    private fun prepareToJoinGroup() {
        groupJoinRequested = true
        groupCreationPending = false
        groupSetupJob?.cancel()

        // In the phone-hosts-hotspot workflow, the phone is already the access
        // point and Windows is its client. Do not open Wi-Fi settings or release
        // a LocalOnlyHotspot reservation: doing either can shut down the network
        // that carries the Windows QR connection.
        wifiStatus = "هات‌اسپات گوشی را روشن نگه دار؛ نیازی به روشن‌کردن Wi-Fi نیست. QR ویندوز را اسکن کن."
        wifiHotspotStatus = "نقطه اتصال فعلی حفظ می‌شود."
        DiagnosticLogger.info(
            "Group",
            "QR join requested. Preserving the current hotspot; opening the scanner without launching Wi-Fi settings."
        )
        requestWifiQrScan()
    }

    private fun requestWifiQrScan() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) {
            showQrScanner = true
        } else {
            qrPermissionRequest.launch(Manifest.permission.CAMERA)
        }
    }

    private fun handleWifiQrInvitation(payload: String) {
        val peer = WifiTransport.parseConnectionInvitation(payload)
        groupJoinRequested = true
        if (peer == null || peer.pairingSecret == null) {
            wifiStatus = "کد QR جفت‌سازی معتبر نیست؛ کد تازه برنامه ویندوز را اسکن کنید."
            showQrScanner = false
            return
        }
        showQrScanner = false
        wifiStatus = "در حال جفت‌سازی امن با \"${peer.name}\"…"
        lifecycleScope.launch {
            try {
                // Scanning a fresh QR is an explicit re-pair action. Use its invitation
                // secret instead of a possibly stale saved key and mark the request as pairing.
                val pairingKey = peer.pairingSecret
                    ?: throw SecurityException("کلید دعوت جفت‌سازی موجود نیست.")
                val pairedPeer = peer.copy(pairingSecret = pairingKey)
                val localId = WifiPairingStore.localDeviceId(this@MainActivity)
                val localName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                withContext(Dispatchers.IO) {
                    val localWifiAddress = findLocalWifiIpv4Address(peer.host)
                    DiagnosticLogger.info(
                        "Group",
                        "QR invitation received. Target=${peer.host}:${peer.port}; LocalWiFiAddress=${localWifiAddress ?: "unavailable"}; HotspotReservationActive=${wifiHotspotReservation != null}."
                    )
                    Socket().use { socket ->
                        if (!localWifiAddress.isNullOrBlank()) {
                            try {
                                socket.bind(
                                    InetSocketAddress(java.net.InetAddress.getByName(localWifiAddress), 0)
                                )
                                DiagnosticLogger.info(
                                    "Group",
                                    "Bound QR pairing socket to the phone's local hotspot/Wi-Fi address $localWifiAddress."
                                )
                            } catch (bindError: Exception) {
                                DiagnosticLogger.warning(
                                    "Group",
                                    "Could not bind QR pairing socket to $localWifiAddress; continuing with the system route. ${bindError.message}"
                                )
                            }
                        }
                        socket.connect(InetSocketAddress(peer.host, peer.port), 12_000)
                        socket.soTimeout = 20_000
                        WifiTransport.writePeerIdentity(
                            socket.getOutputStream(), localId, localName, pairingRequest = true
                        )
                        WifiSecureSession.establish(
                            socket, initiator = true, pairingSecret = pairingKey
                        ).use { session ->
                            session.output.write(WifiTransport.COMMAND_PAIR)
                            session.output.flush()
                            check(session.input.read() == WifiTransport.COMMAND_PAIR_ACCEPTED) {
                                "رایانه جفت‌سازی را تأیید نکرد."
                            }
                        }
                    }
                }
                WifiPairingStore.save(this@MainActivity, pairedPeer)
                wifiPeers.removeAll { it.deviceId == pairedPeer.deviceId }
                wifiPeers.add(0, pairedPeer)
                selectedWifiHost = pairedPeer.host
                wifiStatus = "اتصال با \"${pairedPeer.name}\" جفت شد؛ از این به بعد هر دو دستگاه می‌توانند فایل بفرستند."
                if (pendingWifiUris.isNotEmpty() && !sendInProgress) {
                    val queued = pendingWifiUris
                    sendWifiFiles(queued)
                }
            } catch (error: Exception) {
                DiagnosticLogger.error(
                    "Group",
                    "QR pairing failed while preserving the current hotspot.",
                    error
                )
                wifiStatus = "جفت‌سازی با رایانه ناموفق بود: ${error.message ?: "خطای اتصال"}"
            }
        }
    }

    private fun selectWifiPeer(host: String) {
        selectedWifiHost = host
        if (pendingWifiUris.isNotEmpty() && !sendInProgress) {
            val queued = pendingWifiUris
            sendWifiFiles(queued)
        }
    }


    private fun isWifiLocationModeEnabled(): Boolean {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) return true
        return try {
            getSystemService(LocationManager::class.java)?.isLocationEnabled == true
        } catch (_: Exception) {
            false
        }
    }

    private fun openManualHotspotSettings() {
        if (groupInviteSecret == null || !showGroupInvitationDialog) {
            createWifiGroup()
            return
        }
        manualHotspotSetupPending = true
        groupManualFallbackActive = true
        wifiHotspotStatus = "هات‌اسپات خودکار در دسترس نیست؛ در تنظیمات گوشی نقطه اتصال همراه را روشن کنید و سپس به Swift Share برگردید."
        wifiStatus = "پس از روشن‌کردن هات‌اسپات دستی، به این برنامه برگردید تا کد دعوت گروه ساخته شود."
        try {
            startActivity(Intent("android.settings.TETHER_SETTINGS"))
        } catch (_: Exception) {
            try {
                startActivity(Intent(Settings.ACTION_WIRELESS_SETTINGS))
            } catch (error: Exception) {
                manualHotspotSetupPending = false
                groupManualFallbackActive = false
                wifiStatus = "بازکردن تنظیمات هات‌اسپات ناموفق بود: ${error.message ?: "خطا"}"
            }
        }
    }

    private fun resumeManualHotspotGroupSetup() {
        if (!groupCreationPending || !showGroupInvitationDialog || groupInviteSecret == null) return
        startWifiReceiving()
        wifiHotspotStatus = "در حال شناسایی شبکهٔ هات‌اسپات دستی…"
        groupSetupJob?.cancel()
        groupSetupJob = lifecycleScope.launch {
            repeat(60) {
                val host = withContext(Dispatchers.IO) { findLocalWifiIpv4Address() }
                if (wifiServerSocket != null && !host.isNullOrBlank()) {
                    completeWifiGroupSetup(host, manualHotspot = true)
                    return@launch
                }
                delay(500L)
            }
            wifiHotspotStatus = "شبکهٔ هات‌اسپات پیدا نشد. نقطه اتصال را روشن کن و دوباره به Swift Share برگرد."
            wifiStatus = wifiHotspotStatus
        }
    }

    private fun openHotspotLocationSettings() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU && !isWifiLocationModeEnabled()) {
            wifiLocationRequired = true
            wifiHotspotStatus = "برای ساخت هات‌اسپات محلی، سرویس مکان‌یابی گوشی را روشن کن. برنامه مختصات GPS را نمی‌خواند."
            try {
                startActivity(Intent(Settings.ACTION_LOCATION_SOURCE_SETTINGS))
            } catch (_: Exception) {
                startActivity(Intent(Settings.ACTION_SETTINGS))
            }
        } else if (groupCreationPending && groupManualFallbackActive) {
            openManualHotspotSettings()
        } else if (groupCreationPending) {
            prepareWifiGroupNetwork()
        } else {
            startWifiHotspot()
        }
    }

    @SuppressLint("MissingPermission")
    private fun startWifiHotspot() {
        DiagnosticLogger.info("Wi-Fi", "Requesting local-only hotspot.")
        if (wifiHotspotReservation != null || wifiHotspotStartRequested) return

        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU && !isWifiLocationModeEnabled()) {
            wifiLocationRequired = true
            wifiHotspotStatus = "برای ساخت نقطه اتصال محلی، مکان‌یابی گوشی را روشن کن. برنامه از موقعیت مکانی تو استفاده نمی‌کند؛ این شرط را خود اندروید برای راه‌اندازی Wi-Fi لازم می‌داند."
            return
        }
        wifiLocationRequired = false

        val permission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            Manifest.permission.NEARBY_WIFI_DEVICES
        } else {
            Manifest.permission.ACCESS_FINE_LOCATION
        }
        if (ContextCompat.checkSelfPermission(this, permission) != PackageManager.PERMISSION_GRANTED) {
            wifiHotspotStatus = "برای ایجاد نقطه اتصال مستقیم، مجوز لازم را تأیید کن."
            hotspotPermissionRequest.launch(permission)
            return
        }

        val manager = applicationContext.getSystemService(WIFI_SERVICE) as? WifiManager
        if (manager == null) {
            wifiHotspotStatus = "مدیریت Wi-Fi در این گوشی در دسترس نیست."
            return
        }

        wifiHotspotStartRequested = true
        wifiHotspotStatus = "در حال روشن کردن نقطه اتصال مستقیم…"
        try {
            val callback = object : WifiManager.LocalOnlyHotspotCallback() {
                override fun onStarted(reservation: WifiManager.LocalOnlyHotspotReservation) {
                DiagnosticLogger.info("Wi-Fi", "Local-only hotspot started successfully.")
                    if (isFinishing || isDestroyed) {
                        wifiHotspotStartRequested = false
                        try { reservation.close() } catch (_: Exception) { }
                        return
                    }
                    wifiHotspotReservation = reservation
                    wifiHotspotStartRequested = false
                    try {
                        val rawSsid: String?
                        val rawPassword: String?
                        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                            val configuration = reservation.softApConfiguration
                            rawSsid = configuration.ssid
                            rawPassword = configuration.passphrase
                        } else {
                            @Suppress("DEPRECATION")
                            val configuration = reservation.wifiConfiguration
                            rawSsid = configuration?.SSID
                            rawPassword = configuration?.preSharedKey
                        }
                        wifiHotspotName = rawSsid?.removeSurrounding("\"")?.trim().orEmpty()
                        wifiHotspotPassword = rawPassword?.removeSurrounding("\"")?.trim().orEmpty()
                        if (wifiHotspotName.isBlank() || wifiHotspotPassword.isBlank()) {
                            wifiHotspotStatus = "نقطه اتصال روشن شد، اما خواندن مشخصات آن ممکن نشد. یک‌بار دوباره تلاش کن."
                            wifiHotspotReservation?.close()
                            wifiHotspotReservation = null
                        } else {
                            wifiHotspotStatus = "نقطه اتصال گوشی آماده است؛ لپ‌تاپ را به این شبکه وصل کن. اینترنت لازم نیست."
                        }
                    } catch (error: Exception) {
                        wifiHotspotStatus = "خواندن مشخصات نقطه اتصال ناموفق بود: ${error.message ?: "خطای Wi-Fi"}"
                        try { reservation.close() } catch (_: Exception) { }
                        wifiHotspotReservation = null
                    }
                }

                override fun onStopped() {
                    wifiHotspotReservation = null
                    wifiHotspotName = ""
                    wifiHotspotPassword = ""
                    wifiHotspotStartRequested = false
                    wifiHotspotStatus = "نقطه اتصال متوقف شد؛ برای ادامه دوباره تلاش کن."
                }

                override fun onFailed(reason: Int) {
                DiagnosticLogger.warning("Wi-Fi", "Local-only hotspot failed. Reason=$reason")
                    wifiHotspotReservation = null
                    wifiHotspotName = ""
                    wifiHotspotPassword = ""
                    wifiHotspotStartRequested = false
                    wifiHotspotStatus = when (reason) {
                        WifiManager.LocalOnlyHotspotCallback.ERROR_INCOMPATIBLE_MODE ->
                            "حالت فعلی Wi-Fi اجازه ایجاد نقطه اتصال نمی‌دهد؛ هات‌اسپات عادی گوشی را خاموش کن و دوباره تلاش کن."
                        WifiManager.LocalOnlyHotspotCallback.ERROR_TETHERING_DISALLOWED ->
                            "ایجاد نقطه اتصال توسط تنظیمات یا محدودیت سیستم مسدود شده است."
                        WifiManager.LocalOnlyHotspotCallback.ERROR_NO_CHANNEL ->
                            "کانال مناسب Wi-Fi پیدا نشد؛ Wi-Fi گوشی را خاموش و روشن کن."
                        else -> "ساخت نقطه اتصال ناموفق بود (کد خطا: $reason)."
                    }
                    if (groupCreationPending) {
                        fallbackToManualHotspotSettings(
                            "گوشی هات‌اسپات محلی خودکار را نپذیرفت؛ تنظیمات هات‌اسپات باز می‌شود تا گروه پس از روشن‌کردن آن آماده شود."
                        )
                    }
                }
            }
            manager.startLocalOnlyHotspot(callback, Handler(Looper.getMainLooper()))
        } catch (error: Exception) {
            wifiHotspotStartRequested = false
            val errorMessage = error.message.orEmpty()
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU &&
                errorMessage.contains("Location mode is not enabled", ignoreCase = true)
            ) {
                wifiLocationRequired = true
                wifiHotspotStatus = "برای ساخت نقطه اتصال محلی، مکان‌یابی گوشی را روشن کن. برنامه از موقعیت مکانی تو استفاده نمی‌کند؛ این شرط را خود اندروید برای راه‌اندازی Wi-Fi لازم می‌داند."
            } else {
                wifiHotspotStatus = "ساخت نقطه اتصال ناموفق بود: ${errorMessage.ifBlank { "خطای Wi-Fi" }}"
                if (groupCreationPending) {
                    fallbackToManualHotspotSettings(
                        "هات‌اسپات خودکار اجرا نشد؛ تنظیمات نقطه اتصال باز می‌شود تا پس از روشن‌کردن آن، گروه آماده شود."
                    )
                }
            }
        }
    }

    private fun copyHotspotPassword() {
        if (wifiHotspotPassword.isBlank()) return
        val clipboard = getSystemService(CLIPBOARD_SERVICE) as ClipboardManager
        clipboard.setPrimaryClip(ClipData.newPlainText("Swift Share Wi-Fi", wifiHotspotPassword))
        wifiHotspotStatus = "رمز نقطه اتصال کپی شد؛ لپ‌تاپ را به شبکه گوشی وصل کن."
    }

    private fun saveLanguage(value: String) {
        language = if (value == "en") "en" else "fa"
        AppLanguage.currentLanguage = language
        getSharedPreferences("swift_share_settings", MODE_PRIVATE)
            .edit().putString("language", language).apply()
    }

    private fun discoverWifiPeers(silent: Boolean = false) {
        if (!silent) DiagnosticLogger.info("Wi-Fi", "Manual device discovery started.")
        lifecycleScope.launch {
            if (!silent) wifiStatus = "در حال پیدا کردن دستگاه جفت‌شده در شبکه…"
            try {
                val discovered = WifiTransport.discover()
                val paired = withContext(Dispatchers.IO) {
                    discovered.mapNotNull { candidate ->
                        val trusted = WifiPairingStore.find(this@MainActivity, candidate.deviceId)
                            ?: return@mapNotNull null
                        candidate.copy(pairingSecret = trusted.pairingSecret)
                    }
                }
                wifiPeers.clear()
                wifiPeers.addAll(paired)
                if (!silent) DiagnosticLogger.info(
                    "Wi-Fi",
                    "Discovery completed. VisibleCount=${discovered.size}; PairedCount=${paired.size}."
                )
                if (paired.none { it.host == selectedWifiHost }) {
                    selectedWifiHost = paired.firstOrNull()?.host.orEmpty()
                }
                if (!silent) {
                    wifiStatus = if (paired.isEmpty())
                        "هنوز دستگاه جفت‌شده‌ای پیدا نشد؛ ابتدا لپ‌تاپ را به هات‌اسپات همین گوشی وصل کن و QR ویندوز را یک‌بار اسکن کن."
                    else "${paired.size} دستگاه جفت‌شده در هات‌اسپات گوشی آماده ارسال است."
                }
            } catch (error: Exception) {
                if (!silent) DiagnosticLogger.error("Wi-Fi", "Device discovery failed.", error)
                if (!silent) wifiStatus = "پیدا کردن دستگاه جفت‌شده در هات‌اسپات ناموفق بود: ${error.message ?: "خطای اتصال"}"
            }
        }
    }

    private fun sendWifiFiles(uris: List<Uri>) {
        if (sendInProgress || uris.isEmpty()) return
        DiagnosticLogger.info("Wi-Fi", "Outgoing transfer queue started. FileCount=${uris.size}")
        val target = wifiPeers.firstOrNull { it.host == selectedWifiHost } ?: run {
            pendingWifiUris = uris
            wifiStatus = "فایل‌ها انتخاب شدند؛ لپ‌تاپ را به هات‌اسپات همین گوشی وصل کن و QR ویندوز را اسکن کن."
            return
        }
        pendingWifiUris = uris
        sendJob = lifecycleScope.launch {
            sendInProgress = true
            var completed = 0
            var allSucceeded = true
            try {
                for ((index, uri) in uris.withIndex()) {
                    currentCoroutineContext().ensureActive()
                    wifiStatus = "در حال ارسال فایل ${index + 1} از ${uris.size} به ${target.name}…"
                    if (!sendWifiFileOnce(uri, target, index + 1, uris.size)) {
                        allSucceeded = false
                        break
                    }
                    completed++
                }
                if (completed > 1) {
                    wifiStatus = "${completed} فایل از طریق Wi-Fi ارسال و در مقصد تأیید شد."
                    history = "ارسال Wi-Fi به ${target.name}: ${completed} فایل"
                }
                if (allSucceeded && completed == uris.size) pendingWifiUris = emptyList()
            } catch (cancelled: CancellationException) {
                wifiStatus = "ارسال لغو شد؛ ممکن است فایل جاری درست پیش از لغو در مقصد کامل شده باشد."
                throw cancelled
            } finally {
                activePreparedSendFile?.delete()
                activePreparedSendFile = null
                sendInProgress = false
                sendJob = null
            }
        }
    }

    private suspend fun sendWifiFileOnce(
        uri: Uri,
        target: WifiPeer,
        queueIndex: Int,
        queueSize: Int
    ): Boolean {
        progress = 0f
        wifiStatus = "در حال آماده‌سازی فایل ${queueIndex} از ${queueSize}…"
        var prepared: PreparedTransferFile? = null
        var socket: Socket? = null
        var secureSession: WifiSecureSession? = null
        try {
            val preparedFile = withContext(Dispatchers.IO) { prepareTransferFile(uri) }
            prepared = preparedFile
            wifiStatus = "در حال اتصال به ${target.host} برای فایل ${queueIndex} از ${queueSize}…"
            val connected = Socket()
            socket = connected
            activeWifiSendSocket = connected
            withContext(Dispatchers.IO) {
                val pairingSecret = target.pairingSecret
                    ?: throw SecurityException("این رایانه هنوز جفت نشده است؛ کد QR را اسکن کنید.")
                connected.connect(InetSocketAddress(target.host, target.port), 12_000)
                connected.soTimeout = TRANSFER_IDLE_TIMEOUT_MS.toInt()
                WifiTransport.writePeerIdentity(
                    connected.getOutputStream(),
                    WifiPairingStore.localDeviceId(this@MainActivity),
                    Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                )
                val session = WifiSecureSession.establish(
                    connected, initiator = true, pairingSecret = pairingSecret
                )
                secureSession = session
                session.output.write(WifiTransport.COMMAND_TRANSFER)
                session.output.flush()
                val output = DataOutputStream(BufferedOutputStream(session.output))
                TransferProtocol.writeHeader(output, preparedFile.name, preparedFile.size, preparedFile.sha256)
                val digest = MessageDigest.getInstance("SHA-256")
                FileInputStream(preparedFile.file).use { input ->
                    val buffer = ByteArray(64 * 1024)
                    var sent = 0L
                    val limiter = ProgressUpdateLimiter()
                    while (true) {
                        currentCoroutineContext().ensureActive()
                        val count = input.read(buffer)
                        if (count < 0) break
                        output.write(buffer, 0, count)
                        digest.update(buffer, 0, count)
                        sent += count
                        val value = if (preparedFile.size == 0L) 1f
                            else (sent.toDouble() / preparedFile.size).toFloat().coerceIn(0f, 1f)
                        if (limiter.shouldUpdate(SystemClock.elapsedRealtime(), force = sent == preparedFile.size)) {
                            withContext(Dispatchers.Main) { progress = value }
                        }
                    }
                    check(sent == preparedFile.size) { "اندازه فایل در زمان ارسال تغییر کرد." }
                }
                check(MessageDigest.isEqual(preparedFile.sha256, digest.digest())) {
                    "فایل موقت هنگام ارسال تغییر کرده است."
                }
                output.flush()
                val acknowledgement = DataInputStream(BufferedInputStream(session.input)).readUnsignedByte()
                check(acknowledgement == TransferProtocol.ACK_OK) {
                    "دستگاه مقصد صحت فایل را تأیید نکرد."
                }
            }
            progress = 1f
            DiagnosticLogger.info("Wi-Fi", "Outgoing encrypted file transfer completed. QueueItem=$queueIndex/$queueSize; Bytes=${preparedFile.size}")
            wifiStatus = "فایل ${queueIndex} از ${queueSize} با Wi-Fi ارسال و در مقصد تأیید شد."
            history = "ارسال Wi-Fi به ${target.name}: ${preparedFile.name}"
            return true
        } catch (error: CancellationException) {
            throw error
        } catch (error: Exception) {
            DiagnosticLogger.error("Wi-Fi", "Outgoing file transfer failed. QueueItem=$queueIndex/$queueSize", error)
            currentCoroutineContext().ensureActive()
            wifiStatus = "ارسال فایل ${queueIndex} ناموفق بود: ${error.message ?: "خطای شبکه"}"
            return false
        } finally {
            try { secureSession?.close() } catch (_: Exception) { }
            try { socket?.close() } catch (_: Exception) { }
            if (activeWifiSendSocket === socket) activeWifiSendSocket = null
            prepared?.file?.delete()
            if (activePreparedSendFile === prepared?.file) activePreparedSendFile = null
        }
    }


    private fun cancelSend() {
        val job = sendJob ?: return
        if (!sendInProgress || !job.isActive) return
        job.cancel()
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }

        progress = 0f
        activePreparedSendFile?.delete()
        val message = "درخواست لغو ارسال انجام شد…"
        wifiStatus = message
        status = message
    }

    private fun startWifiReceiving() {
        if (wifiReceiveJob?.isActive == true) return
        DiagnosticLogger.info("Wi-Fi", "Starting Wi-Fi receive and discovery services.")
        try {
            val manager = applicationContext.getSystemService(WIFI_SERVICE) as? WifiManager
            if (manager != null && wifiMulticastLock?.isHeld != true) {
                wifiMulticastLock = manager.createMulticastLock("SwiftShare-WiFi-Discovery").apply {
                    setReferenceCounted(false)
                    acquire()
                }
            }
        } catch (_: Exception) {
            // Wi-Fi transport continues; some vendors do not expose multicast lock support.
        }
        wifiReceiving = true
        wifiStatus = "Wi-Fi آماده است؛ دریافت خودکار فعال است و پس از جفت‌سازی هر دو طرف می‌توانند ارسال کنند."
        wifiReceiveJob = lifecycleScope.launch {
            var tcp: ServerSocket? = null
            var udp: DatagramSocket? = null
            var discoveryJob: Job? = null
            try {
                tcp = withContext(Dispatchers.IO) {
                    ServerSocket().apply {
                        reuseAddress = true
                        bind(InetSocketAddress(WifiTransport.TCP_PORT))
                    }
                }
                udp = withContext(Dispatchers.IO) {
                    DatagramSocket(null).apply {
                        reuseAddress = true
                        bind(InetSocketAddress(WifiTransport.DISCOVERY_PORT))
                    }
                }
                wifiServerSocket = tcp
                wifiDiscoverySocket = udp
                wifiStatus = "Wi-Fi آماده است؛ دریافت خودکار فعال است."
                val discoverySocket = requireNotNull(udp)
                discoveryJob = launch(Dispatchers.IO) {
                    val buffer = ByteArray(1500)
                    while (isActive) {
                        try {
                            val request = DatagramPacket(buffer, buffer.size)
                            discoverySocket.receive(request)
                            if (WifiTransport.isDiscoveryRequest(request.data, request.length)) {
                                val name = android.os.Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                                val response = WifiTransport.createDiscoveryResponse(
                                    name, WifiPairingStore.localDeviceId(this@MainActivity)
                                )
                                discoverySocket.send(DatagramPacket(
                                    response, response.size, request.address, request.port
                                ))
                            }
                        } catch (error: SocketException) {
                            if (isActive) wifiStatus = "جست‌وجوی شبکه متوقف شد: ${error.message}"
                            break
                        }
                    }
                }

                val server = requireNotNull(tcp)
                while (isActive) {
                    val client = withContext(Dispatchers.IO) { server.accept() }
                    client.soTimeout = TRANSFER_IDLE_TIMEOUT_MS.toInt()
                    activeWifiSocket = client
                    var secureSession: WifiSecureSession? = null
                    try {
                        if (incomingApproval != null) {
                            wifiStatus = "یک درخواست دیگر در حال بررسی است؛ اتصال جدید رد شد."
                            continue
                        }
                        val identity = withContext(Dispatchers.IO) {
                            WifiTransport.readPeerIdentity(client.getInputStream())
                        }
                        val trustedPeer = withContext(Dispatchers.IO) {
                            WifiPairingStore.find(this@MainActivity, identity.deviceId)
                        }
                        val inviteSecret = groupInviteSecret?.copyOf()
                        DiagnosticLogger.info(
                            "Wi-Fi",
                            "Incoming identity received. PairingRequest=${identity.pairingRequest}; PreviouslyPaired=${trustedPeer != null}."
                        )
                        val pairingSecret = when {
                            identity.pairingRequest -> inviteSecret
                                ?: throw SecurityException("برای جفت‌سازی مجدد، ابتدا یک کد دعوت تازه از این دستگاه بسازید.")
                            trustedPeer != null -> trustedPeer.pairingSecret
                            else -> inviteSecret
                                ?: throw SecurityException("این دستگاه هنوز عضو گروه نیست؛ ابتدا کد دعوت فعال را وارد کنید.")
                        }
                        val session = withContext(Dispatchers.IO) {
                            WifiSecureSession.establish(
                                client, initiator = false, pairingSecret = pairingSecret
                            )
                        }
                        secureSession = session
                        val command = session.input.read()
                        if (command == WifiTransport.COMMAND_PAIR) {
                            if (trustedPeer == null && groupInviteSecret == null) {
                                throw SecurityException("کد دعوت گروه منقضی شده است.")
                            }
                            val host = client.inetAddress?.hostAddress.orEmpty()
                            val pairedPeer = WifiPeer(
                                identity.name, host, WifiTransport.TCP_PORT, identity.deviceId, pairingSecret
                            )
                            withContext(Dispatchers.IO) {
                                WifiPairingStore.save(this@MainActivity, pairedPeer)
                            }
                            session.output.write(WifiTransport.COMMAND_PAIR_ACCEPTED)
                            session.output.flush()
                            if (inviteSecret != null) {
                                val nextSecret = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }
                                groupInviteSecret = nextSecret
                                val localHost = withContext(Dispatchers.IO) { findLocalWifiIpv4Address() }
                                if (!localHost.isNullOrBlank()) {
                                    val localName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                                    groupInvitation = WifiTransport.createConnectionInvitation(
                                        localName,
                                        WifiPairingStore.localDeviceId(this@MainActivity),
                                        localHost,
                                        nextSecret
                                    )
                                }
                            }
                            wifiPeers.removeAll { it.deviceId == identity.deviceId }
                            wifiPeers.add(0, pairedPeer)
                            selectedWifiHost = pairedPeer.host
                            wifiStatus = "گروه با «${identity.name}» متصل شد؛ هر دو دستگاه می‌توانند فایل بفرستند و دریافت کنند."
                            continue
                        }
                        if (trustedPeer == null || command != WifiTransport.COMMAND_TRANSFER) {
                            throw SecurityException("درخواست انتقال از دستگاه عضو گروه معتبر نیست.")
                        }
                        incomingDeviceName = identity.name
                                    val approval = CompletableDeferred<Boolean>()
                        incomingApproval = approval
                        val approved = try {
                            withTimeoutOrNull(60_000L) { approval.await() } ?: false
                        } finally {
                            incomingApproval = null
                            incomingDeviceName = null
                        }
                        if (!approved) {
                            wifiStatus = "درخواست دریافت Wi-Fi رد شد یا منقضی شد."
                            continue
                        }
                        wifiStatus = "در حال دریافت و بررسی فایل از طریق Wi-Fi…"
                        withContext(Dispatchers.IO) {
                            receiveOneFile(session.input, session.output)
                        }
                        DiagnosticLogger.info("Wi-Fi", "Incoming encrypted file received and verified.")
                        wifiStatus = "فایل از طریق Wi-Fi دریافت و صحت آن تأیید شد."
                    } catch (cancelled: CancellationException) {
                        throw cancelled
                    } catch (error: Exception) {
                        if (wifiReceiving) {
                            DiagnosticLogger.error("Wi-Fi", "Incoming Wi-Fi session or file transfer failed.", error)
                            wifiStatus = "درخواست Wi-Fi ناامن یا نامعتبر رد شد: ${error.message ?: "خطای امنیتی"}"
                        }
                    } finally {
                        try { secureSession?.close() } catch (_: Exception) { }
                        activeWifiSocket = null
                        try { client.close() } catch (_: Exception) { }
                    }
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                if (wifiReceiving) {
                    DiagnosticLogger.error("Wi-Fi", "Wi-Fi receiver loop failed.", error)
                    wifiStatus = "شروع یا ادامه دریافت Wi-Fi ناموفق بود: ${error.message ?: "خطای شبکه"}"
                }
            } finally {
                discoveryJob?.cancel()
                try { udp?.close() } catch (_: Exception) { }
                try { tcp?.close() } catch (_: Exception) { }
                wifiDiscoverySocket = null
                wifiServerSocket = null
                activeWifiSocket = null
                try {
                    wifiMulticastLock?.let { if (it.isHeld) it.release() }
                } catch (_: Exception) { }
                wifiMulticastLock = null
                wifiReceiving = false
            }
        }
    }

    private fun stopWifiReceiving() {
        wifiReceiving = false
        try { activeWifiSocket?.close() } catch (_: Exception) { }
        try { wifiDiscoverySocket?.close() } catch (_: Exception) { }
        try { wifiServerSocket?.close() } catch (_: Exception) { }
        wifiReceiveJob?.cancel()
        wifiReceiveJob = null
        try {
            wifiMulticastLock?.let { if (it.isHeld) it.release() }
        } catch (_: Exception) { }
        wifiMulticastLock = null
        try { wifiHotspotReservation?.close() } catch (_: Exception) { }
        wifiHotspotReservation = null
        wifiHotspotStartRequested = false
        wifiHotspotName = ""
        wifiHotspotPassword = ""
        wifiHotspotStatus = "نقطه اتصال گوشی متوقف شد."
        wifiStatus = "دریافت Wi-Fi متوقف شد."
    }

    @SuppressLint("MissingPermission")

    private suspend fun prepareTransferFile(uri: Uri): PreparedTransferFile {
        val coroutineContext = currentCoroutineContext()
        var name = "shared-file"
        contentResolver.query(
            uri,
            arrayOf(OpenableColumns.DISPLAY_NAME),
            null, null, null
        )?.use { cursor ->
            if (cursor.moveToFirst()) {
                val nameIndex = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (nameIndex >= 0) name = cursor.getString(nameIndex) ?: name
            }
        }

        coroutineContext.ensureActive()
        val temp = File.createTempFile("swift-share-send-", ".tmp", cacheDir)
        activePreparedSendFile = temp
        try {
            val digest = MessageDigest.getInstance("SHA-256")
            var total = 0L
            contentResolver.openInputStream(uri).use { input ->
                requireNotNull(input) { "فایل قابل خواندن نیست." }
                FileOutputStream(temp).use { output ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
                        coroutineContext.ensureActive()
                        val count = input.read(buffer)
                        if (count < 0) break
                        total += count
                        require(total <= TransferProtocol.MAX_FILE_SIZE) { "اندازه فایل پشتیبانی نمی‌شود." }
                        digest.update(buffer, 0, count)
                        output.write(buffer, 0, count)
                    }
                    output.fd.sync()
                }
            }
            coroutineContext.ensureActive()
            return PreparedTransferFile(
                temp,
                TransferProtocol.sanitizeFileName(name),
                total,
                digest.digest()
            )
        } catch (error: Exception) {
            temp.delete()
            if (activePreparedSendFile === temp) activePreparedSendFile = null
            throw error
        }
    }

    @SuppressLint("MissingPermission")

    private suspend fun receiveOneFile(inputStream: InputStream, outputStream: OutputStream) {
        val input = DataInputStream(BufferedInputStream(inputStream))
        val header = TransferProtocol.readHeader(input)
        val availableBytes = StatFs(Environment.getExternalStorageDirectory().absolutePath).availableBytes
        require(availableBytes >= header.fileSize + MINIMUM_FREE_SPACE) {
            "فضای خالی کافی برای دریافت فایل وجود ندارد."
        }

        val values = ContentValues().apply {
            put(MediaStore.Downloads.DISPLAY_NAME, header.fileName)
            put(MediaStore.Downloads.MIME_TYPE, "application/octet-stream")
            put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Swift Share")
            put(MediaStore.Downloads.IS_PENDING, 1)
        }
        val destination = contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
            ?: throw IllegalStateException("ساخت فایل مقصد ناموفق بود.")
        try {
            val digest = MessageDigest.getInstance("SHA-256")
            contentResolver.openOutputStream(destination).use { output ->
                requireNotNull(output) { "مسیر ذخیره‌سازی در دسترس نیست." }
                val buffer = ByteArray(64 * 1024)
                var received = 0L
                val progressLimiter = ProgressUpdateLimiter()
                while (received < header.fileSize) {
                    val wanted = minOf(buffer.size.toLong(), header.fileSize - received).toInt()
                    val count = input.read(buffer, 0, wanted)
                    if (count < 0) throw IllegalStateException("ارتباط پیش از پایان فایل قطع شد.")
                    output.write(buffer, 0, count)
                    digest.update(buffer, 0, count)
                    received += count
                    val value = (received.toDouble() / header.fileSize).toFloat().coerceIn(0f, 1f)
                    if (progressLimiter.shouldUpdate(
                            SystemClock.elapsedRealtime(),
                            force = received == header.fileSize
                        )
                    ) {
                        withContext(Dispatchers.Main) { progress = value }
                    }
                }
                output.flush()
            }

            check(MessageDigest.isEqual(header.sha256, digest.digest())) {
                "هش فایل با مقدار اعلام‌شده مطابقت ندارد؛ فایل حذف شد."
            }
            val completed = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
            check(contentResolver.update(destination, completed, null, null) == 1) {
                "نهایی‌سازی فایل دریافتی ناموفق بود."
            }
            val acknowledgement = DataOutputStream(BufferedOutputStream(outputStream))
            acknowledgement.writeByte(TransferProtocol.ACK_OK)
            acknowledgement.flush()
            withContext(Dispatchers.Main) {
                progress = 1f
                history = "دریافت فایل: " + header.fileName
                status = "فایل در Downloads/Swift Share ذخیره و صحت آن تأیید شد."
            }
        } catch (error: Exception) {
            contentResolver.delete(destination, null, null)
            throw error
        }
    }

    private fun answerIncoming(accept: Boolean) {
        incomingApproval?.complete(accept)
    }


    private fun checkForUpdates(showFeedback: Boolean) {
        if (updateBusy) return
        DiagnosticLogger.info("Updates", "Checking stable release metadata.")
        lifecycleScope.launch {
            updateBusy = true
            updateRetryAvailable = false
            updateProgress = 0f
            updateStatus = "در حال بررسی نسخه جدید در گیت‌هاب…"
            try {
                val update = withContext(Dispatchers.IO) {
                    UpdateManager.checkForUpdate(BuildConfig.VERSION_NAME, applicationContext)
                }
                getSharedPreferences(UPDATE_PREFS, MODE_PRIVATE).edit()
                    .putLong("last_update_check", System.currentTimeMillis())
                    .putBoolean("update_available", update != null)
                    .apply()
                availableUpdate = update
                DiagnosticLogger.info("Updates", if (update == null) "No newer stable version was found." else "Stable update is available: ${update.version}")
                if (update == null) {
                    updateStatus = "برنامه به‌روز است · نسخه " + BuildConfig.VERSION_NAME
                    downloadedApk = null
                    updateRetryAvailable = false
                    if (showFeedback) updateFeedback = "برنامه به‌روز است و نسخهٔ جدیدتری پیدا نشد."
                } else {
                    updateStatus = "نسخهٔ " + update.version + " موجود است."
                    updateRetryAvailable = false
                    if (showFeedback) showUpdateDialog = true
                }
            } catch (error: Exception) {
                DiagnosticLogger.error("Updates", "Update metadata check failed.", error)
                updateRetryAvailable = true
                updateStatus = "بررسی به‌روزرسانی ناموفق بود: " + (error.message ?: "خطای شبکه")
                if (showFeedback) updateFeedback = updateStatus
            } finally {
                updateBusy = false
            }
        }
    }

    private fun downloadAndInstallUpdate() {
        val update = availableUpdate ?: return
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !packageManager.canRequestPackageInstalls()) {
            updateStatus = "مجوز نصب برنامه‌های ناشناس را فعال کنید و دوباره دانلود و نصب را بزنید."
            startActivity(
                Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + packageName))
            )
            return
        }
        if (updateBusy) return
        lifecycleScope.launch {
            updateBusy = true
            updateProgress = -1f
            updateStatus = "در حال دریافت و بررسی فایل نسخهٔ " + update.version + "…"
            try {
                val apk = withContext(Dispatchers.IO) {
                    UpdateManager.downloadVerified(
                        update,
                        File(cacheDir, UPDATE_APK_FILE)
                    ) { value ->
                        runOnUiThread { updateProgress = value }
                    }
                }
                downloadedApk = apk
                getSharedPreferences(UPDATE_PREFS, MODE_PRIVATE).edit()
                    .putString(PENDING_UPDATE_VERSION, update.version)
                    .putBoolean("update_available", false)
                    .apply()
                updateStatus = "دانلود کامل شد؛ تأیید نصب را در پنجرهٔ اندروید انجام دهید."
                showUpdateDialog = false
                installDownloadedUpdate()
            } catch (error: Exception) {
                DiagnosticLogger.error("Updates", "Update download or verification failed.", error)
                updateRetryAvailable = true
                updateStatus = "دانلود یا بررسی فایل ناموفق بود: " + (error.message ?: "خطای شبکه")
                updateFeedback = updateStatus
            } finally {
                updateBusy = false
            }
        }
    }

    private fun installDownloadedUpdate() {
        val apk = downloadedApk
        if (apk == null || !apk.exists()) {
            updateStatus = "ابتدا به‌روزرسانی را بررسی و دریافت کنید."
            return
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !packageManager.canRequestPackageInstalls()) {
            updateStatus = "اجازه نصب از این منبع را فعال کنید، سپس دوباره نصب را بزنید."
            startActivity(
                Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:$packageName"))
            )
            return
        }
        try {
            val apkUri = FileProvider.getUriForFile(this, "$packageName.fileprovider", apk)
            val installIntent = Intent(Intent.ACTION_VIEW).apply {
                setDataAndType(apkUri, "application/vnd.android.package-archive")
                addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            startActivity(installIntent)
        } catch (error: Exception) {
            updateStatus = "باز کردن نصب‌کننده ناموفق بود: " + (error.message ?: "خطا")
        }
    }


    private fun startBrowserShare() {
        if (browserShareRunning) {
            lifecycleScope.launch {
                refreshBrowserShareAddress()
                if (browserShareUrl.isBlank()) openTetherSettings()
            }
            return
        }
        browserShareStatus = "در حال راه‌اندازی صفحهٔ انتقال فایل…"
        lifecycleScope.launch {
            try {
                val server = withContext(Dispatchers.IO) {
                    LocalWebShareServer(applicationContext).also { it.start() }
                }
                browserShareServer = server
                browserShareRunning = true
                refreshBrowserShareAddress()
                if (browserShareUrl.isBlank()) {
                    browserShareStatus = "سرور آماده است؛ هات‌اسپات همراه گوشی را در تنظیمات روشن کن."
                    openTetherSettings()
                }
                DiagnosticLogger.info("WebShare", "Browser transfer server started on port " + server.port)
            } catch (error: Exception) {
                browserShareRunning = false
                browserShareUrl = ""
                browserShareStatus = "راه‌اندازی انتقال با مرورگر ناموفق بود: " + (error.message ?: "خطای شبکه")
                DiagnosticLogger.error("WebShare", "Could not start the browser transfer server.", error)
            }
        }
    }

    private suspend fun refreshBrowserShareAddress() {
        val server = browserShareServer ?: return
        val host = withContext(Dispatchers.IO) { findHotspotIpv4Address() }
        if (host.isNullOrBlank()) {
            browserShareUrl = ""
            browserShareStatus = "سرور فعال است؛ هات‌اسپات همراه گوشی را روشن کن و دوباره بررسی آدرس را بزن."
        } else {
            browserShareUrl = server.urlFor(host)
            browserShareStatus = "آمادهٔ اتصال؛ لپ‌تاپ را به هات‌اسپات گوشی وصل کن."
        }
    }

    private fun findHotspotIpv4Address(): String? {
        return try {
            val interfaces = java.net.NetworkInterface.getNetworkInterfaces() ?: return null
            var bestScore = Int.MIN_VALUE
            var bestAddress: String? = null
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual) continue
                val name = network.name.lowercase()
                val hotspotInterface = name.contains("softap") || name.contains("tether") ||
                    name == "ap0" || name.startsWith("ap")
                val addresses = network.inetAddresses
                while (addresses.hasMoreElements()) {
                    val address = addresses.nextElement() as? java.net.Inet4Address ?: continue
                    if (!address.isSiteLocalAddress || address.isLoopbackAddress || address.isLinkLocalAddress) continue
                    val host = address.hostAddress ?: continue
                    val score = when {
                        host == "192.168.43.1" -> 1000
                        host == "192.168.49.1" -> 950
                        hotspotInterface -> 900
                        host.startsWith("192.168.") && name.contains("wlan") -> 800
                        host.startsWith("192.168.") -> 650
                        name.contains("wlan") -> 500
                        else -> 100
                    }
                    if (score > bestScore) {
                        bestScore = score
                        bestAddress = host
                    }
                }
            }
            bestAddress
        } catch (_: Exception) {
            null
        }
    }

    private fun openTetherSettings() {
        try {
            startActivity(Intent("android.settings.TETHER_SETTINGS"))
        } catch (_: Exception) {
            try {
                startActivity(Intent(Settings.ACTION_WIRELESS_SETTINGS))
            } catch (error: Exception) {
                browserShareStatus = "بازکردن تنظیمات هات‌اسپات ناموفق بود: " + (error.message ?: "خطا")
            }
        }
    }

    private fun copyBrowserShareUrl() {
        if (browserShareUrl.isBlank()) return
        val clipboard = getSystemService(CLIPBOARD_SERVICE) as ClipboardManager
        clipboard.setPrimaryClip(ClipData.newPlainText("Swift Share Web", browserShareUrl))
        browserShareStatus = "آدرس اتصال کپی شد؛ آن را در مرورگر لپ‌تاپ وارد کن."
    }

    private fun stopBrowserShare() {
        val server = browserShareServer
        browserShareServer = null
        browserShareRunning = false
        browserShareUrl = ""
        browserShareStatus = "اشتراک‌گذاری مرورگر متوقف شد؛ هات‌اسپات گوشی روشن می‌ماند."
        lifecycleScope.launch(Dispatchers.IO) { runCatching { server?.close() } }
        DiagnosticLogger.info("WebShare", "Browser transfer server stopped.")
    }

    override fun onResume() {
        super.onResume()
        if (browserShareRunning) {
            lifecycleScope.launch {
                delay(350L)
                refreshBrowserShareAddress()
            }
        }
        if (manualHotspotSetupPending) {
            manualHotspotSetupPending = false
            resumeManualHotspotGroupSetup()
            return
        }
        if (groupCreationPending && !groupManualFallbackActive && !groupJoinRequested) {
            val permission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                Manifest.permission.NEARBY_WIFI_DEVICES
            } else {
                Manifest.permission.ACCESS_FINE_LOCATION
            }
            val permissionGranted = ContextCompat.checkSelfPermission(this, permission) == PackageManager.PERMISSION_GRANTED
            val locationReady = Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU || isWifiLocationModeEnabled()
            if (permissionGranted && locationReady) {
                wifiLocationRequired = false
                prepareWifiGroupNetwork()
            }
        } else if (!groupJoinRequested &&
            wifiLocationRequired && isWifiLocationModeEnabled()) {
            wifiLocationRequired = false
            startWifiHotspot()
        }
    }

    override fun onDestroy() {
        browserShareServer?.close()
        browserShareServer = null
        sendJob?.cancel()
        try { activeWifiSocket?.close() } catch (_: Exception) { }
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }
        activePreparedSendFile?.delete()
        activePreparedSendFile = null
        stopWifiReceiving()
        super.onDestroy()
    }
}
@androidx.compose.runtime.Composable
private fun PermissionsIntroDialog(
    dontShowAgain: Boolean,
    onDontShowAgainChange: (Boolean) -> Unit,
    onContinue: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text("مجوزهای لازم") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(9.dp)) {
                Text("برای کارکرد کامل Swift Share، دسترسی‌های زیر لازم‌اند:")
                Text("• دوربین: اسکن کد QR و جفت‌سازی امن")
                Text("• شبکه Wi-Fi: ایجاد هات‌اسپات یا پیوستن به گروه دستگاه دیگر")
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    Text("• دستگاه‌های Wi-Fi نزدیک: راه‌اندازی اتصال مستقیم")
                } else {
                    Text("• مکان‌یابی در Android 10 تا 12: الزام خود اندروید برای راه‌اندازی هات‌اسپات؛ برنامه مختصات GPS را نمی‌خواند.")
                }
                Text("پس از ادامه، پنجره‌های رسمی اندروید برای تأیید هر گروه مجوز نمایش داده می‌شوند. می‌توانی هر مجوز را جداگانه رد کنی؛ قابلیت مربوط به آن مجوز در دسترس نخواهد بود.")
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = dontShowAgain, onCheckedChange = onDontShowAgainChange)
                    Text("دیگر نشان داده نشود", color = SharePalette.Text)
                }
            }
        },
        confirmButton = { TextButton(onClick = onContinue) { Text("تأیید و ادامه") } },
        dismissButton = { TextButton(onClick = onDismiss) { Text("فعلاً نه") } },
        containerColor = SharePalette.Surface,
        titleContentColor = SharePalette.Text,
        textContentColor = SharePalette.Muted
    )
}
@androidx.compose.runtime.Composable
private fun MainScreen(
    progress: Float,
    sending: Boolean,
    onCancelSend: () -> Unit,
    history: String,
    browserShareUrl: String,
    browserShareRunning: Boolean,
    browserShareStatus: String,
    onStartBrowserShare: () -> Unit,
    onStopBrowserShare: () -> Unit,
    onCopyBrowserShareUrl: () -> Unit,
    updateAvailable: Boolean,
    onOpenUpdates: () -> Unit,
    incomingDeviceName: String?,
    onSend: () -> Unit,
    onAcceptIncoming: () -> Unit,
    onRejectIncoming: () -> Unit,
    wifiDevices: List<WifiPeer>,
    selectedWifiHost: String,
    wifiStatus: String,
    wifiReceiving: Boolean,
    wifiHotspotName: String,
    wifiHotspotPassword: String,
    wifiHotspotStatus: String,
    wifiLocationRequired: Boolean,
    onCopyHotspotPassword: () -> Unit,
    onRetryHotspot: () -> Unit,
    onManualHotspotSetup: () -> Unit,
    onSelectWifi: (String) -> Unit,
    onOpenSettings: () -> Unit,
    onCreateGroup: () -> Unit,
    onJoinGroup: () -> Unit,
    groupInvitation: String,
    showGroupInvitationDialog: Boolean,
    onDismissGroupInvitation: () -> Unit,
    onCopyGroupInvitation: () -> Unit
) {
    val connected = wifiDevices.isNotEmpty()
    val qrBitmap = remember(groupInvitation) {
        if (groupInvitation.isBlank()) null else runCatching {
            val matrix = QRCodeWriter().encode(groupInvitation, BarcodeFormat.QR_CODE, 640, 640)
            Bitmap.createBitmap(matrix.width, matrix.height, Bitmap.Config.ARGB_8888).apply {
                for (y in 0 until matrix.height) {
                    for (x in 0 until matrix.width) {
                        setPixel(
                            x, y,
                            if (matrix[x, y]) android.graphics.Color.BLACK else android.graphics.Color.WHITE
                        )
                    }
                }
            }
        }.getOrNull()
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        item { HomeTopBar(updateAvailable, onOpenUpdates, onOpenSettings) }
        item {
            BrowserShareCard(
                url = browserShareUrl,
                running = browserShareRunning,
                status = browserShareStatus,
                onStart = onStartBrowserShare,
                onStop = onStopBrowserShare,
                onCopy = onCopyBrowserShareUrl
            )
        }
        if (!connected) {
            item {
                Column(
                    modifier = Modifier.fillMaxWidth()
                        .animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
                        .background(
                            Brush.linearGradient(
                                listOf(SharePalette.SurfaceRaised, SharePalette.Surface, Color(0xFF172B3D))
                            ),
                            RoundedCornerShape(22.dp)
                        )
                        .padding(18.dp),
                    verticalArrangement = Arrangement.spacedBy(13.dp)
                ) {
                    Text(
                        "اتصال مستقیم و امن",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.titleLarge,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        "یک گروه بسازید یا با اسکن کد QR به گروه دستگاه دیگر بپیوندید. بعد از اتصال، ارسال و دریافت برای هر دو دستگاه فعال است.",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.bodyMedium
                    )
                    ActionButton(
                        modifier = Modifier.fillMaxWidth(),
                        label = "ایجاد گروه",
                        icon = Icons.Rounded.Wifi,
                        accent = SharePalette.Primary,
                        onClick = onCreateGroup
                    )
                    ActionButton(
                        modifier = Modifier.fillMaxWidth(),
                        label = "پیوستن به گروه",
                        icon = Icons.Rounded.QrCodeScanner,
                        accent = SharePalette.Mint,
                        onClick = onJoinGroup
                    )
                }
            }
            item {
                HotspotInfoCard(
                    ssid = wifiHotspotName,
                    password = wifiHotspotPassword,
                    status = wifiHotspotStatus,
                    locationRequired = wifiLocationRequired,
                    onCopyPassword = onCopyHotspotPassword,
                    onRetry = onRetryHotspot
                )
            }
        } else {
            item {
                Column(
                    modifier = Modifier.fillMaxWidth()
                        .animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
                        .background(
                            Brush.linearGradient(
                                listOf(Color(0xFF183B3A), SharePalette.Surface, SharePalette.SurfaceRaised)
                            ),
                            RoundedCornerShape(22.dp)
                        )
                        .padding(18.dp),
                    verticalArrangement = Arrangement.spacedBy(12.dp)
                ) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Rounded.CheckCircle, contentDescription = null, tint = SharePalette.Mint)
                        Spacer(Modifier.width(9.dp))
                        Text(
                            "گروه متصل است",
                            color = SharePalette.Text,
                            style = MaterialTheme.typography.titleLarge,
                            fontWeight = FontWeight.Bold
                        )
                    }
                    Text("اعضای گروه", color = SharePalette.Muted, style = MaterialTheme.typography.labelMedium)
                    wifiDevices.forEach { peer ->
                        DeviceItem(
                            name = peer.name,
                            detail = peer.host,
                            selected = selectedWifiHost == peer.host,
                            icon = Icons.Rounded.Devices,
                            onClick = { onSelectWifi(peer.host) }
                        )
                    }
                    Text(
                        "هر دو دستگاه می‌توانند بدون انتخاب حالت جداگانه فایل ارسال یا دریافت کنند.",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.bodyMedium
                    )
                    ActionButton(
                        modifier = Modifier.fillMaxWidth(),
                        label = if (sending) "در حال ارسال…" else "انتخاب فایل و ارسال",
                        icon = Icons.Rounded.Send,
                        accent = SharePalette.Primary,
                        enabled = !sending,
                        onClick = onSend
                    )
                    if (sending || progress > 0f) {
                        ConnectionCard(wifiReceiving, wifiStatus, progress, sending, onCancelSend)
                    }
                    Text(wifiStatus, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
                }
            }
        }
        if (!wifiHotspotStatus.isBlank() && connected) {
            item {
                Text(wifiHotspotStatus, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
        }
        item { RecentActivity(history) }
    }

    if (showGroupInvitationDialog) {
        AlertDialog(
            onDismissRequest = onDismissGroupInvitation,
            title = { Text("دعوت به گروه Swift Share") },
            text = {
                Column(
                    modifier = Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(9.dp),
                    horizontalAlignment = Alignment.CenterHorizontally
                ) {
                    Text(
                        "ابتدا رایانه را به شبکهٔ هات‌اسپات گوشی وصل کنید؛ سپس در ویندوز «پیوستن به گروه» را بزنید و کد دعوت را وارد کنید.",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.bodyMedium
                    )
                    if (qrBitmap != null) {
                        Image(
                            bitmap = qrBitmap.asImageBitmap(),
                            contentDescription = "کد QR دعوت گروه",
                            modifier = Modifier.size(220.dp)
                                .background(Color.White, RoundedCornerShape(12.dp))
                                .padding(8.dp)
                        )
                    } else {
                        LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
                        Text("در انتظار آماده‌شدن هات‌اسپات و نشانی شبکه…", color = SharePalette.Muted)
                    }
                    if (wifiHotspotName.isNotBlank()) {
                        Text("نام شبکه: $wifiHotspotName", color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
                        Text("رمز شبکه: $wifiHotspotPassword", color = SharePalette.Muted)
                    }
                    if (groupInvitation.isNotBlank()) {
                        Text("کد دعوت (برای واردکردن در ویندوز):", color = SharePalette.Muted)
                        Text(
                            groupInvitation,
                            color = SharePalette.Primary,
                            style = MaterialTheme.typography.labelSmall
                        )
                    }
                    Text(
                        wifiStatus,
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            },
            confirmButton = {
                if (groupInvitation.isBlank()) {
                    TextButton(onClick = onManualHotspotSetup) {
                        Text("راه‌اندازی دستی هات‌اسپات")
                    }
                } else {
                    TextButton(onClick = onCopyGroupInvitation) {
                        Text("کپی کد دعوت")
                    }
                }
            },
            dismissButton = { TextButton(onClick = onDismissGroupInvitation) { Text("بستن") } },
            containerColor = SharePalette.Surface,
            titleContentColor = SharePalette.Text,
            textContentColor = SharePalette.Muted
        )
    }

    if (incomingDeviceName != null) {
        AlertDialog(
            onDismissRequest = onRejectIncoming,
            title = { Text("درخواست دریافت فایل") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(incomingDeviceName)
                    Text("درخواست ارسال فایل دارد.", color = SharePalette.Muted)
                }
            },
            confirmButton = {
                Button(
                    onClick = onAcceptIncoming,
                    modifier = Modifier.height(48.dp),
                    shape = RoundedCornerShape(14.dp),
                    colors = ButtonDefaults.buttonColors(
                        containerColor = SharePalette.Mint,
                        contentColor = SharePalette.Background
                    )
                ) { Text("تأیید") }
            },
            dismissButton = { TextButton(onClick = onRejectIncoming) { Text("رد") } }
        )
    }
}


@androidx.compose.runtime.Composable
private fun BrowserShareCard(
    url: String,
    running: Boolean,
    status: String,
    onStart: () -> Unit,
    onStop: () -> Unit,
    onCopy: () -> Unit
) {
    val qrBitmap = remember(url) {
        if (url.isBlank()) null else runCatching {
            val matrix = QRCodeWriter().encode(url, BarcodeFormat.QR_CODE, 480, 480)
            Bitmap.createBitmap(matrix.width, matrix.height, Bitmap.Config.ARGB_8888).apply {
                for (y in 0 until matrix.height) {
                    for (x in 0 until matrix.width) {
                        setPixel(x, y, if (matrix[x, y]) android.graphics.Color.BLACK else android.graphics.Color.WHITE)
                    }
                }
            }
        }.getOrNull()
    }
    Card(
        modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(260, easing = FastOutSlowInEasing)),
        shape = RoundedCornerShape(20.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(Icons.Rounded.Wifi, contentDescription = null, tint = SharePalette.Mint)
                Spacer(Modifier.size(8.dp))
                Text(
                    "انتقال فایل با مرورگر",
                    modifier = Modifier.weight(1f),
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.Bold
                )
                Text("WEB", color = SharePalette.Mint, style = MaterialTheme.typography.labelSmall)
            }
            Text(
                "بدون نصب برنامه روی ویندوز؛ گوشی هات‌اسپات می‌سازد و لپ‌تاپ فقط با مرورگر وصل می‌شود.",
                color = SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall
            )
            Text(status, color = if (url.isNotBlank()) SharePalette.Mint else SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall)
            if (!running) {
                ActionButton(
                    modifier = Modifier.fillMaxWidth(),
                    label = "راه‌اندازی انتقال با مرورگر",
                    icon = Icons.Rounded.Wifi,
                    accent = SharePalette.Primary,
                    onClick = onStart
                )
            } else if (url.isBlank()) {
                LinearProgressIndicator(
                    modifier = Modifier.fillMaxWidth().height(4.dp),
                    color = SharePalette.Mint,
                    trackColor = SharePalette.SurfaceSoft
                )
                Text(
                    "در تنظیمات گوشی، «نقطه اتصال همراه» را روشن کن. برای اشتراک اینترنت، دیتای موبایل را هم روشن بگذار.",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
                ActionButton(
                    modifier = Modifier.fillMaxWidth(),
                    label = "بازکردن تنظیمات هات‌اسپات",
                    icon = Icons.Rounded.Refresh,
                    accent = SharePalette.Primary,
                    onClick = onStart
                )
                TextButton(onClick = onStop) { Text("توقف سرور مرورگر") }
            } else {
                if (qrBitmap != null) {
                    Image(
                        bitmap = qrBitmap.asImageBitmap(),
                        contentDescription = "کد QR اتصال مرورگر",
                        modifier = Modifier.size(176.dp)
                            .background(Color.White, RoundedCornerShape(12.dp))
                            .padding(7.dp)
                    )
                }
                Text(
                    "لپ‌تاپ را به هات‌اسپات گوشی وصل کن و این آدرس را در مرورگر باز کن:",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
                Text(
                    url,
                    color = SharePalette.Primary,
                    style = MaterialTheme.typography.labelMedium,
                    textAlign = TextAlign.Center
                )
                Text(
                    "انتقال فایل بدون اینترنت انجام می‌شود؛ با روشن بودن دیتای موبایل، اینترنت لپ‌تاپ هم از گوشی تأمین می‌شود.",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                    ActionButton(
                        modifier = Modifier.weight(1f),
                        label = "کپی آدرس",
                        icon = Icons.Rounded.FolderOpen,
                        accent = SharePalette.Primary,
                        onClick = onCopy
                    )
                    ActionButton(
                        modifier = Modifier.weight(1f),
                        label = "توقف",
                        icon = Icons.Rounded.Close,
                        accent = SharePalette.SurfaceRaised,
                        contentColor = SharePalette.Text,
                        onClick = onStop
                    )
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun HomeTopBar(updateAvailable: Boolean, onOpenUpdates: () -> Unit, onOpenSettings: () -> Unit) {
    val updateTransition = rememberInfiniteTransition(label = "update-indicator")
    val updatePulse by updateTransition.animateFloat(
        initialValue = 1f,
        targetValue = if (updateAvailable) 0.28f else 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(760, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse
        ),
        label = "update-indicator-pulse"
    )
    val titleOffset by animateFloatAsState(
        targetValue = if (updateAvailable) -1.5f else 0f,
        animationSpec = tween(420, easing = FastOutSlowInEasing),
        label = "home-title-motion"
    )
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween
    ) {
        Text(
            "انتقال فایل",
            modifier = Modifier.graphicsLayer { translationY = titleOffset },
            color = SharePalette.Text,
            style = MaterialTheme.typography.headlineSmall,
            fontWeight = FontWeight.Bold
        )
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(
                modifier = Modifier.size(40.dp).clickable(onClick = onOpenUpdates),
                contentAlignment = Alignment.Center
            ) {
                if (updateAvailable) {
                    Box(
                        Modifier.size(25.dp)
                            .graphicsLayer { alpha = updatePulse * 0.32f }
                            .background(SharePalette.Mint, CircleShape)
                    )
                }
                Box(
                    Modifier.size(10.dp)
                        .graphicsLayer { alpha = if (updateAvailable) updatePulse else 0.92f }
                        .background(if (updateAvailable) SharePalette.Mint else Color(0xFF52C98A), CircleShape)
                )
            }
            Box(
                modifier = Modifier.size(40.dp).clickable(onClick = onOpenSettings),
                contentAlignment = Alignment.Center
            ) {
                FourSquareMenuGlyph()
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun FourSquareMenuGlyph() {
    val dot = Modifier.size(5.dp).clip(CircleShape).background(Color.White.copy(alpha = 0.97f))
    Column(verticalArrangement = Arrangement.spacedBy(7.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(7.dp)) {
            Box(dot)
            Box(dot)
        }
        Row(horizontalArrangement = Arrangement.spacedBy(7.dp)) {
            Box(dot)
            Box(dot)
        }
    }
}

@androidx.compose.runtime.Composable
private fun HotspotInfoCard(
    ssid: String,
    password: String,
    status: String,
    locationRequired: Boolean,
    onCopyPassword: () -> Unit,
    onRetry: () -> Unit
) {
    Card(
        modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(240, easing = FastOutSlowInEasing)),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(14.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(Icons.Rounded.Wifi, contentDescription = null, tint = SharePalette.Mint)
                Spacer(Modifier.size(8.dp))
                Text(
                    "نقطه اتصال گوشی",
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.Bold
                )
            }
            Text(
                status,
                color = SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall
            )
            if (ssid.isNotBlank() && password.isNotBlank()) {
                Text("نام شبکه: $ssid", color = SharePalette.Text, style = MaterialTheme.typography.bodyMedium)
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        "رمز: $password",
                        modifier = Modifier.weight(1f),
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.bodyMedium
                    )
                    TextButton(onClick = onCopyPassword) { Text("کپی رمز") }
                }
                Text(
                    "در لپ‌تاپ، از فهرست Wi-Fi به این شبکه وصل شو؛ سپس QR ویندوز را با گوشی اسکن کن. اینترنت یا مودم مشترک لازم نیست.",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
            } else {
                TextButton(onClick = onRetry) {
                    Text(if (locationRequired) "روشن‌کردن مکان‌یابی" else "تلاش دوباره")
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun ConnectionCard(
    receiving: Boolean,
    status: String,
    progress: Float,
    sending: Boolean,
    onCancelSend: () -> Unit
) {
    val accent = SharePalette.Primary
    val animatedProgress by animateFloatAsState(targetValue = progress.coerceIn(0f, 1f), animationSpec = tween(220, easing = FastOutSlowInEasing), label = "transfer-progress")
    Card(
        modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(260, easing = FastOutSlowInEasing)),
        shape = RoundedCornerShape(22.dp),
        colors = CardDefaults.cardColors(
            containerColor = Color(0xFF173450)
        )
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(
                    modifier = Modifier.weight(1f),
                    verticalArrangement = Arrangement.spacedBy(4.dp)
                ) {
                    Text(
                        if (sending) "در حال ارسال" else if (receiving) "اتصال فعال" else "آماده برای انتقال",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.titleLarge,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        status,
                        color = Color(0xFFD4E0EF),
                        style = MaterialTheme.typography.bodySmall,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }
                Surface(
                    shape = RoundedCornerShape(15.dp),
                    color = Color.White.copy(alpha = 0.10f),
                    modifier = Modifier.size(48.dp)
                ) {
                    Box(contentAlignment = Alignment.Center) {
                        Icon(
                            Icons.Rounded.Wifi,
                            contentDescription = null,
                            tint = accent,
                            modifier = Modifier.size(26.dp)
                        )
                    }
                }
            }
            Row(verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.size(8.dp).background(accent, CircleShape))
                Spacer(Modifier.size(7.dp))
                Text(
                    if (sending) "ارسال فعال" else if (receiving) "اتصال فعال" else "آماده",
                    color = Color(0xFFD4E0EF),
                    style = MaterialTheme.typography.labelMedium
                )
                Spacer(Modifier.weight(1f))
                if (progress > 0f) {
                    Text(
                        (animatedProgress * 100).toInt().toString() + "٪",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.labelMedium
                    )
                }
            }
            if (progress > 0f) {
                LinearProgressIndicator(
                    progress = animatedProgress,
                    modifier = Modifier.fillMaxWidth().height(5.dp).clip(CircleShape),
                    color = accent,
                    trackColor = Color.White.copy(alpha = 0.14f)
                )
            }
            if (sending) {
                ActionButton(
                    modifier = Modifier.fillMaxWidth(),
                    label = "لغو",
                    icon = Icons.Rounded.Close,
                    accent = Color(0xFF5A2D3A),
                    contentColor = Color.White,
                    onClick = onCancelSend
                )
            }
        }
    }
}



@androidx.compose.runtime.Composable
private fun ActionButton(
    modifier: Modifier,
    label: String,
    icon: ImageVector,
    accent: Color,
    contentColor: Color = SharePalette.Background,
    enabled: Boolean = true,
    onClick: () -> Unit
) {
    Button(
        onClick = onClick,
        enabled = enabled,
        modifier = modifier.height(52.dp).animateContentSize(animationSpec = tween(170)),
        shape = RoundedCornerShape(15.dp),
        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 8.dp),
        colors = ButtonDefaults.buttonColors(
            containerColor = accent,
            contentColor = contentColor,
            disabledContainerColor = SharePalette.SurfaceSoft,
            disabledContentColor = SharePalette.Muted
        )
    ) {
        Icon(icon, contentDescription = null, modifier = Modifier.size(18.dp))
        Spacer(Modifier.size(7.dp))
        Text(
            label,
            style = MaterialTheme.typography.labelLarge,
            maxLines = 1,
            softWrap = false,
            overflow = TextOverflow.Ellipsis
        )
    }
}

@androidx.compose.runtime.Composable
private fun SectionHeader(
    title: String,
    action: String? = null,
    onAction: (() -> Unit)? = null
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween
    ) {
        Text(
            title,
            color = SharePalette.Text,
            style = MaterialTheme.typography.titleMedium,
            fontWeight = FontWeight.Bold
        )
        if (action != null && onAction != null) {
            ActionButton(
                modifier = Modifier.width(116.dp),
                label = action,
                icon = Icons.Rounded.Search,
                accent = SharePalette.SurfaceRaised,
                contentColor = SharePalette.Text,
                onClick = onAction
            )
        }
    }
}

@androidx.compose.runtime.Composable
private fun EmptyStateCard(icon: ImageVector, title: String) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(20.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 18.dp, vertical = 18.dp),
            horizontalArrangement = Arrangement.Center,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Icon(icon, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(24.dp))
            Spacer(Modifier.size(10.dp))
            Text(title, color = SharePalette.Muted, style = MaterialTheme.typography.titleSmall)
        }
    }
}

@androidx.compose.runtime.Composable
private fun DeviceItem(
    name: String,
    detail: String,
    selected: Boolean,
    icon: ImageVector,
    enabled: Boolean = true,
    onClick: () -> Unit
) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        onClick = onClick,
        enabled = enabled,
        shape = RoundedCornerShape(17.dp),
        colors = CardDefaults.cardColors(
            containerColor = if (selected) SharePalette.PrimaryDeep.copy(alpha = 0.65f) else SharePalette.Surface
        )
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 13.dp, vertical = 11.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Surface(
                modifier = Modifier.size(40.dp),
                shape = RoundedCornerShape(12.dp),
                color = SharePalette.SurfaceRaised
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Icon(
                        icon,
                        contentDescription = null,
                        tint = if (selected) SharePalette.Mint else SharePalette.Primary,
                        modifier = Modifier.size(20.dp)
                    )
                }
            }
            Spacer(Modifier.size(11.dp))
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(2.dp)
            ) {
                Text(
                    name,
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleSmall,
                    fontWeight = FontWeight.SemiBold,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
                Text(
                    detail,
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
            if (selected) {
                Icon(Icons.Rounded.CheckCircle, contentDescription = "انتخاب‌شده", tint = SharePalette.Mint)
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun RecentActivity(history: String) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(13.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Surface(
                modifier = Modifier.size(38.dp),
                shape = RoundedCornerShape(12.dp),
                color = SharePalette.SurfaceRaised
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Icon(Icons.Rounded.FolderOpen, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(19.dp))
                }
            }
            Spacer(Modifier.size(10.dp))
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(2.dp)
            ) {
                Text("آخرین فعالیت", color = SharePalette.Text, style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
                Text(
                    history,
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun UpdatePromptDialog(
    info: AppUpdate,
    currentVersion: String,
    currentVersionCode: Long,
    busy: Boolean,
    progress: Float,
    status: String,
    onDownload: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = { if (!busy) onDismiss() },
        title = { Text("تغییرات نسخهٔ جدید", fontWeight = FontWeight.Bold) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(
                    "نسخهٔ فعلی: " + currentVersion + " (کد " + currentVersionCode + ")",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.labelMedium
                )
                Text(
                    "نسخهٔ جدید: " + info.version + " (کد " + info.versionCode + ")",
                    color = SharePalette.Primary,
                    style = MaterialTheme.typography.titleSmall,
                    fontWeight = FontWeight.SemiBold
                )
                Text(
                    info.notes.ifBlank { "بهبود عملکرد و رفع اشکال‌های برنامه." },
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.bodyMedium
                )
                if (busy) {
                    if (progress < 0f) {
                        LinearProgressIndicator(
                            modifier = Modifier.fillMaxWidth().height(6.dp).clip(CircleShape),
                            color = SharePalette.Primary,
                            trackColor = SharePalette.SurfaceSoft
                        )
                        Text(
                            "در حال دریافت…",
                            color = SharePalette.Muted,
                            style = MaterialTheme.typography.labelMedium
                        )
                    } else {
                        LinearProgressIndicator(
                            progress = progress.coerceIn(0f, 1f),
                            modifier = Modifier.fillMaxWidth().height(6.dp).clip(CircleShape),
                            color = SharePalette.Primary,
                            trackColor = SharePalette.SurfaceSoft
                        )
                        Text(
                            (progress.coerceIn(0f, 1f) * 100).toInt().toString() + "٪",
                            color = SharePalette.Muted,
                            style = MaterialTheme.typography.labelMedium
                        )
                    }
                }
                if (status.isNotBlank()) {
                    Text(status, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
            }
        },
        confirmButton = {
            Button(
                onClick = onDownload,
                enabled = !busy,
                modifier = Modifier.height(48.dp),
                shape = RoundedCornerShape(13.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = SharePalette.Primary,
                    contentColor = SharePalette.Background
                )
            ) { Text(if (busy) "دریافت…" else "دریافت", maxLines = 1) }
        },
        dismissButton = {
            TextButton(onClick = onDismiss, enabled = !busy) { Text("بعداً") }
        },
        containerColor = SharePalette.Surface,
        titleContentColor = SharePalette.Text,
        textContentColor = SharePalette.Muted
    )
}

@androidx.compose.runtime.Composable
private fun SettingsScreen(
    language: String,
    version: String,
    updateStatus: String,
    updateBusy: Boolean,
    retryAvailable: Boolean,
    updateProgress: Float,
    hasDownloadedUpdate: Boolean,
    onLanguageChange: (String) -> Unit,
    onBack: () -> Unit,
    onCheckUpdates: () -> Unit,
    onInstallUpdate: () -> Unit
) {
    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Surface(
                    modifier = Modifier.size(42.dp).clip(CircleShape).clickable(onClick = onBack),
                    shape = CircleShape,
                    color = SharePalette.SurfaceRaised
                ) {
                    Box(contentAlignment = Alignment.Center) {
                        Icon(Icons.Rounded.ArrowBack, contentDescription = "بازگشت", tint = SharePalette.Text)
                    }
                }
                Spacer(Modifier.size(12.dp))
                Text(
                    "تنظیمات",
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.headlineSmall,
                    fontWeight = FontWeight.Bold
                )
            }
        }
        item {
            SettingsInfoPanel("زبان برنامه", Icons.Rounded.Info) {
                Row(
                    modifier = Modifier.fillMaxWidth()
                        .background(SharePalette.SurfaceRaised, RoundedCornerShape(14.dp))
                        .padding(4.dp),
                    horizontalArrangement = Arrangement.spacedBy(5.dp)
                ) {
                    listOf("fa" to "فارسی", "en" to "English").forEach { (code, label) ->
                        Surface(
                            modifier = Modifier.weight(1f).clip(RoundedCornerShape(11.dp))
                                .clickable { onLanguageChange(code) },
                            color = if (language == code) SharePalette.PrimaryDeep else Color.Transparent,
                            shape = RoundedCornerShape(11.dp)
                        ) {
                            Box(
                                modifier = Modifier.height(46.dp),
                                contentAlignment = Alignment.Center
                            ) {
                                Text(
                                    label,
                                    color = if (language == code) SharePalette.Text else SharePalette.Muted,
                                    fontWeight = if (language == code) FontWeight.Bold else FontWeight.Medium
                                )
                            }
                        }
                    }
                }
            }
        }
        item {
            SettingsInfoPanel("امنیت", Icons.Rounded.CheckCircle) {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("رمزنگاری Wi-Fi · AES-GCM", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
                    Text("تأیید درخواست پیش از دریافت", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
                }
            }
        }
        item {
            UpdatePanel(
                version = version,
                status = updateStatus,
                busy = updateBusy,
                retryAvailable = retryAvailable,
                progress = updateProgress,
                hasDownloadedUpdate = hasDownloadedUpdate,
                onCheck = onCheckUpdates,
                onInstall = onInstallUpdate
            )
        }
        item { DiagnosticsPanel() }
    }
}


@androidx.compose.runtime.Composable
private fun DiagnosticsPanel() {
    val context = LocalContext.current
    var enabled by remember { mutableStateOf(DiagnosticLogger.isEnabled()) }
    var selectedLevel by remember { mutableStateOf(DiagnosticLogger.minimumLevel()) }
    var entries by remember { mutableStateOf(DiagnosticLogger.readRecent(100)) }
    var summary by remember { mutableStateOf(DiagnosticLogger.summary()) }
    var showClearConfirmation by remember { mutableStateOf(false) }
    var feedback by remember { mutableStateOf("") }

    SettingsInfoPanel("گزارش‌گیری و عیب‌یابی", Icons.Rounded.Info) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
                Text("ثبت گزارش‌های فنی", color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
                Text(
                    if (enabled) "ثبت گزارش‌ها فعال است" else "ثبت گزارش‌ها غیرفعال است",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
            }
            Switch(checked = enabled, onCheckedChange = {
                enabled = it
                DiagnosticLogger.setEnabled(it)
            })
        }

        Text("سطح جزئیات", color = SharePalette.Text, style = MaterialTheme.typography.labelLarge)
        Row(horizontalArrangement = Arrangement.spacedBy(5.dp)) {
            listOf("VERBOSE" to "کامل", "INFO" to "عادی", "WARNING" to "هشدار", "ERROR" to "خطا")
                .forEach { (level, label) ->
                    Surface(
                        modifier = Modifier.weight(1f).height(40.dp).clip(RoundedCornerShape(10.dp))
                            .clickable {
                                selectedLevel = level
                                DiagnosticLogger.setMinimumLevel(level)
                            },
                        color = if (selectedLevel == level) SharePalette.PrimaryDeep else SharePalette.SurfaceRaised,
                        shape = RoundedCornerShape(10.dp)
                    ) {
                        Box(contentAlignment = Alignment.Center) {
                            Text(label, color = SharePalette.Text, fontSize = 10.sp,
                                fontWeight = if (selectedLevel == level) FontWeight.Bold else FontWeight.Medium)
                        }
                    }
                }
        }

        Text(summary, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
        Text("گزارش‌های اخیر", color = SharePalette.Text, style = MaterialTheme.typography.labelLarge)
        Text(
            entries.ifBlank { "هنوز گزارشی ثبت نشده است" },
            modifier = Modifier.fillMaxWidth().heightIn(max = 190.dp)
                .verticalScroll(rememberScrollState())
                .background(SharePalette.Background, RoundedCornerShape(10.dp))
                .padding(10.dp),
            color = SharePalette.Muted,
            fontSize = 10.sp,
            lineHeight = 14.sp
        )
        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(5.dp)) {
            TextButton(onClick = {
                entries = DiagnosticLogger.readRecent(100)
                summary = DiagnosticLogger.summary()
                feedback = "گزارش‌ها تازه‌سازی شدند"
            }) { Text("تازه‌سازی") }
            TextButton(onClick = {
                try {
                    val reportFile = DiagnosticLogger.exportToCache()
                    val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", reportFile)
                    val sendIntent = Intent(Intent.ACTION_SEND).apply {
                        type = "text/plain"
                        putExtra(Intent.EXTRA_STREAM, uri)
                        addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                    }
                    context.startActivity(Intent.createChooser(sendIntent, "خروجی گزارش Swift Share"))
                    feedback = "گزارش آماده اشتراک‌گذاری است"
                } catch (error: Exception) {
                    DiagnosticLogger.error("Diagnostics", "Could not export or share diagnostic text report.", error)
                    feedback = "خروجی گزارش ناموفق بود"
                }
            }) { Text("خروجی و اشتراک") }
            TextButton(onClick = { showClearConfirmation = true }) { Text("پاک کردن") }
        }
        if (feedback.isNotBlank()) {
            Text(feedback, color = SharePalette.Mint, style = MaterialTheme.typography.bodySmall)
        }
    }

    if (showClearConfirmation) {
        AlertDialog(
            onDismissRequest = { showClearConfirmation = false },
            title = { Text("پاک کردن گزارش‌ها") },
            text = { Text("آیا همه گزارش‌های ذخیره‌شده پاک شوند؟") },
            confirmButton = {
                TextButton(onClick = {
                    DiagnosticLogger.clear()
                    entries = DiagnosticLogger.readRecent(100)
                    summary = DiagnosticLogger.summary()
                    feedback = "گزارش‌ها پاک شدند"
                    showClearConfirmation = false
                }) { Text("پاک کردن") }
            },
            dismissButton = { TextButton(onClick = { showClearConfirmation = false }) { Text("لغو") } },
            containerColor = SharePalette.Surface,
            titleContentColor = SharePalette.Text,
            textContentColor = SharePalette.Muted
        )
    }
}

@androidx.compose.runtime.Composable
private fun SettingsInfoPanel(
    title: String,
    icon: ImageVector,
    content: @androidx.compose.runtime.Composable androidx.compose.foundation.layout.ColumnScope.() -> Unit
) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(19.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(15.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(icon, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(20.dp))
                Spacer(Modifier.size(9.dp))
                Text(title, color = SharePalette.Text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
            }
            content()
        }
    }
}

@androidx.compose.runtime.Composable
private fun UpdatePanel(
    version: String,
    status: String,
    busy: Boolean,
    retryAvailable: Boolean,
    progress: Float,
    hasDownloadedUpdate: Boolean,
    onCheck: () -> Unit,
    onInstall: () -> Unit
) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(19.dp),
        colors = CardDefaults.cardColors(containerColor = SharePalette.Surface)
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(15.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Surface(
                    modifier = Modifier.size(40.dp),
                    shape = RoundedCornerShape(12.dp),
                    color = SharePalette.Primary.copy(alpha = 0.13f)
                ) {
                    Box(contentAlignment = Alignment.Center) {
                        Icon(Icons.Rounded.Update, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(20.dp))
                    }
                }
                Spacer(Modifier.size(10.dp))
                Column(
                    modifier = Modifier.weight(1f),
                    verticalArrangement = Arrangement.spacedBy(2.dp)
                ) {
                    Text("به‌روزرسانی برنامه", color = SharePalette.Text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                    Text("نسخهٔ " + version, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
                }
            }
            Text(
                status,
                color = SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            if (busy) {
                if (progress < 0f) {
                    LinearProgressIndicator(
                        modifier = Modifier.fillMaxWidth().height(5.dp).clip(CircleShape),
                        color = SharePalette.Primary,
                        trackColor = SharePalette.SurfaceSoft
                    )
                } else {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        LinearProgressIndicator(
                            progress = progress.coerceIn(0f, 1f),
                            modifier = Modifier.weight(1f).height(5.dp).clip(CircleShape),
                            color = SharePalette.Primary,
                            trackColor = SharePalette.SurfaceSoft
                        )
                        Spacer(Modifier.size(9.dp))
                        Text(
                            (progress.coerceIn(0f, 1f) * 100).toInt().toString() + "٪",
                            color = SharePalette.Muted,
                            style = MaterialTheme.typography.labelSmall
                        )
                    }
                }
            }
            ActionButton(
                modifier = Modifier.fillMaxWidth(),
                label = if (hasDownloadedUpdate) "نصب" else if (busy) "در حال بررسی…" else if (retryAvailable) "تلاش دوباره" else "بررسی",
                icon = if (hasDownloadedUpdate) Icons.Rounded.CheckCircle else Icons.Rounded.Refresh,
                accent = if (hasDownloadedUpdate) SharePalette.Mint else SharePalette.Primary,
                enabled = !busy,
                onClick = if (hasDownloadedUpdate) onInstall else onCheck
            )
        }
    }
}

@androidx.compose.runtime.Composable
private fun Text(
    text: String,
    modifier: Modifier = Modifier,
    color: Color = Color.Unspecified,
    fontSize: TextUnit = TextUnit.Unspecified,
    fontStyle: FontStyle? = null,
    fontWeight: FontWeight? = null,
    fontFamily: FontFamily? = null,
    letterSpacing: TextUnit = TextUnit.Unspecified,
    textDecoration: TextDecoration? = null,
    textAlign: TextAlign? = null,
    lineHeight: TextUnit = TextUnit.Unspecified,
    overflow: TextOverflow = TextOverflow.Clip,
    softWrap: Boolean = true,
    maxLines: Int = Int.MAX_VALUE,
    minLines: Int = 1,
    onTextLayout: (TextLayoutResult) -> Unit = {},
    style: TextStyle = LocalTextStyle.current
) {
    MaterialText(
        text = AppLanguage.text(text),
        modifier = modifier,
        color = color,
        fontSize = fontSize,
        fontStyle = fontStyle,
        fontWeight = fontWeight,
        fontFamily = fontFamily,
        letterSpacing = letterSpacing,
        textDecoration = textDecoration,
        textAlign = textAlign,
        lineHeight = lineHeight,
        overflow = overflow,
        softWrap = softWrap,
        maxLines = maxLines,
        minLines = minLines,
        onTextLayout = onTextLayout,
        style = style
    )
}
