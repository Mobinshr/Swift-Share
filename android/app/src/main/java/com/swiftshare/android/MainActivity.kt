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
import androidx.compose.material.icons.rounded.Bluetooth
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
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothServerSocket
import android.bluetooth.BluetoothSocket
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.ClipboardManager
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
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
import java.io.FilterInputStream
import java.io.FilterOutputStream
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
import java.util.UUID
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicLong
import kotlin.coroutines.resume
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter

private val SERVICE_UUID: UUID = UUID.fromString("A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122")
private const val MINIMUM_FREE_SPACE = 16L * 1024L * 1024L
private const val TRANSFER_IDLE_TIMEOUT_MS = 120_000L
private const val BLUETOOTH_CONNECT_TIMEOUT_MS = 20_000L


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

private data class PairedDevice(val device: BluetoothDevice, val name: String, val address: String) {
    val isPaired: Boolean
        get() = device.bondState == BluetoothDevice.BOND_BONDED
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
    // Devices discovered in the current Bluetooth inquiry. Unpaired entries are visible but cannot send.
    private val nearbyDevices = mutableStateListOf<PairedDevice>()
    // Bonded devices not seen during the current inquiry remain selectable in this separate list.
    private val pairedDevices = mutableStateListOf<PairedDevice>()
    private var bluetoothDiscoveryReceiver: BroadcastReceiver? = null
    private var bluetoothDiscoveryReceiverRegistered = false
    private var bluetoothDiscoveryTimeoutJob: Job? = null
    private val wifiPeers = mutableStateListOf<WifiPeer>()
    private var selectedWifiHost by mutableStateOf("")
    private var wifiStatus by mutableStateOf("هم‌اکنون دستگاهی جست‌وجو نشده است.")
    private var groupInvitation by mutableStateOf("")
    private var showGroupInvitationDialog by mutableStateOf(false)
    private var groupInviteSecret: ByteArray? = null
    private var wifiReceiving by mutableStateOf(false)
    private var showQrScanner by mutableStateOf(false)
    private var pendingWifiSend = false
    private var pendingWifiUris: List<Uri> = emptyList()
    private var preferredTransport by mutableStateOf("wifi")
    private var language by mutableStateOf("fa")
    private var showPermissionsIntro by mutableStateOf(false)
    private var dontShowPermissionsIntro by mutableStateOf(false)
    private var appServicesStarted = false
    private var showSettings by mutableStateOf(false)
    private var selectedAddress by mutableStateOf("")
    private var status by mutableStateOf("در حال آماده‌سازی اتصال مستقیم")
    private var progress by mutableFloatStateOf(0f)
    private var sendInProgress by mutableStateOf(false)
    private var sendJob: Job? = null
    @Volatile private var activePreparedSendFile: File? = null
    private var receiving by mutableStateOf(false)
    private var history by mutableStateOf("هنوز انتقالی انجام نشده است")
    private var incomingDeviceName by mutableStateOf<String?>(null)
    private var incomingVerificationCode by mutableStateOf<String?>(null)
    private var incomingApproval: CompletableDeferred<Boolean>? = null
    private var updateStatus by mutableStateOf("نسخه فعلی: " + BuildConfig.VERSION_NAME)
    private var updateBusy by mutableStateOf(false)
    private var updateRetryAvailable by mutableStateOf(false)
    private var updateProgress by mutableFloatStateOf(0f)
    private var availableUpdate by mutableStateOf<AppUpdate?>(null)
    private var showUpdateDialog by mutableStateOf(false)
    private var updateFeedback by mutableStateOf<String?>(null)
    private var downloadedApk by mutableStateOf<File?>(null)
    private var serverSocket: BluetoothServerSocket? = null
    private var activeReceiveSocket: BluetoothSocket? = null
    private var activeSendSocket: BluetoothSocket? = null
    private var receiveJob: Job? = null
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
    private var wifiLocationRequired by mutableStateOf(false)
    private var groupJoinRequested = false
    private var pendingJoinQrAfterWifiSettings = false
    private var manualHotspotSetupPending = false
    private var groupCreationPending = false
    private var groupManualFallbackAttempted = false
    private var groupManualFallbackActive = false
    private var groupSetupJob: Job? = null

    private val permissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) refreshPairedDevices()
            else status = "برای استفاده از بلوتوث، مجوز اتصال لازم است."
        }
    private val scanPermissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) beginBluetoothDiscovery()
            else status = "برای جست‌وجوی دستگاه‌های اطراف، مجوز اسکن بلوتوث لازم است."
        }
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
            val useWifi = pendingWifiSend
            pendingWifiSend = false
            if (uris.isNotEmpty()) {
                if (useWifi) {
                    if (selectedWifiHost.isBlank()) {
                        pendingWifiUris = uris
                        wifiStatus = "${uris.size} فایل در صف قرار گرفت؛ لپ‌تاپ را به هات‌اسپات گوشی وصل کن و QR ویندوز را اسکن کن. ارسال پس از جفت‌سازی خودکار آغاز می‌شود."
                    } else {
                        sendWifiFiles(uris)
                    }
                } else {
                    sendBluetoothFiles(uris)
                }
            }
        }

    private val bluetoothAdapter: BluetoothAdapter?
        @SuppressLint("MissingPermission")
        get() = getSystemService(BluetoothManager::class.java)?.adapter

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        DiagnosticLogger.initialize(this)
        cleanupInstalledUpdate(this)
        val appPreferences = getSharedPreferences("swift_share_settings", MODE_PRIVATE)
        preferredTransport = "wifi"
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
                            preferredTransport = preferredTransport,
                            language = language,
                            version = BuildConfig.VERSION_NAME,
                            updateStatus = updateStatus,
                            updateBusy = updateBusy,
                            retryAvailable = updateRetryAvailable,
                            updateProgress = updateProgress,
                            hasDownloadedUpdate = downloadedApk?.exists() == true,
                            onPreferredChange = { savePreferredTransport(it) },
                            onLanguageChange = { saveLanguage(it) },
                            onBack = { showSettings = false },
                            onCheckUpdates = { checkForUpdates(showFeedback = true) },
                            onInstallUpdate = { installDownloadedUpdate() }
                        )
                    } else {
                        MainScreen(
                            devices = nearbyDevices,
                            pairedHistory = pairedDevices,
                            selectedAddress = selectedAddress,
                            status = status,
                            progress = progress,
                            sending = sendInProgress,
                            onCancelSend = { cancelSend() },
                            receiving = receiving,
                            history = history,
                            updateAvailable = availableUpdate != null,
                            onOpenUpdates = {
                                if (availableUpdate != null) showUpdateDialog = true
                                else checkForUpdates(showFeedback = true)
                            },
                            incomingDeviceName = incomingDeviceName,
                            incomingVerificationCode = incomingVerificationCode,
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
                            preferredTransport = preferredTransport,
                            onPreferredChange = { savePreferredTransport(it) },
                            onRefresh = { refreshPairedDevices() },
                            onSelect = { selectedAddress = it },
                            onSend = {
                                if (preferredTransport == "wifi") chooseWifiFile() else chooseFile()
                            },
                            onReceive = {
                                if (preferredTransport != "wifi") toggleReceiving()
                            },
                            onSelectWifi = { selectWifiPeer(it) },
                            onScanWifiQr = { requestWifiQrScan() },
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
                if (preferredTransport == "wifi" && !sendInProgress && !showQrScanner) {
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
        DiagnosticLogger.info("App", "Starting device services. Transport=$preferredTransport; API=${Build.VERSION.SDK_INT}")
        startWifiReceiving()
        val hotspotPermission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU)
            Manifest.permission.NEARBY_WIFI_DEVICES else Manifest.permission.ACCESS_FINE_LOCATION
        if (ContextCompat.checkSelfPermission(this, hotspotPermission) == PackageManager.PERMISSION_GRANTED)
            startWifiHotspot()
        else wifiHotspotStatus = "برای ساخت هات‌اسپات، مجوز Wi-Fi یا مکان‌یابی موردنیاز اندروید را تأیید کن."
        discoverWifiPeers()
    }

    private fun withBluetoothPermission(action: () -> Unit) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S &&
            checkSelfPermission(Manifest.permission.BLUETOOTH_CONNECT) != PackageManager.PERMISSION_GRANTED
        ) {
            permissionRequest.launch(Manifest.permission.BLUETOOTH_CONNECT)
        } else action()
    }

    @SuppressLint("MissingPermission")
    private fun refreshPairedDevices() {
        DiagnosticLogger.verbose("Bluetooth", "Refreshing paired device list.")
        withBluetoothPermission {
            val adapter = bluetoothAdapter
            if (adapter == null) {
                status = "این دستگاه از بلوتوث پشتیبانی نمی‌کند."
                return@withBluetoothPermission
            }
            if (!adapter.isEnabled) {
                stopBluetoothDiscovery()
                nearbyDevices.clear()
                pairedDevices.clear()
                selectedAddress = ""
                status = "بلوتوث خاموش است؛ آن را از تنظیمات روشن کنید."
                return@withBluetoothPermission
            }
            lifecycleScope.launch {
                val found = withContext(Dispatchers.IO) {
                    adapter.bondedDevices.map { device ->
                        PairedDevice(
                            device,
                            device.name?.takeIf { it.isNotBlank() } ?: "دستگاه بدون نام",
                            device.address
                        )
                    }.sortedBy { it.name.lowercase() }
                }
                pairedDevices.clear()
                pairedDevices.addAll(found)
                if (found.none { it.address == selectedAddress })
                    selectedAddress = found.firstOrNull()?.address.orEmpty()
                status = if (found.isEmpty())
                    "دستگاه جفت‌شده‌ای پیدا نشد؛ دستگاه‌ها را پس از Pair در فهرست انتخاب کنید."
                else "بلوتوث آماده است · " + found.size + " دستگاه جفت‌شده"
                startBluetoothDiscovery()
            }
        }
    }

    private fun startBluetoothDiscovery() {
        withBluetoothPermission {
            val adapter = bluetoothAdapter
            if (adapter == null || !adapter.isEnabled) {
                status = "ابتدا بلوتوث را از تنظیمات روشن کنید."
                return@withBluetoothPermission
            }

            val scanPermission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                Manifest.permission.BLUETOOTH_SCAN
            } else {
                Manifest.permission.ACCESS_FINE_LOCATION
            }
            if (checkSelfPermission(scanPermission) != PackageManager.PERMISSION_GRANTED) {
                scanPermissionRequest.launch(scanPermission)
                return@withBluetoothPermission
            }

            if (Build.VERSION.SDK_INT <= Build.VERSION_CODES.R &&
                getSystemService(LocationManager::class.java)?.isLocationEnabled != true
            ) {
                status = "برای اسکن بلوتوث در Android 10 و 11، سرویس مکان‌یابی گوشی را نیز روشن کنید."
                return@withBluetoothPermission
            }

            beginBluetoothDiscovery()
        }
    }

    @SuppressLint("MissingPermission")
    private fun beginBluetoothDiscovery() {
        val adapter = bluetoothAdapter ?: return
        if (!adapter.isEnabled) {
            status = "ابتدا بلوتوث را از تنظیمات روشن کنید."
            return
        }

        stopBluetoothDiscovery()
        nearbyDevices.clear()
        status = "در حال جست‌وجوی دستگاه‌های بلوتوث حاضر در اطراف…"

        val filter = IntentFilter().apply {
            addAction(BluetoothDevice.ACTION_FOUND)
            addAction(BluetoothAdapter.ACTION_DISCOVERY_FINISHED)
        }
        val receiver = object : BroadcastReceiver() {
            @SuppressLint("MissingPermission")
            override fun onReceive(context: Context?, intent: Intent?) {
                val receivedIntent = intent ?: return
                when (receivedIntent.action) {
                    BluetoothDevice.ACTION_FOUND -> {
                        val device = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                            receivedIntent.getParcelableExtra(
                                BluetoothDevice.EXTRA_DEVICE,
                                BluetoothDevice::class.java
                            )
                        } else {
                            @Suppress("DEPRECATION")
                            receivedIntent.getParcelableExtra(BluetoothDevice.EXTRA_DEVICE) as? BluetoothDevice
                        } ?: return

                        val found = PairedDevice(
                            device,
                            device.name?.takeIf { it.isNotBlank() } ?: "دستگاه بدون نام",
                            device.address
                        )
                        nearbyDevices.removeAll { it.address == found.address }
                        nearbyDevices.add(found)
                        if (found.isPaired) {
                            pairedDevices.removeAll { it.address == found.address }
                            if (selectedAddress.isBlank()) selectedAddress = found.address
                        }
                    }
                    BluetoothAdapter.ACTION_DISCOVERY_FINISHED -> finishBluetoothDiscovery()
                }
            }
        }

        bluetoothDiscoveryReceiver = receiver
        ContextCompat.registerReceiver(
            this,
            receiver,
            filter,
            ContextCompat.RECEIVER_EXPORTED
        )
        bluetoothDiscoveryReceiverRegistered = true

        if (!adapter.startDiscovery()) {
            finishBluetoothDiscovery()
            status = "شروع اسکن بلوتوث ناموفق بود؛ مجوزها و وضعیت آداپتور را بررسی کنید."
            return
        }

        bluetoothDiscoveryTimeoutJob = lifecycleScope.launch {
            delay(15_000L)
            if (adapter.isDiscovering) adapter.cancelDiscovery()
            finishBluetoothDiscovery()
        }
    }

    private fun finishBluetoothDiscovery() {
        bluetoothDiscoveryTimeoutJob?.cancel()
        bluetoothDiscoveryTimeoutJob = null
        unregisterBluetoothDiscoveryReceiver()
        val nearbyCount = nearbyDevices.size
        status = when {
            nearbyCount > 0 ->
                "جست‌وجو تمام شد · " + nearbyCount + " دستگاه نزدیک پیدا شد؛ برای ارسال، دستگاه باید Pair شده باشد."
            pairedDevices.isNotEmpty() ->
                "دستگاه نزدیک تازه‌ای پیدا نشد؛ دستگاه‌های Pair‌شده در فهرست جداگانه هستند."
            else -> "دستگاه بلوتوثی پیدا نشد؛ بلوتوث و حالت قابل‌شناسایی دستگاه مقصد را روشن کنید."
        }
    }

    @SuppressLint("MissingPermission")
    private fun stopBluetoothDiscovery() {
        bluetoothDiscoveryTimeoutJob?.cancel()
        bluetoothDiscoveryTimeoutJob = null
        unregisterBluetoothDiscoveryReceiver()
        try {
            val canScan = Build.VERSION.SDK_INT < Build.VERSION_CODES.S ||
                checkSelfPermission(Manifest.permission.BLUETOOTH_SCAN) == PackageManager.PERMISSION_GRANTED
            val adapter = bluetoothAdapter
            if (canScan && adapter?.isDiscovering == true) adapter.cancelDiscovery()
        } catch (_: Exception) { }
    }

    private fun unregisterBluetoothDiscoveryReceiver() {
        val receiver = bluetoothDiscoveryReceiver
        if (receiver != null && bluetoothDiscoveryReceiverRegistered) {
            try { unregisterReceiver(receiver) } catch (_: Exception) { }
        }
        bluetoothDiscoveryReceiver = null
        bluetoothDiscoveryReceiverRegistered = false
    }

    private fun chooseFile() {
        if (selectedAddress.isBlank()) {
            status = "ابتدا یک دستگاه جفت‌شده را انتخاب کنید."
            return
        }
        pendingWifiSend = false
        filePicker.launch(arrayOf("*/*"))
    }

    private fun chooseWifiFile() {
        pendingWifiSend = true
        filePicker.launch(arrayOf("*/*"))
    }

    private fun createWifiGroup() {
        groupJoinRequested = false
        pendingJoinQrAfterWifiSettings = false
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

    private fun findLocalWifiIpv4Address(): String? {
        return try {
            val interfaces = java.net.NetworkInterface.getNetworkInterfaces() ?: return null
            val addresses = mutableListOf<Pair<Int, String>>()
            while (interfaces.hasMoreElements()) {
                val network = interfaces.nextElement()
                if (!network.isUp || network.isLoopback || network.isVirtual) continue
                val preferredInterface = network.name.contains("wlan", ignoreCase = true) ||
                    network.name.contains("ap", ignoreCase = true)
                val entries = network.inetAddresses
                while (entries.hasMoreElements()) {
                    val address = entries.nextElement()
                    if (address !is java.net.Inet4Address || address.isLoopbackAddress ||
                        address.isLinkLocalAddress || address.isMulticastAddress) continue
                    val host = address.hostAddress ?: continue
                    val score = when {
                        host == "192.168.49.1" -> 100
                        host.startsWith("192.168.") && preferredInterface -> 90
                        host.startsWith("192.168.") -> 80
                        preferredInterface -> 50
                        else -> 10
                    }
                    addresses += score to host
                }
            }
            addresses.maxByOrNull { it.first }?.second
        } catch (_: Exception) {
            null
        }
    }

    private fun copyGroupInvitation() {
        if (groupInvitation.isBlank()) return
        val clipboard = getSystemService(CLIPBOARD_SERVICE) as ClipboardManager
        clipboard.setPrimaryClip(ClipData.newPlainText("Swift Share group invitation", groupInvitation))
        wifiStatus = "کد دعوت گروه کپی شد؛ آن را در ویندوز در بخش «پیوستن به گروه» وارد کنید."
    }

    private fun prepareToJoinGroup() {
        groupJoinRequested = true
        try { wifiHotspotReservation?.close() } catch (_: Exception) { }
        wifiHotspotReservation = null
        wifiHotspotStartRequested = false
        wifiHotspotName = ""
        wifiHotspotPassword = ""
        wifiHotspotStatus = "هات‌اسپات محلی خاموش شد؛ اکنون به شبکهٔ Wi-Fi میزبان گروه متصل شوید."
        wifiStatus = "برای پیوستن، ابتدا به هات‌اسپات یا شبکهٔ Wi-Fi دستگاه میزبان متصل شوید. پس از بازگشت، اسکن QR باز می‌شود."
        pendingJoinQrAfterWifiSettings = true
        try {
            startActivity(Intent(Settings.ACTION_WIFI_SETTINGS))
        } catch (_: Exception) {
            pendingJoinQrAfterWifiSettings = false
            requestWifiQrScan()
        }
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
                val existingPeer = withContext(Dispatchers.IO) {
                    WifiPairingStore.find(this@MainActivity, peer.deviceId)
                }
                val pairingKey = existingPeer?.pairingSecret ?: peer.pairingSecret
                    ?: throw SecurityException("کلید جفت‌سازی موجود نیست.")
                val pairedPeer = peer.copy(pairingSecret = pairingKey)
                val localId = WifiPairingStore.localDeviceId(this@MainActivity)
                val localName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                withContext(Dispatchers.IO) {
                    Socket().use { socket ->
                        socket.connect(InetSocketAddress(peer.host, peer.port), 12_000)
                        socket.soTimeout = 20_000
                        WifiTransport.writePeerIdentity(socket.getOutputStream(), localId, localName)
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

    private fun savePreferredTransport(value: String) {
        preferredTransport = if (value == "bluetooth") "bluetooth" else "wifi"
        getSharedPreferences("swift_share_settings", MODE_PRIVATE)
            .edit().putString("preferred_transport", preferredTransport).apply()
        if (preferredTransport == "wifi") {
            startWifiReceiving()
            startWifiHotspot()
            discoverWifiPeers()
        } else {
            stopWifiReceiving()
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
                    if (preferredTransport != "wifi" || isFinishing || isDestroyed || groupJoinRequested) {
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
                if (!silent) DiagnosticLogger.info("Wi-Fi", "Discovery completed. PeerCount=${paired.size}")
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

    private suspend fun confirmWifiPeer(targetName: String, code: String): Boolean =
        withContext(Dispatchers.Main) {
            suspendCancellableCoroutine { continuation ->
                val dialog = android.app.AlertDialog.Builder(this@MainActivity)
                    .setTitle("تأیید اتصال امن")
                    .setMessage(
                        "برای ارسال به " + targetName + "، کد زیر را با کدی که روی دستگاه دریافت‌کننده نمایش داده شده مقایسه کنید. فقط در صورت یکسان بودن دقیق کد ادامه دهید.\n\nکد امنیتی: " + code
                    )
                    .setPositiveButton("کد یکسان است؛ ادامه بده") { _, _ ->
                        if (continuation.isActive) continuation.resume(true)
                    }
                    .setNegativeButton("لغو ارسال") { _, _ ->
                        if (continuation.isActive) continuation.resume(false)
                    }
                    .setOnCancelListener {
                        if (continuation.isActive) continuation.resume(false)
                    }
                    .create()
                continuation.invokeOnCancellation {
                    runOnUiThread { dialog.dismiss() }
                }
                dialog.show()
            }
        }

    private fun cancelSend() {
        val job = sendJob ?: return
        if (!sendInProgress || !job.isActive) return
        job.cancel()
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }
        try { activeSendSocket?.close() } catch (_: Exception) { }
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
                        val pairingSecret = trustedPeer?.pairingSecret ?: inviteSecret
                            ?: throw SecurityException("این دستگاه هنوز عضو گروه نیست؛ ابتدا کد دعوت فعال را وارد کنید.")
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
                        incomingVerificationCode = null
                        val approval = CompletableDeferred<Boolean>()
                        incomingApproval = approval
                        val approved = try {
                            withTimeoutOrNull(60_000L) { approval.await() } ?: false
                        } finally {
                            incomingApproval = null
                            incomingDeviceName = null
                            incomingVerificationCode = null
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
                        DiagnosticLogger.error("Wi-Fi", "Incoming Wi-Fi session or file transfer failed.", error)
                        if (wifiReceiving) {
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
                DiagnosticLogger.error("Wi-Fi", "Wi-Fi receiver loop failed.", error)
                if (wifiReceiving) wifiStatus = "شروع یا ادامه دریافت Wi-Fi ناموفق بود: ${error.message ?: "خطای شبکه"}"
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
    private fun sendBluetoothFiles(uris: List<Uri>) {
        DiagnosticLogger.info("Bluetooth", "Outgoing transfer queue started. FileCount=${uris.size}")
        if (sendInProgress || uris.isEmpty()) return
        val target = pairedDevices.firstOrNull { it.address == selectedAddress } ?: return
        sendJob = lifecycleScope.launch {
            sendInProgress = true
            var completed = 0
            try {
                for ((index, uri) in uris.withIndex()) {
                    currentCoroutineContext().ensureActive()
                    status = "در حال ارسال فایل ${index + 1} از ${uris.size} به ${target.name}…"
                    if (!sendBluetoothFileOnce(uri, target, index + 1, uris.size)) return@launch
                    completed++
                }
                if (completed > 1) {
                    status = "${completed} فایل از طریق Bluetooth ارسال و در مقصد تأیید شد."
                    history = "ارسال به ${target.name}: ${completed} فایل"
                    DiagnosticLogger.info("Bluetooth", "Outgoing transfer queue completed. FileCount=$completed")
                }
            } catch (cancelled: CancellationException) {
                status = "ارسال لغو شد؛ ممکن است فایل جاری درست پیش از لغو در مقصد کامل شده باشد."
                throw cancelled
            } finally {
                activePreparedSendFile?.delete()
                activePreparedSendFile = null
                sendInProgress = false
                sendJob = null
            }
        }
    }

    @SuppressLint("MissingPermission")
    private suspend fun sendBluetoothFileOnce(
        uri: Uri,
        target: PairedDevice,
        queueIndex: Int,
        queueSize: Int
    ): Boolean {
        progress = 0f
        status = "آماده‌سازی فایل ${queueIndex} از ${queueSize} برای ارسال امن…"
        var prepared: PreparedTransferFile? = null
        var socket: BluetoothSocket? = null
        try {
            val preparedFile = withContext(Dispatchers.IO) { prepareTransferFile(uri) }
            prepared = preparedFile
            status = "در حال اتصال امن به ${target.name}…"
            val connectedSocket = target.device.createRfcommSocketToServiceRecord(SERVICE_UUID)
            socket = connectedSocket
            activeSendSocket = connectedSocket
            connectBluetoothWithTimeout(connectedSocket)
            withBluetoothIdleTimeout(connectedSocket) { trackedInput, trackedOutput ->
                withContext(Dispatchers.IO) {
                    val output = DataOutputStream(BufferedOutputStream(trackedOutput))
                    TransferProtocol.writeHeader(output, preparedFile.name, preparedFile.size, preparedFile.sha256)

                    val secondDigest = MessageDigest.getInstance("SHA-256")
                    FileInputStream(preparedFile.file).use { input ->
                        val buffer = ByteArray(64 * 1024)
                        var sent = 0L
                        val progressLimiter = ProgressUpdateLimiter()
                        while (true) {
                            currentCoroutineContext().ensureActive()
                            val count = input.read(buffer)
                            if (count < 0) break
                            output.write(buffer, 0, count)
                            secondDigest.update(buffer, 0, count)
                            sent += count
                            val value = if (preparedFile.size == 0L) 1f
                                else (sent.toDouble() / preparedFile.size).toFloat().coerceIn(0f, 1f)
                            if (progressLimiter.shouldUpdate(
                                    SystemClock.elapsedRealtime(),
                                    force = sent == preparedFile.size
                                )
                            ) {
                                withContext(Dispatchers.Main) { progress = value }
                            }
                        }
                        check(sent == preparedFile.size) { "اندازه فایل در زمان ارسال تغییر کرد." }
                    }
                    check(MessageDigest.isEqual(preparedFile.sha256, secondDigest.digest())) {
                        "فایل موقت هنگام ارسال تغییر کرده است."
                    }
                    output.flush()
                    val acknowledgement = DataInputStream(BufferedInputStream(trackedInput)).readUnsignedByte()
                    check(acknowledgement == TransferProtocol.ACK_OK) {
                        "دستگاه مقصد صحت فایل را تأیید نکرد."
                    }
                }
            }
            progress = 1f
            status = "فایل ${queueIndex} از ${queueSize} ارسال شد و صحت آن در مقصد تأیید شد."
            history = "ارسال ${preparedFile.name} به ${target.name}"
            return true
        } catch (error: CancellationException) {
            throw error
        } catch (error: Exception) {
            currentCoroutineContext().ensureActive()
            status = "ارسال فایل ${queueIndex} ناموفق بود: ${error.message ?: "خطای بلوتوث"}"
            return false
        } finally {
            try { socket?.close() } catch (_: Exception) { }
            if (activeSendSocket === socket) activeSendSocket = null
            prepared?.file?.delete()
            if (activePreparedSendFile === prepared?.file) activePreparedSendFile = null
        }
    }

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
    private fun toggleReceiving() {
        if (receiving) stopReceiving() else withBluetoothPermission { startReceiving() }
    }

    @SuppressLint("MissingPermission")
    private fun startReceiving() {
        DiagnosticLogger.info("Bluetooth", "Starting Bluetooth receive listener.")
        val adapter = bluetoothAdapter
        if (adapter == null || !adapter.isEnabled) {
            status = "ابتدا بلوتوث را از تنظیمات روشن کنید."
            return
        }
        receiving = true
        progress = 0f
        status = "در انتظار اتصال دستگاه جفت‌شده…"
        receiveJob = lifecycleScope.launch {
            var server: BluetoothServerSocket? = null
            try {
                val listeningServer = withContext(Dispatchers.IO) {
                    adapter.listenUsingRfcommWithServiceRecord("Swift Share", SERVICE_UUID)
                }
                server = listeningServer
                serverSocket = listeningServer
                while (isActive) {
                    val socket = withContext(Dispatchers.IO) { listeningServer.accept() }
                    activeReceiveSocket = socket
                    try {
                        val remote = socket.remoteDevice
                        if (remote.bondState != BluetoothDevice.BOND_BONDED) {
                            status = "اتصال دستگاه جفت‌نشده رد شد."
                            continue
                        }

                        if (incomingApproval != null) {
                            status = "یک درخواست دیگر در حال بررسی است؛ اتصال جدید رد شد."
                            continue
                        }
                        incomingDeviceName = remote.name?.takeIf { it.isNotBlank() } ?: "دستگاه جفت‌شده"
                        val approval = CompletableDeferred<Boolean>()
                        incomingApproval = approval
                        val approved = try {
                            withTimeoutOrNull(60_000L) { approval.await() } ?: false
                        } finally {
                            incomingApproval = null
                            incomingDeviceName = null
                        }

                        if (!approved) {
                            status = "درخواست دریافت رد شد."
                            continue
                        }
                        status = "در حال دریافت و بررسی صحت فایل…"
                        withBluetoothIdleTimeout(socket) { input, output ->
                            withContext(Dispatchers.IO) { receiveOneFile(input, output) }
                        }
                    } finally {
                        activeReceiveSocket = null
                        try { socket.close() } catch (_: Exception) { }
                    }
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                DiagnosticLogger.error("Bluetooth", "Bluetooth receive session failed.", error)
                if (receiving) status = "دریافت متوقف شد: " + (error.message ?: "خطای بلوتوث")
            } finally {
                try { server?.close() } catch (_: Exception) { }
                serverSocket = null
                activeReceiveSocket = null
                incomingApproval = null
                incomingDeviceName = null
                receiving = false
            }
        }
    }

    private suspend fun connectBluetoothWithTimeout(socket: BluetoothSocket) {
        val timedOut = AtomicBoolean(false)
        val watchdog = lifecycleScope.launch(Dispatchers.IO) {
            delay(BLUETOOTH_CONNECT_TIMEOUT_MS)
            if (!socket.isConnected) {
                timedOut.set(true)
                try { socket.close() } catch (_: Exception) { }
            }
        }
        try {
            withContext(Dispatchers.IO) { socket.connect() }
        } finally {
            watchdog.cancel()
        }
        if (timedOut.get()) throw SocketTimeoutException("اتصال بلوتوث در ۲۰ ثانیه برقرار نشد.")
    }

    private suspend fun <T> withBluetoothIdleTimeout(
        socket: BluetoothSocket,
        operation: suspend (InputStream, OutputStream) -> T
    ): T = coroutineScope {
        val lastActivity = AtomicLong(SystemClock.elapsedRealtime())
        fun touch() { lastActivity.set(SystemClock.elapsedRealtime()) }

        val input = object : FilterInputStream(socket.inputStream) {
            override fun read(): Int {
                val value = super.read()
                if (value >= 0) touch()
                return value
            }

            override fun read(buffer: ByteArray, offset: Int, length: Int): Int {
                val count = super.read(buffer, offset, length)
                if (count > 0) touch()
                return count
            }
        }
        val output = object : FilterOutputStream(socket.outputStream) {
            override fun write(value: Int) {
                out.write(value)
                touch()
            }

            override fun write(buffer: ByteArray, offset: Int, length: Int) {
                out.write(buffer, offset, length)
                if (length > 0) touch()
            }

            override fun flush() {
                out.flush()
                touch()
            }
        }

        val watchdog = launch(Dispatchers.IO) {
            while (isActive) {
                delay(1_000L)
                if (SystemClock.elapsedRealtime() - lastActivity.get() >= TRANSFER_IDLE_TIMEOUT_MS) {
                    try { socket.close() } catch (_: Exception) { }
                    break
                }
            }
        }
        try {
            operation(input, output)
        } finally {
            watchdog.cancel()
        }
    }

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

    private fun stopReceiving() {
        receiving = false
        incomingApproval?.complete(false)
        try { activeReceiveSocket?.close() } catch (_: Exception) { }
        activeReceiveSocket = null
        try { serverSocket?.close() } catch (_: Exception) { }
        serverSocket = null
        receiveJob?.cancel()
        receiveJob = null
        incomingDeviceName = null
        status = "دریافت متوقف شد."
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

    override fun onResume() {
        super.onResume()
        if (manualHotspotSetupPending) {
            manualHotspotSetupPending = false
            resumeManualHotspotGroupSetup()
            return
        }
        if (pendingJoinQrAfterWifiSettings) {
            pendingJoinQrAfterWifiSettings = false
            requestWifiQrScan()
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
        } else if (preferredTransport == "wifi" && !groupJoinRequested &&
            wifiLocationRequired && isWifiLocationModeEnabled()) {
            wifiLocationRequired = false
            startWifiHotspot()
        }
    }

    override fun onDestroy() {
        sendJob?.cancel()
        try { activeWifiSocket?.close() } catch (_: Exception) { }
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }
        try { activeSendSocket?.close() } catch (_: Exception) { }
        activePreparedSendFile?.delete()
        activePreparedSendFile = null
        stopBluetoothDiscovery()
        stopReceiving()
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
    devices: List<PairedDevice>,
    pairedHistory: List<PairedDevice>,
    selectedAddress: String,
    status: String,
    progress: Float,
    sending: Boolean,
    onCancelSend: () -> Unit,
    receiving: Boolean,
    history: String,
    updateAvailable: Boolean,
    onOpenUpdates: () -> Unit,
    incomingDeviceName: String?,
    incomingVerificationCode: String?,
    onRefresh: () -> Unit,
    onSelect: (String) -> Unit,
    onSend: () -> Unit,
    onReceive: () -> Unit,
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
    preferredTransport: String,
    onPreferredChange: (String) -> Unit,
    onSelectWifi: (String) -> Unit,
    onScanWifiQr: () -> Unit,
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
                        ConnectionCard(true, wifiReceiving, wifiStatus, progress, sending, onCancelSend)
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
                    if (incomingVerificationCode != null) {
                        Text(
                            "کد امنیتی: " + incomingVerificationCode,
                            color = SharePalette.Primary,
                            style = MaterialTheme.typography.titleMedium,
                            fontWeight = FontWeight.Bold
                        )
                        Text(
                            "کد باید با دستگاه فرستنده یکسان باشد.",
                            color = SharePalette.Muted,
                            style = MaterialTheme.typography.bodySmall
                        )
                    } else {
                        Text("درخواست ارسال فایل دارد.", color = SharePalette.Muted)
                    }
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
    wifiMode: Boolean,
    receiving: Boolean,
    status: String,
    progress: Float,
    sending: Boolean,
    onCancelSend: () -> Unit
) {
    val accent = if (wifiMode) SharePalette.Primary else SharePalette.Mint
    val animatedProgress by animateFloatAsState(targetValue = progress.coerceIn(0f, 1f), animationSpec = tween(220, easing = FastOutSlowInEasing), label = "transfer-progress")
    Card(
        modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(260, easing = FastOutSlowInEasing)),
        shape = RoundedCornerShape(22.dp),
        colors = CardDefaults.cardColors(
            containerColor = if (wifiMode) Color(0xFF173450) else Color(0xFF173A3D)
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
                        if (sending) "در حال ارسال" else if (receiving && !wifiMode) "دریافت فعال" else if (receiving) "اتصال فعال" else "آماده برای انتقال",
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
                            if (wifiMode) Icons.Rounded.Wifi else Icons.Rounded.Bluetooth,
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
                    if (sending) "ارسال فعال" else if (receiving && wifiMode) "اتصال فعال" else if (receiving) "دریافت روشن" else "آماده",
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
private fun TransportTabs(selected: String, onSelected: (String) -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth()
            .background(SharePalette.Surface, RoundedCornerShape(18.dp))
            .padding(5.dp),
        horizontalArrangement = Arrangement.spacedBy(5.dp)
    ) {
        TransportTab(
            modifier = Modifier.weight(1f),
            title = "Wi-Fi",
            icon = Icons.Rounded.Wifi,
            selected = selected == "wifi",
            accent = SharePalette.Primary,
            onClick = { onSelected("wifi") }
        )
        TransportTab(
            modifier = Modifier.weight(1f),
            title = "Bluetooth",
            icon = Icons.Rounded.Bluetooth,
            selected = selected == "bluetooth",
            accent = SharePalette.Mint,
            onClick = { onSelected("bluetooth") }
        )
    }
}

@androidx.compose.runtime.Composable
private fun TransportTab(
    modifier: Modifier,
    title: String,
    icon: ImageVector,
    selected: Boolean,
    accent: Color,
    onClick: () -> Unit
) {
    Surface(
        modifier = modifier.clip(RoundedCornerShape(14.dp)).clickable(onClick = onClick),
        shape = RoundedCornerShape(14.dp),
        color = if (selected) accent.copy(alpha = 0.15f) else Color.Transparent,
        border = if (selected) BorderStroke(1.dp, accent.copy(alpha = 0.45f)) else null
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().height(48.dp).padding(horizontal = 10.dp),
            horizontalArrangement = Arrangement.Center,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Icon(
                icon,
                contentDescription = null,
                tint = if (selected) accent else SharePalette.Muted,
                modifier = Modifier.size(19.dp)
            )
            Spacer(Modifier.size(7.dp))
            Text(
                title,
                color = if (selected) SharePalette.Text else SharePalette.Muted,
                style = MaterialTheme.typography.labelLarge
            )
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
    preferredTransport: String,
    language: String,
    version: String,
    updateStatus: String,
    updateBusy: Boolean,
    retryAvailable: Boolean,
    updateProgress: Float,
    hasDownloadedUpdate: Boolean,
    onPreferredChange: (String) -> Unit,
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
