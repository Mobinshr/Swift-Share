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
import androidx.compose.runtime.SideEffect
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
import android.view.WindowManager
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
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.delay
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.io.InputStream
import java.io.OutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketException
import java.net.SocketTimeoutException
import java.util.concurrent.ConcurrentHashMap
import java.security.MessageDigest
import kotlin.coroutines.resume
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter

private const val PRE_AUTH_SOCKET_TIMEOUT_MS = 30_000
private const val TRANSFER_IDLE_TIMEOUT_MS = 120_000L


internal object SharePalette {
    val Background = Color(0xFF080F1D)
    val Surface = Color(0xFF101B2B)
    val SurfaceRaised = Color(0xFF1B2D42)
    val SurfaceSoft = Color(0xFF263B52)
    val Primary = Color(0xFF88D8FF)
    val PrimaryDeep = Color(0xFF24516A)
    val Mint = Color(0xFF74E5C2)
    val Text = Color(0xFFF3F7FC)
    val Muted = Color(0xFFA8B8CC)
}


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

private fun restorePendingUpdate(context: Context): File? {
    val preferences = context.getSharedPreferences(UPDATE_PREFS, Context.MODE_PRIVATE)
    val pendingVersion = preferences.getString(PENDING_UPDATE_VERSION, null)
    val apk = File(context.cacheDir, UPDATE_APK_FILE)
    if (pendingVersion.isNullOrBlank()) {
        apk.delete()
        return null
    }
    if (pendingVersion == BuildConfig.VERSION_NAME ||
        !isNewerVersion(pendingVersion, BuildConfig.VERSION_NAME) ||
        !apk.isFile || apk.length() <= 0L
    ) {
        apk.delete()
        preferences.edit().remove(PENDING_UPDATE_VERSION).apply()
        return null
    }
    return apk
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
    private var showGroupJoinProgressDialog by mutableStateOf(false)
    private var disconnectNoticeVisible by mutableStateOf(false)
    private var disconnectNoticeText by mutableStateOf("اتصال قطع شد")
    private var disconnectNoticeJob: Job? = null
    private var activeWifiPairingSocket: Socket? = null
    private val pendingWifiUris = PendingTransferQueue<Uri>()
    private val receivedShareItems = mutableStateListOf<ReceivedShareItem>()
    private val fileTransferEngine by lazy(LazyThreadSafetyMode.NONE) {
        WifiFileTransferEngine(applicationContext) { value -> progress = value }
    }
    private var language by mutableStateOf("fa")
    private var uiAnimationsEnabled by mutableStateOf(true)
    private var hapticFeedbackEnabled by mutableStateOf(false)
    private var keepScreenOnDuringTransfer by mutableStateOf(false)
    private var snowEffectEnabled by mutableStateOf(false)
    private var autoCheckUpdatesEnabled by mutableStateOf(true)
    private var autoDeviceDiscoveryEnabled by mutableStateOf(true)
    private var showTransferDetails by mutableStateOf(true)
    private var autoOpenReceivedFiles by mutableStateOf(false)
    private var snowfallIntensity by mutableStateOf("normal")
    private var showPermissionsIntro by mutableStateOf(false)
    private var dontShowPermissionsIntro by mutableStateOf(false)
    private var appServicesStarted = false
    private var showSettings by mutableStateOf(false)
    private var showChat by mutableStateOf(false)
    private var hasUnreadChatMessages by mutableStateOf(false)
    private var chatSending by mutableStateOf(false)
    private var chatStatus by mutableStateOf("آمادهٔ گفت‌وگو")
    private val chatMessages = mutableStateListOf<ChatMessage>()
    private var status by mutableStateOf("در حال آماده‌سازی اتصال مستقیم")
    private var progress by mutableFloatStateOf(0f)
    private var outgoingProgress by mutableFloatStateOf(0f)
    private var transferStartedAtElapsedMs by mutableStateOf(0L)
    private var transferFileName by mutableStateOf("")
    private var transferQueueIndex by mutableStateOf(0)
    private var transferQueueSize by mutableStateOf(0)
    private var sendInProgress by mutableStateOf(false)
    private var incomingFileTransferActive by mutableStateOf(false)
    private var sendJob: Job? = null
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
    private val activeWifiSockets = ConcurrentHashMap.newKeySet<Socket>()
    private val incomingTransferMutex = Mutex()
    private var lastInboundPeerAtMillis: Long? = null
    private var lastReceiverMonitorState = ""
    private var wifiReceiveJob: Job? = null
    private var activeWifiBindAddress: String? = null
    private var wifiNetworkMonitorJob: Job? = null
    private var wifiMonitoringRequested = false
    private var wifiMulticastLock: WifiManager.MulticastLock? = null
    private var wifiHotspotReservation: WifiManager.LocalOnlyHotspotReservation? = null
    private var wifiHotspotStartRequested = false
    private var wifiHotspotName by mutableStateOf("")
    private var wifiHotspotPassword by mutableStateOf("")
    private var wifiHotspotStatus by mutableStateOf("در حال آماده‌سازی نقطه اتصال گوشی…")
    private var wifiLocationRequired by mutableStateOf(false)
    private var groupJoinRequested = false
    private var manualHotspotSetupPending = false
    private var groupCreationPending = false
    private var groupManualFallbackAttempted = false
    private var groupManualFallbackActive = false
    private var groupSetupJob: Job? = null

    private val qrPermissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted && groupJoinRequested) {
                showGroupJoinProgressDialog = false
                showQrScanner = true
            } else if (!granted) {
                wifiStatus = "برای اسکن کد QR، مجوز دوربین لازم است. برای بازگشت، لغو اتصال را بزن."
                showGroupJoinProgressDialog = groupJoinRequested
            }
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
        downloadedApk = restorePendingUpdate(this)
        val appPreferences = getSharedPreferences("swift_share_settings", MODE_PRIVATE)
        language = appPreferences.getString("language", "fa") ?: "fa"
        uiAnimationsEnabled = appPreferences.getBoolean(PREF_UI_ANIMATIONS, true)
        hapticFeedbackEnabled = appPreferences.getBoolean(PREF_UI_HAPTICS, false)
        keepScreenOnDuringTransfer = appPreferences.getBoolean(PREF_KEEP_SCREEN_ON, false)
        snowEffectEnabled = appPreferences.getBoolean("snow_effect_enabled", false)
        autoCheckUpdatesEnabled = appPreferences.getBoolean("auto_check_updates", true)
        autoDeviceDiscoveryEnabled = appPreferences.getBoolean("auto_device_discovery", true)
        showTransferDetails = appPreferences.getBoolean("show_transfer_details", true)
        autoOpenReceivedFiles = appPreferences.getBoolean("auto_open_received_files", false)
        snowfallIntensity = when (appPreferences.getString("snowfall_intensity", "normal")) {
            "low" -> "low"
            "high" -> "high"
            else -> "normal"
        }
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
                SideEffect {
                    if (keepScreenOnDuringTransfer && (sendInProgress || incomingFileTransferActive)) {
                        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
                    } else {
                        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
                    }
                }
                CompositionLocalProvider(
                    LocalUiAnimationsEnabled provides uiAnimationsEnabled,
                    LocalUiHapticFeedbackEnabled provides hapticFeedbackEnabled
                ) {
                Surface(Modifier.fillMaxSize(), color = SharePalette.Background) {
                    if (showSettings) {
                        SettingsScreen(
                            language = language,
                            updateBusy = updateBusy,
                            retryAvailable = updateRetryAvailable,
                            updateProgress = updateProgress,
                            hasDownloadedUpdate = downloadedApk?.exists() == true,
                            uiAnimationsEnabled = uiAnimationsEnabled,
                            hapticFeedbackEnabled = hapticFeedbackEnabled,
                            keepScreenOnDuringTransfer = keepScreenOnDuringTransfer,
                            snowEffectEnabled = snowEffectEnabled,
                            autoCheckUpdatesEnabled = autoCheckUpdatesEnabled,
                            autoDeviceDiscoveryEnabled = autoDeviceDiscoveryEnabled,
                            showTransferDetails = showTransferDetails,
                            autoOpenReceivedFiles = autoOpenReceivedFiles,
                            snowfallIntensity = snowfallIntensity,
                            canManagePairedDevices = !sendInProgress && !incomingFileTransferActive && incomingDeviceName == null,
                            onLanguageChange = { saveLanguage(it) },
                            onBack = { showSettings = false },
                            onCheckUpdates = { checkForUpdates(showFeedback = true) },
                            onInstallUpdate = { installDownloadedUpdate() },
                            onUiAnimationsChange = { saveUiBooleanPreference(PREF_UI_ANIMATIONS, it); uiAnimationsEnabled = it },
                            onHapticFeedbackChange = { saveUiBooleanPreference(PREF_UI_HAPTICS, it); hapticFeedbackEnabled = it },
                            onKeepScreenOnChange = { saveUiBooleanPreference(PREF_KEEP_SCREEN_ON, it); keepScreenOnDuringTransfer = it },
                            onSnowEffectChange = { saveUiBooleanPreference("snow_effect_enabled", it); snowEffectEnabled = it },
                            onAutoCheckUpdatesChange = { saveUiBooleanPreference("auto_check_updates", it); autoCheckUpdatesEnabled = it; if (it) checkForUpdates(showFeedback = false) },
                            onAutoDeviceDiscoveryChange = { saveUiBooleanPreference("auto_device_discovery", it); autoDeviceDiscoveryEnabled = it },
                            onShowTransferDetailsChange = { saveUiBooleanPreference("show_transfer_details", it); showTransferDetails = it },
                            onAutoOpenReceivedFilesChange = { saveUiBooleanPreference("auto_open_received_files", it); autoOpenReceivedFiles = it },
                            onSnowfallIntensityChange = { value -> snowfallIntensity = value; getSharedPreferences("swift_share_settings", MODE_PRIVATE).edit().putString("snowfall_intensity", value).apply() },
                            onDiscoverDevices = {
                                showSettings = false
                                discoverWifiPeers()
                            },
                            onClearPairedDevices = {
                                if (!sendInProgress && !incomingFileTransferActive && incomingDeviceName == null) {
                                    WifiPairingStore.clear(this)
                                    wifiPeers.clear()
                                    selectedWifiHost = ""
                                    wifiStatus = "دستگاه‌های جفت‌شده حذف شدند؛ برای انتقال دوباره باید جفت‌سازی انجام شود."
                                }
                            }
                        )
                    } else if (showChat) {
                        ChatScreen(
                            messages = chatMessages,
                            peerName = wifiPeers.firstOrNull { it.host == selectedWifiHost }?.name
                                ?: wifiPeers.firstOrNull()?.name,
                            connected = wifiPeers.isNotEmpty(),
                            sending = chatSending,
                            status = chatStatus,
                            onBack = { showChat = false },
                            onSendMessage = { sendChatMessage(it) },
                            onAttachFile = { chooseWifiFile() },
                            onOpenFile = { message -> message.receivedItem?.let { openReceivedItem(it) } }
                        )
                    } else {
                        MainScreen(
                            progress = progress,
                            sending = sendInProgress,
                            outgoingProgress = outgoingProgress,
                            transferStartedAtElapsedMs = transferStartedAtElapsedMs,
                            transferFileName = transferFileName,
                            transferQueueIndex = transferQueueIndex,
                            transferQueueSize = transferQueueSize,
                            onCancelSend = { cancelSend() },
                            updateAvailable = availableUpdate != null,
                            onOpenUpdates = {
                                if (availableUpdate != null) showUpdateDialog = true
                                else checkForUpdates(showFeedback = true)
                            },
                            wifiDevices = wifiPeers,
                            selectedWifiHost = selectedWifiHost,
                            wifiStatus = wifiStatus,
                            wifiReceiving = wifiReceiving,
                            wifiHotspotName = wifiHotspotName,
                            wifiHotspotPassword = wifiHotspotPassword,
                            wifiHotspotStatus = wifiHotspotStatus,
                            onManualHotspotSetup = { openManualHotspotSettings() },
                            onSend = { chooseWifiFile() },
                            onSelectWifi = { selectWifiPeer(it) },
                            onOpenSettings = { showSettings = true },
                            onOpenChat = {
                                hasUnreadChatMessages = false
                                chatStatus = if (wifiPeers.isEmpty()) {
                                    "ابتدا گوشی و رایانه را جفت کن."
                                } else {
                                    "گفت‌وگو با " + (wifiPeers.firstOrNull { it.host == selectedWifiHost }?.name
                                        ?: wifiPeers.first().name)
                                }
                                showChat = true
                            },
                            hasUnreadChatMessages = hasUnreadChatMessages,
                            snowEffectEnabled = snowEffectEnabled,
                            snowfallIntensity = snowfallIntensity,
                            showTransferDetails = showTransferDetails,
                            onCreateGroup = { createWifiGroup() },
                            onJoinGroup = { prepareToJoinGroup() },
                            groupInvitation = groupInvitation,
                            showGroupInvitationDialog = showGroupInvitationDialog,
                            onDismissGroupInvitation = { cancelGroupSetup() },
                            onCopyGroupInvitation = { copyGroupInvitation() },
                            showGroupJoinProgressDialog = showGroupJoinProgressDialog,
                            onCancelGroupSetup = { cancelGroupSetup() },
                            onDisconnect = { disconnectSelectedWifiPeer() },
                            canDisconnect = !sendInProgress && !incomingFileTransferActive && incomingDeviceName == null,
                            disconnectNoticeVisible = disconnectNoticeVisible,
                            disconnectNoticeText = disconnectNoticeText,
                            receivedItems = receivedShareItems,
                            onOpenReceivedItem = { openReceivedItem(it) },
                        )
                    }
                    incomingDeviceName?.let { deviceName ->
                        IncomingTransferDialog(
                            deviceName = deviceName,
                            onAccept = { answerIncoming(true) },
                            onReject = { answerIncoming(false) }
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
                            onDismiss = { cancelGroupSetup() }
                        )
                    }
                    updateFeedback?.let { message ->
                        AlertDialog(
                            onDismissRequest = { updateFeedback = null },
                            title = { Text("Swift Share") },
                            text = { Text(message) },
                            confirmButton = {
                                SoftTextButton(onClick = { updateFeedback = null }) { Text("باشه") }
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
        }
        if (!showPermissionsIntro) startAppServices()
        lifecycleScope.launch {
            while (isActive) {
                delay(20_000L)
                if (autoDeviceDiscoveryEnabled && !sendInProgress && !showQrScanner) {
                    discoverWifiPeers(silent = true)
                }
            }
        }
        val lastCheck = appPreferences.getLong("last_update_check", 0L)
        val updateWasAvailable = appPreferences.getBoolean("update_available", false)
        if (autoCheckUpdatesEnabled &&
            (updateWasAvailable || System.currentTimeMillis() - lastCheck >= UPDATE_CHECK_INTERVAL_MS)) {
            checkForUpdates(showFeedback = false)
        }
        lifecycleScope.launch {
            while (isActive) {
                delay(60L * 60L * 1000L)
                val preferences = getSharedPreferences(UPDATE_PREFS, MODE_PRIVATE)
                val checkedAt = preferences.getLong("last_update_check", 0L)
                if (autoCheckUpdatesEnabled && System.currentTimeMillis() - checkedAt >= UPDATE_CHECK_INTERVAL_MS) {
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
        // Network listeners are started only after a usable phone-hotspot
        // address is known, rather than binding to every device interface at startup.
        wifiHotspotStatus = "برای میزبانی گروه، گزینه «ایجاد گروه» را بزن."
        if (autoDeviceDiscoveryEnabled) discoverWifiPeers()
    }



    private fun chooseWifiFile() {
        // Resume the unacknowledged tail first; do not make the user reselect
        // files that were already queued when a previous transfer failed.
        if (pendingWifiUris.isNotEmpty) {
            if (!sendInProgress) sendWifiFiles(pendingWifiUris.snapshot())
            return
        }
        filePicker.launch(arrayOf("*/*"))
    }

    private fun sendChatMessage(rawText: String) {
        val message = rawText.trim()
        if (message.isBlank() || chatSending) return
        val target = wifiPeers.firstOrNull { it.host == selectedWifiHost }
            ?: wifiPeers.firstOrNull()
        if (target == null) {
            chatStatus = "برای ارسال پیام، ابتدا رایانه را جفت کن."
            return
        }
        if (target.pairingSecret?.size != 32) {
            chatStatus = "اطلاعات جفت‌سازی دستگاه مقابل معتبر نیست؛ دوباره QR را اسکن کن."
            return
        }

        chatSending = true
        chatStatus = "در حال ارسال پیام…"
        lifecycleScope.launch {
            var socket: Socket? = null
            try {
                withContext(Dispatchers.IO) {
                    val localWifiAddress = WifiNetworkAddressSelector.findLocalWifiIpv4Address(
                        targetHost = target.host,
                        context = this@MainActivity
                    ) ?: throw IllegalStateException("رابط Wi-Fi هم‌شبکه با رایانه پیدا نشد.")
                    val client = Socket()
                    socket = client
                    client.keepAlive = true
                    client.tcpNoDelay = true
                    client.bind(InetSocketAddress(java.net.InetAddress.getByName(localWifiAddress), 0))
                    client.connect(InetSocketAddress(target.host, target.port), 12_000)
                    client.soTimeout = TRANSFER_IDLE_TIMEOUT_MS.toInt()
                    WifiTransport.writePeerIdentity(
                        client.getOutputStream(),
                        WifiPairingStore.localDeviceId(this@MainActivity),
                        Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                    )
                    WifiPlainSession.open(client).use { session ->
                        WifiTransport.writeChatMessage(session.output, message)
                        check(WifiTransport.readChatMessageAcknowledgement(session.input)) {
                            "دستگاه مقصد دریافت پیام را تأیید نکرد."
                        }
                    }
                }
                appendChatMessage(
                    ChatMessage(
                        text = message,
                        senderName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android",
                        timestamp = chatTimestamp(),
                        outgoing = true
                    )
                )
                chatStatus = "پیام ارسال و دریافت آن تأیید شد."
                DiagnosticLogger.info("Chat", "Outgoing text message acknowledged by paired device.")
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                DiagnosticLogger.error("Chat", "Outgoing text message failed.", error)
                chatStatus = "ارسال پیام ناموفق بود: " + (error.message ?: "خطای اتصال")
            } finally {
                try { socket?.close() } catch (_: Exception) { }
                chatSending = false
            }
        }
    }

    private fun appendChatMessage(message: ChatMessage) {
        chatMessages.add(message)
        if (!message.outgoing && !showChat) {
            hasUnreadChatMessages = true
        }
        while (chatMessages.size > 100) chatMessages.removeAt(0)
    }

    private fun createWifiGroup() {
        groupJoinRequested = false
        showGroupJoinProgressDialog = false
        manualHotspotSetupPending = false
        groupManualFallbackActive = false
        groupManualFallbackAttempted = false
        groupCreationPending = true
        groupSetupJob?.cancel()
        showGroupInvitationDialog = true
        groupInvitation = ""
        groupInviteSecret = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }
        wifiStatus = "در حال آماده‌سازی گروه و ساخت کد اتصال…"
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
        startWifiHotspot()

        groupSetupJob?.cancel()
        groupSetupJob = lifecycleScope.launch {
            repeat(60) {
                if (!groupCreationPending) return@launch
                val host = withContext(Dispatchers.IO) { WifiNetworkAddressSelector.findAnyLocalWifiIpv4Address(context = this@MainActivity) }
                if (wifiHotspotReservation != null && !host.isNullOrBlank()) {
                    if (wifiReceiveJob?.isActive != true) startWifiReceiving(host)
                    if (wifiServerSocket != null && wifiDiscoverySocket != null) {
                        completeWifiGroupSetup(host, manualHotspot = false)
                        return@launch
                    }
                }
                delay(500L)
            }

            if (!groupCreationPending) return@launch
            val receiveServicesReady = wifiServerSocket != null && wifiDiscoverySocket != null
            DiagnosticLogger.warning(
                "Group",
                "Automatic hotspot setup timed out. " + WifiNetworkAddressSelector.describeInterfaces(this@MainActivity)
            )
            if (WifiGroupSetupFallbackPolicy.shouldOpenManualHotspotFallback(
                    groupCreationPending = groupCreationPending,
                    fallbackAlreadyAttempted = groupManualFallbackAttempted,
                    receiveServicesReady = receiveServicesReady
                )
            ) {
                val automaticHotspotStarted = wifiHotspotReservation != null
                val fallbackMessage = if (automaticHotspotStarted) {
                    "هات‌اسپات خودکار روشن شد، اما برنامه نتوانست رابط شبکه یا سرویس دریافت را آماده کند؛ رزرو خودکار بسته می‌شود و تنظیمات هات‌اسپات دستی باز می‌شود. پس از فعال‌کردن هات‌اسپات دستی به برنامه برگرد."
                } else {
                    "هات‌اسپات خودکار شروع نشد؛ تنظیمات نقطه اتصال باز می‌شود. هات‌اسپات را دستی روشن کن و سپس به برنامه برگرد."
                }
                fallbackToManualHotspotSettings(fallbackMessage)
            } else {
                wifiHotspotStatus = "رابط شبکه یا سرویس دریافت آماده نشد. هات‌اسپات دستی را روشن نگه دار و دوباره به Swift Share برگرد."
                wifiStatus = wifiHotspotStatus
                DiagnosticLogger.warning("Group", "Group setup timed out after the manual hotspot fallback had already been attempted.")
            }
        }
    }

    private fun fallbackToManualHotspotSettings(message: String) {
        if (!groupCreationPending || groupManualFallbackAttempted) return
        groupManualFallbackAttempted = true
        groupSetupJob?.cancel()

        // Release a LocalOnlyHotspot reservation and close its bound sockets
        // before asking the user to enable the regular system hotspot.
        stopWifiReceiving()
        openManualHotspotSettings()
        wifiHotspotStatus = message
        wifiStatus = message
        DiagnosticLogger.warning("Group", "Falling back to Android hotspot settings after automatic hotspot/interface setup failed.")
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
            "Group invitation created. ManualHotspot=$manualHotspot; local Wi-Fi interface selected."
        )
    }

    private fun copyGroupInvitation() {
        if (groupInvitation.isBlank()) return
        val clipboard = getSystemService(CLIPBOARD_SERVICE) as ClipboardManager
        clipboard.setPrimaryClip(ClipData.newPlainText("Swift Share group invitation", groupInvitation))
        wifiStatus = "کد دعوت گروه کپی شد؛ آن را در ویندوز در بخش «پیوستن به گروه» وارد کنید."
    }

    private fun prepareToJoinGroup() {
        groupJoinRequested = true
        showGroupJoinProgressDialog = true
        showQrScanner = false
        groupCreationPending = false
        groupSetupJob?.cancel()

        // Joining is valid only while the phone already owns or is connected to
        // the intended local hotspot. Bind receiving to that IPv4 address before
        // opening the QR scanner; never expose the listener on all interfaces.
        wifiStatus = "هات‌اسپات گوشی را روشن نگه دار؛ در حال آماده‌سازی دریافت…"
        wifiHotspotStatus = "نقطه اتصال فعلی حفظ می‌شود."
        DiagnosticLogger.info("Group", "QR join requested; selecting the active local Wi-Fi address.")

        groupSetupJob = lifecycleScope.launch {
            repeat(30) {
                val host = withContext(Dispatchers.IO) {
                    WifiNetworkAddressSelector.findAnyLocalWifiIpv4Address(context = this@MainActivity)
                }
                if (!host.isNullOrBlank()) {
                    if (wifiReceiveJob?.isActive != true) startWifiReceiving(host)
                    if (wifiServerSocket != null && wifiDiscoverySocket != null) {
                        wifiStatus = "دریافت آماده است؛ QR ویندوز را اسکن کن."
                        requestWifiQrScan()
                        return@launch
                    }
                }
                delay(500L)
            }
            val ifaces = withContext(Dispatchers.IO) {
                WifiNetworkAddressSelector.describeInterfaces(this@MainActivity)
            }
            wifiStatus = "آدرس وای‌فای/هات‌اسپات پیدا نشد:\n$ifaces"
            DiagnosticLogger.warning("Group", "QR join stopped because no usable hotspot interface became ready.")
        }
    }

    private fun requestWifiQrScan() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) {
            showGroupJoinProgressDialog = false
            showQrScanner = true
        } else {
            showGroupJoinProgressDialog = true
            qrPermissionRequest.launch(Manifest.permission.CAMERA)
        }
    }

    private fun cancelGroupSetup() {
        groupSetupJob?.cancel()
        groupSetupJob = null
        try { activeWifiPairingSocket?.close() } catch (_: Exception) { }
        activeWifiPairingSocket = null
        groupCreationPending = false
        groupJoinRequested = false
        manualHotspotSetupPending = false
        groupManualFallbackActive = false
        groupManualFallbackAttempted = false
        showGroupInvitationDialog = false
        showGroupJoinProgressDialog = false
        showQrScanner = false
        groupInvitation = ""
        groupInviteSecret?.fill(0)
        groupInviteSecret = null
        if (WifiPairingStore.all(this).isEmpty()) stopWifiReceiving()
        wifiStatus = "هم‌اکنون دستگاهی جست‌وجو نشده است."
        wifiHotspotStatus = "برای شروع، ایجاد گروه یا پیوستن به گروه را انتخاب کن."
        DiagnosticLogger.info("Group", "Pending group creation or QR pairing was cancelled by the user.")
    }

    private fun showDisconnectedNotice() {
        disconnectNoticeText = if (language == "en") "Connection disconnected" else "اتصال قطع شد"
        disconnectNoticeVisible = true
        disconnectNoticeJob?.cancel()
        disconnectNoticeJob = lifecycleScope.launch {
            delay(6_000L)
            disconnectNoticeVisible = false
            disconnectNoticeJob = null
        }
    }

    private fun disconnectSelectedWifiPeer() {
        if (sendInProgress || incomingFileTransferActive || incomingDeviceName != null) return
        val peer = wifiPeers.firstOrNull { it.host == selectedWifiHost } ?: wifiPeers.firstOrNull() ?: return
        lifecycleScope.launch {
            var remoteAcknowledged = false
            try {
                withContext(Dispatchers.IO) {
                    val localHost = activeWifiBindAddress
                        ?: WifiNetworkAddressSelector.findLocalWifiIpv4Address(
                            targetHost = peer.host,
                            context = this@MainActivity
                        )
                        ?: throw IllegalStateException("رابط Wi-Fi هم‌شبکه پیدا نشد.")
                    val socket = Socket()
                    socket.use { client ->
                        client.keepAlive = true
                        client.tcpNoDelay = true
                        client.bind(InetSocketAddress(java.net.InetAddress.getByName(localHost), 0))
                        client.connect(InetSocketAddress(peer.host, peer.port), 4_000)
                        client.soTimeout = 4_000
                        WifiTransport.writePeerIdentity(
                            client.getOutputStream(),
                            WifiPairingStore.localDeviceId(this@MainActivity),
                            Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                        )
                        WifiPlainSession.open(client).use { session ->
                            WifiTransport.writeDisconnectRequest(session.output)
                            remoteAcknowledged = WifiTransport.readDisconnectAcknowledgement(session.input)
                        }
                    }
                }
            } catch (_: Exception) {
                DiagnosticLogger.warning("Group", "Remote disconnect notification failed; local pairing will still be removed.")
            }

            withContext(Dispatchers.IO) { WifiPairingStore.remove(this@MainActivity, peer.deviceId) }
            wifiPeers.removeAll { it.deviceId == peer.deviceId }
            selectedWifiHost = wifiPeers.firstOrNull()?.host.orEmpty()
            if (wifiPeers.isEmpty()) {
                groupInvitation = ""
                groupInviteSecret?.fill(0)
                groupInviteSecret = null
                showGroupInvitationDialog = false
                showQrScanner = false
                showGroupJoinProgressDialog = false
                groupCreationPending = false
                groupJoinRequested = false
                stopWifiReceiving()
            }
            wifiStatus = "اتصال قطع شد."
            DiagnosticLogger.info("Group", "Local disconnect completed. Remote acknowledged=" + remoteAcknowledged + ".")
            showDisconnectedNotice()
        }
    }

    private fun handleWifiQrInvitation(payload: String) {
        val peer = WifiTransport.parseConnectionInvitation(payload)
        groupJoinRequested = true
        if (peer == null || peer.pairingSecret == null) {
            wifiStatus = "کد QR جفت‌سازی معتبر نیست؛ دوباره اسکن کنید."
            showGroupJoinProgressDialog = false
            showQrScanner = true
            return
        }
        showQrScanner = false
        showGroupJoinProgressDialog = true
        wifiStatus = "در حال جفت‌سازی با دستگاه مقابل…"
        groupSetupJob?.cancel()
        groupSetupJob = lifecycleScope.launch {
            val pairingSocket = Socket()
            activeWifiPairingSocket = pairingSocket
            try {
                var pairedLocalWifiAddress: String? = null
                val pairingKey = peer.pairingSecret
                    ?: throw SecurityException("کلید دعوت جفت‌سازی موجود نیست.")
                val pairedPeer = peer.copy(pairingSecret = pairingKey)
                val localId = WifiPairingStore.localDeviceId(this@MainActivity)
                val localName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                withContext(Dispatchers.IO) {
                    val localWifiAddress = WifiNetworkAddressSelector.findLocalWifiIpv4Address(
                        targetHost = peer.host,
                        context = this@MainActivity
                    ) ?: throw IllegalStateException("رابط Wi-Fi هم‌شبکه با رایانه پیدا نشد؛ اتصال به شبکهٔ هات‌اسپات را بررسی کن.")
                    pairedLocalWifiAddress = localWifiAddress
                    DiagnosticLogger.info(
                        "Group",
                        "QR invitation received. HotspotReservationActive=" + (wifiHotspotReservation != null) + "."
                    )
                    pairingSocket.keepAlive = true
                    pairingSocket.tcpNoDelay = true
                    pairingSocket.bind(InetSocketAddress(java.net.InetAddress.getByName(localWifiAddress), 0))
                    DiagnosticLogger.info("Group", "Bound QR pairing socket to the selected local Wi-Fi interface.")
                    pairingSocket.connect(InetSocketAddress(peer.host, peer.port), 12_000)
                    pairingSocket.soTimeout = 20_000
                    WifiTransport.writePeerIdentity(
                        pairingSocket.getOutputStream(), localId, localName, pairingRequest = true
                    )
                    WifiPlainSession.open(pairingSocket).use { session ->
                        session.output.write(WifiTransport.COMMAND_PAIR)
                        session.output.flush()
                        check(session.input.read() == WifiTransport.COMMAND_PAIR_ACCEPTED) {
                            "رایانه جفت‌سازی را تأیید نکرد."
                        }
                    }
                }
                WifiPairingStore.save(this@MainActivity, pairedPeer)
                wifiPeers.removeAll { it.deviceId == pairedPeer.deviceId }
                wifiPeers.add(0, pairedPeer)
                selectedWifiHost = pairedPeer.host
                groupJoinRequested = false
                showGroupJoinProgressDialog = false
                showGroupInvitationDialog = false
                wifiStatus = "اتصال جفت شد؛ هر دو دستگاه آماده انتقال فایل هستند."
                if (wifiReceiveJob?.isActive != true && !pairedLocalWifiAddress.isNullOrBlank()) {
                    startWifiReceiving(
                        pairedLocalWifiAddress!!,
                        reason = "after successful QR pairing"
                    )
                }
                if (pendingWifiUris.isNotEmpty && !sendInProgress) {
                    val queued = pendingWifiUris.snapshot()
                    sendWifiFiles(queued)
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                DiagnosticLogger.error(
                    "Group",
                    "QR pairing failed while preserving the current hotspot.",
                    error
                )
                wifiStatus = "جفت‌سازی با رایانه ناموفق بود: " + (error.message ?: "خطای اتصال")
                showGroupJoinProgressDialog = false
                showQrScanner = true
            } finally {
                if (activeWifiPairingSocket === pairingSocket) activeWifiPairingSocket = null
            }
        }
    }

    private fun selectWifiPeer(host: String) {
        selectedWifiHost = host
        if (pendingWifiUris.isNotEmpty && !sendInProgress) {
            val queued = pendingWifiUris.snapshot()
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
        wifiHotspotStatus = "در حال شناسایی شبکهٔ هات‌اسپات دستی…"
        groupSetupJob?.cancel()
        groupSetupJob = lifecycleScope.launch {
            repeat(60) {
                val host = withContext(Dispatchers.IO) { WifiNetworkAddressSelector.findAnyLocalWifiIpv4Address(context = this@MainActivity) }
                if (!host.isNullOrBlank()) {
                    if (wifiReceiveJob?.isActive != true) startWifiReceiving(host)
                    if (wifiServerSocket != null && wifiDiscoverySocket != null) {
                        completeWifiGroupSetup(host, manualHotspot = true)
                        return@launch
                    }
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
                    if (isFinishing || isDestroyed || groupManualFallbackAttempted || groupManualFallbackActive) {
                        wifiHotspotStartRequested = false
                        try { reservation.close() } catch (_: Exception) { }
                        DiagnosticLogger.warning("Wi-Fi", "Ignored a late local-only hotspot callback after the manual fallback was selected.")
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
                            WifiHotspotService.offerReservation(reservation)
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
                    if (isFinishing || isDestroyed) return
                    wifiHotspotName = ""
                    wifiHotspotPassword = ""
                    wifiHotspotStartRequested = false

                    // Releasing the automatic reservation is part of handing off
                    // to the manual system hotspot. Preserve the pending invitation
                    // and setup state while that handoff is in progress.
                    if (groupManualFallbackAttempted) {
                        DiagnosticLogger.info("Wi-Fi", "Automatic hotspot stopped during the manual-hotspot handoff; pending group setup is preserved.")
                        return
                    }

                    // Android may stop the local-only hotspot without an explicit
                    // user action. Close old sockets so a later group cannot reuse
                    // listeners bound to a dead hotspot address.
                    stopWifiReceiving()
                    groupSetupJob?.cancel()
                    groupCreationPending = false
                    groupManualFallbackActive = false
                    manualHotspotSetupPending = false
                    groupInvitation = ""
                    groupInviteSecret = null
                    showGroupInvitationDialog = false
                    wifiHotspotStatus = "نقطه اتصال متوقف شد؛ برای ساخت اتصال تازه، دوباره «ایجاد گروه» را بزن."
                    wifiStatus = "هات‌اسپات متوقف شده و سرویس‌های انتقال بسته شدند."
                    DiagnosticLogger.warning("Wi-Fi", "Android stopped the local-only hotspot; old receive/discovery sockets were closed.")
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

    private fun saveUiBooleanPreference(key: String, value: Boolean) {
        getSharedPreferences("swift_share_settings", MODE_PRIVATE)
            .edit().putBoolean(key, value).apply()
    }

    private fun discoverWifiPeers(silent: Boolean = false) {
        if (!silent) DiagnosticLogger.info("Wi-Fi", "Manual device discovery started.")
        lifecycleScope.launch {
            if (!silent) wifiStatus = "در حال پیدا کردن دستگاه جفت‌شده در شبکه…"
            try {
                // Do not probe whichever Wi-Fi network happens to be active at
                // application startup. Discovery is allowed only after the user
                // has created the phone-hosted group and the receiver is bound
                // to that exact hotspot address.
                val bindAddress = activeWifiBindAddress
                if (bindAddress.isNullOrBlank() || wifiReceiveJob?.isActive != true) {
                    if (!silent) {
                        wifiStatus = "برای جست‌وجوی دستگاه، ابتدا گزینه «ایجاد گروه» را بزن تا هات‌اسپات گوشی آماده شود."
                    }
                    DiagnosticLogger.info(
                        "Wi-Fi",
                        "Discovery skipped because the phone-hosted hotspot listener is not active."
                    )
                    return@launch
                }

                // Discovery is sent only through the selected hotspot interface;
                // unrelated Wi-Fi, Ethernet and cellular routes are not scanned.
                val discovered = try {
                    WifiTransport.discover(bindAddress, context = this@MainActivity)
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (error: Exception) {
                    // A broken UDP socket must not disable the independent TCP
                    // last-known-peer fallback.
                    DiagnosticLogger.warning(
                        "Wi-Fi",
                        "UDP discovery failed; trying paired-device TCP fallback: ${error.message}"
                    )
                    emptyList()
                }
                val storedPeers = withContext(Dispatchers.IO) {
                    WifiPairingStore.all(this@MainActivity)
                }
                val paired = withContext(Dispatchers.IO) {
                    discovered.mapNotNull { candidate ->
                        val trusted = WifiPairingStore.find(this@MainActivity, candidate.deviceId)
                            ?: return@mapNotNull null
                        val refreshed = candidate.copy(pairingSecret = trusted.pairingSecret)
                        // Save the current IP so a later UDP outage can recover this
                        // already-paired device over its last known TCP address.
                        WifiPairingStore.save(this@MainActivity, refreshed)
                        refreshed
                    }
                }
                val pairedIds = paired.mapTo(mutableSetOf()) { it.deviceId }
                val localDeviceId = WifiPairingStore.localDeviceId(this@MainActivity)
                val localDeviceName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                val recovered = coroutineScope {
                    storedPeers.asSequence()
                        .filter { it.deviceId !in pairedIds }
                        .take(12)
                        .map { saved ->
                            async {
                                if (WifiTransport.probePairedPeer(
                                        bindAddress,
                                        saved,
                                        localDeviceId,
                                        localDeviceName,
                                        this@MainActivity
                                    )
                                ) saved else null
                            }
                        }
                        .toList()
                        .awaitAll()
                        .filterNotNull()
                }
                val allPaired = paired + recovered
                wifiPeers.clear()
                wifiPeers.addAll(allPaired)
                if (!silent) DiagnosticLogger.info(
                    "Wi-Fi",
                    "Discovery completed on " + bindAddress + ". UDP visible=" + discovered.size +
                        "; paired by UDP=" + paired.size + "; recovered by TCP=" + recovered.size + "."
                )
                if (allPaired.none { it.host == selectedWifiHost }) {
                    selectedWifiHost = allPaired.firstOrNull()?.host.orEmpty()
                }
                if (!silent) {
                    wifiStatus = if (allPaired.isEmpty())
                        "هنوز دستگاه جفت‌شده‌ای پیدا نشد؛ ابتدا لپ‌تاپ را به هات‌اسپات همین گوشی وصل کن و QR ویندوز را یک‌بار اسکن کن."
                    else allPaired.size.toString() + " دستگاه جفت‌شده در هات‌اسپات گوشی آماده ارسال است."
                }
            } catch (error: Exception) {
                if (!silent) DiagnosticLogger.error("Wi-Fi", "Device discovery failed.", error)
                if (!silent) wifiStatus = "پیدا کردن دستگاه جفت‌شده در هات‌اسپات ناموفق بود: " +
                    (error.message ?: "خطای اتصال")
            }
        }
    }

    private fun sendWifiFiles(uris: List<Uri>) {
        if (sendInProgress || uris.isEmpty()) return
        val requestedUris = uris.toList()
        pendingWifiUris.replace(requestedUris)
        DiagnosticLogger.info("Wi-Fi", "Outgoing transfer queue started. FileCount=${requestedUris.size}")
        val target = wifiPeers.firstOrNull { it.host == selectedWifiHost } ?: run {
            wifiStatus = "فایل‌ها انتخاب شدند؛ لپ‌تاپ را به هات‌اسپات همین گوشی وصل کن و QR ویندوز را اسکن کن."
            return
        }
        // Set the guard synchronously before launching so rapid taps cannot start two send jobs.
        outgoingProgress = 0f
        transferStartedAtElapsedMs = 0L
        transferFileName = ""
        transferQueueIndex = 0
        transferQueueSize = requestedUris.size
        sendInProgress = true
        sendJob = lifecycleScope.launch {
            var completed = 0
            try {
                for ((index, uri) in requestedUris.withIndex()) {
                    currentCoroutineContext().ensureActive()
                    wifiStatus = "در حال ارسال فایل ${index + 1} از ${requestedUris.size} به ${target.name}…"
                    if (!sendWifiFileOnce(uri, target, index + 1, requestedUris.size)) {
                        break
                    }
                    // Retain only files not yet acknowledged by the receiver.
                    check(pendingWifiUris.acknowledge(uri)) { "صف انتقال تغییر کرده است؛ ارسال دوباره را بررسی کن." }
                    completed++
                }
                if (completed > 1) {
                    // Do not overwrite the failure message for a later item in the queue.
                    if (pendingWifiUris.isEmpty) {
                        wifiStatus = "${completed} فایل از طریق Wi-Fi ارسال و در مقصد تأیید شد."
                    }
                    history = "ارسال Wi-Fi به ${target.name}: ${completed} فایل"
                }
            } catch (cancelled: CancellationException) {
                wifiStatus = "ارسال لغو شد؛ ممکن است فایل جاری درست پیش از لغو در مقصد کامل شده باشد."
                throw cancelled
            } finally {
                sendInProgress = false
                sendJob = null
                transferStartedAtElapsedMs = 0L
            }
        }
    }

    private suspend fun sendWifiFileOnce(
        uri: Uri,
        target: WifiPeer,
        queueIndex: Int,
        queueSize: Int
    ): Boolean {
        outgoingProgress = 0f
        transferStartedAtElapsedMs = 0L
        transferFileName = ""
        transferQueueIndex = queueIndex
        transferQueueSize = queueSize
        wifiStatus = "در حال آماده‌سازی فایل ${queueIndex} از ${queueSize}…"
        var socket: Socket? = null
        var plainSession: WifiPlainSession? = null
        var sendingLocalWifiAddress: String? = null
        try {
            val preparedFile = withContext(Dispatchers.IO) { fileTransferEngine.prepare(uri) }
            transferFileName = preparedFile.name
            wifiStatus = "در حال ارسال فایل «${preparedFile.name}» به ${target.name}…"
            val connected = Socket()
            socket = connected
            activeWifiSendSocket = connected
            withContext(Dispatchers.IO) {
                if (target.pairingSecret == null) {
                    throw SecurityException("این رایانه هنوز جفت نشده است؛ کد QR را اسکن کنید.")
                }
                val localWifiAddress = WifiNetworkAddressSelector.findLocalWifiIpv4Address(targetHost = target.host, context = this@MainActivity)
                    ?: throw IllegalStateException("رابط Wi-Fi هم‌شبکه با رایانه پیدا نشد؛ هات‌اسپات گوشی را بررسی کن.")
                sendingLocalWifiAddress = localWifiAddress
                connected.keepAlive = true
                connected.tcpNoDelay = true
                connected.bind(InetSocketAddress(java.net.InetAddress.getByName(localWifiAddress), 0))
                connected.connect(InetSocketAddress(target.host, target.port), 12_000)
                connected.soTimeout = TRANSFER_IDLE_TIMEOUT_MS.toInt()
                WifiTransport.writePeerIdentity(
                    connected.getOutputStream(),
                    WifiPairingStore.localDeviceId(this@MainActivity),
                    Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                )
                val session = WifiPlainSession.open(connected)
                plainSession = session
                session.output.write(WifiTransport.COMMAND_TRANSFER)
                session.output.flush()
                val output = DataOutputStream(BufferedOutputStream(session.output, WifiPlainSession.IO_BUFFER_SIZE_BYTES))
                TransferProtocol.writeHeader(output, preparedFile.name, preparedFile.size, preparedFile.sha256)
                withContext(Dispatchers.Main) {
                    transferStartedAtElapsedMs = SystemClock.elapsedRealtime()
                    outgoingProgress = 0f
                }
                val digest = MessageDigest.getInstance("SHA-256")
                contentResolver.openInputStream(preparedFile.uri).use { input ->
                    requireNotNull(input) { "فایل برای ارسال دوباره قابل خواندن نیست؛ ممکن است دسترسی آن منقضی شده باشد." }
                    val buffer = ByteArray(128 * 1024)
                    var sent = 0L
                    val limiter = ProgressUpdateLimiter()
                    while (true) {
                        currentCoroutineContext().ensureActive()
                        val count = input.read(buffer)
                        if (count < 0) break
                        output.write(buffer, 0, count)
                        digest.update(buffer, 0, count)
                        sent += count
                        check(sent <= preparedFile.size) { "اندازه فایل از زمان آماده‌سازی افزایش یافته است." }
                        val value = if (preparedFile.size == 0L) 1f
                            else (sent.toDouble() / preparedFile.size).toFloat().coerceIn(0f, 1f)
                        if (limiter.shouldUpdate(SystemClock.elapsedRealtime(), force = sent == preparedFile.size)) {
                            withContext(Dispatchers.Main) {
                                outgoingProgress = value
                            }
                        }
                    }
                    check(sent == preparedFile.size) { "اندازه فایل از زمان آماده‌سازی تغییر کرده است." }
                }
                check(MessageDigest.isEqual(preparedFile.sha256, digest.digest())) {
                    "فایل موقت هنگام ارسال تغییر کرده است."
                }
                output.flush()
                val acknowledgement = DataInputStream(BufferedInputStream(session.input, WifiPlainSession.IO_BUFFER_SIZE_BYTES)).readUnsignedByte()
                check(acknowledgement == TransferProtocol.ACK_OK) {
                    "دستگاه مقصد صحت فایل را تأیید نکرد."
                }
            }
            if (wifiReceiveJob?.isActive != true && !sendingLocalWifiAddress.isNullOrBlank()) {
                startWifiReceiving(
                    sendingLocalWifiAddress!!,
                    reason = "after successful phone-to-PC file send"
                )
            }
            appendChatMessage(
                ChatMessage(
                    fileName = preparedFile.name,
                    fileKind = chatFileKind(preparedFile.name, preparedFile.mimeType),
                    mimeType = preparedFile.mimeType,
                    fileSizeBytes = preparedFile.size,
                    senderName = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android",
                    timestamp = chatTimestamp(),
                    outgoing = true
                )
            )
            outgoingProgress = 1f
            DiagnosticLogger.info("Wi-Fi", "Outgoing file transfer completed over plaintext TCP. QueueItem=$queueIndex/$queueSize; Bytes=${preparedFile.size}")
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
            try { plainSession?.close() } catch (_: Exception) { }
            try { socket?.close() } catch (_: Exception) { }
            if (activeWifiSendSocket === socket) activeWifiSendSocket = null
        }
    }


    private fun cancelSend() {
        val job = sendJob ?: return
        if (!sendInProgress || !job.isActive) return
        job.cancel()
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }

        outgoingProgress = 0f
        transferStartedAtElapsedMs = 0L
        val message = "درخواست لغو ارسال انجام شد…"
        wifiStatus = message
        status = message
    }


    private fun startWifiReceiving(
        bindAddress: String,
        reason: String = "user request"
    ) {
        if (wifiReceiveJob?.isActive == true && activeWifiBindAddress == bindAddress) return
        if (wifiReceiveJob?.isActive == true || activeWifiBindAddress != null) {
            stopWifiSocketServices()
        }

        wifiMonitoringRequested = true
        activeWifiBindAddress = bindAddress
        lastReceiverMonitorState = ""
        DiagnosticLogger.info(
            "Wi-Fi",
            "Receiver start: reason=$reason; TCP bind=wildcard; UDP bind=wildcard; " +
                WifiNetworkAddressSelector.describeInterfaces(applicationContext)
        )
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
        wifiStatus = "آماده دریافت روی شبکهٔ Wi-Fi"
        wifiReceiveJob = lifecycleScope.launch {
            var tcp: ServerSocket? = null
            var udp: DatagramSocket? = null
            var discoveryJob: Job? = null
            var listenerBinding = true
            try {
                tcp = withContext(Dispatchers.IO) {
                    ServerSocket().apply {
                        reuseAddress = true
                        // Bind all local interfaces; accepted peers are restricted
                        // below to currently assigned Wi-Fi IPv4 subnets only.
                        bind(InetSocketAddress("0.0.0.0", WifiTransport.TCP_PORT))
                    }
                }
                udp = withContext(Dispatchers.IO) {
                    DatagramSocket(null).apply {
                        reuseAddress = true
                        bind(InetSocketAddress("0.0.0.0", WifiTransport.DISCOVERY_PORT))
                        soTimeout = 500
                    }
                }
                listenerBinding = false
                wifiServerSocket = tcp
                wifiDiscoverySocket = udp
                startWifiHotspotServiceIfNeeded()
                wifiStatus = "آماده دریافت روی شبکهٔ Wi-Fi"
                logWifiConnectivitySnapshot("receiver-start")

                val initialDiscoverySocket = requireNotNull(udp)
                discoveryJob = launch(Dispatchers.IO) {
                    var activeDiscoverySocket: DatagramSocket? = initialDiscoverySocket
                    val buffer = ByteArray(1500)
                    try {
                        while (isActive && wifiMonitoringRequested) {
                            var socket = activeDiscoverySocket
                            if (socket == null || socket.isClosed) {
                                try {
                                    val replacement = withContext(Dispatchers.IO) {
                                        DatagramSocket(null).apply {
                                            reuseAddress = true
                                            bind(InetSocketAddress(
                                                "0.0.0.0",
                                                WifiTransport.DISCOVERY_PORT
                                            ))
                                            soTimeout = 500
                                        }
                                    }
                                    if (!isActive || !wifiMonitoringRequested ||
                                        activeWifiBindAddress != bindAddress) {
                                        replacement.close()
                                        break
                                    }
                                    activeDiscoverySocket = replacement
                                    wifiDiscoverySocket = replacement
                                    socket = replacement
                                    DiagnosticLogger.info(
                                        "Wi-Fi",
                                        "UDP discovery socket recreated; active Wi-Fi subnet filtering remains enabled."
                                    )
                                } catch (cancelled: CancellationException) {
                                    throw cancelled
                                } catch (error: Exception) {
                                    DiagnosticLogger.warning(
                                        "Wi-Fi",
                                        "UDP discovery rebind failed; retrying: ${error.javaClass.simpleName}"
                                    )
                                    delay(1_000L)
                                    continue
                                }
                            }

                            try {
                                val request = DatagramPacket(buffer, buffer.size)
                                requireNotNull(socket).receive(request)
                                if (WifiTransport.isDiscoveryRequest(request.data, request.length) &&
                                    WifiNetworkAddressSelector.isOnAnyWifiSubnet(
                                        request.address, applicationContext
                                    )
                                ) {
                                    val name = Build.MODEL?.takeIf { it.isNotBlank() } ?: "Android"
                                    val response = WifiTransport.createDiscoveryResponse(
                                        name, WifiPairingStore.localDeviceId(this@MainActivity)
                                    )
                                    requireNotNull(socket).send(DatagramPacket(
                                        response, response.size, request.address, request.port
                                    ))
                                }
                            } catch (_: SocketTimeoutException) {
                                // Keep the discovery job cancellable while no broadcast arrives.
                            } catch (error: java.io.IOException) {
                                if (!isActive || !wifiMonitoringRequested) break
                                val failedSocket = activeDiscoverySocket
                                try { failedSocket?.close() } catch (_: Exception) { }
                                if (wifiDiscoverySocket === failedSocket) wifiDiscoverySocket = null
                                activeDiscoverySocket = null
                                DiagnosticLogger.warning(
                                    "Wi-Fi",
                                    "UDP discovery socket failed; recreating it in one second: ${error.javaClass.simpleName}"
                                )
                                delay(1_000L)
                            }
                        }
                    } finally {
                        try { activeDiscoverySocket?.close() } catch (_: Exception) { }
                        if (wifiDiscoverySocket === activeDiscoverySocket) wifiDiscoverySocket = null
                    }
                }

                val server = requireNotNull(tcp)
                while (isActive) {
                    val client = withContext(Dispatchers.IO) { server.accept() }
                    client.keepAlive = true
                    client.tcpNoDelay = true
                    val allowedWifiSource = withContext(Dispatchers.IO) {
                        WifiNetworkAddressSelector.isAcceptedWifiPeer(
                            client.inetAddress,
                            client.localAddress,
                            applicationContext
                        )
                    }
                    if (!allowedWifiSource) {
                        DiagnosticLogger.warning(
                            "Wi-Fi",
                            "Rejected incoming TCP peer: source is not on any currently active Wi-Fi subnet."
                        )
                        try { client.close() } catch (_: Exception) { }
                        continue
                    }

                    client.soTimeout = PRE_AUTH_SOCKET_TIMEOUT_MS
                    activeWifiSockets.add(client)
                    activeWifiSocket = client
                    launch { handleIncomingWifiClient(client) }
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                if (wifiReceiving) {
                    DiagnosticLogger.error("Wi-Fi", "Wi-Fi receiver loop failed.", error)
                    if (listenerBinding && (error is java.net.BindException || error is java.io.IOException)) {
                        val ifaces = WifiNetworkAddressSelector.describeInterfaces(this@MainActivity)
                        wifiStatus = "خطای راه‌اندازی گیرندهٔ Wi-Fi: ${error.message ?: error.javaClass.simpleName}\\n$ifaces"
                    } else {
                        wifiStatus = "شروع یا ادامه دریافت Wi-Fi ناموفق بود: ${error.message ?: "خطای شبکه"}"
                    }
                }
            } finally {
                discoveryJob?.cancel()
                try { udp?.close() } catch (_: Exception) { }
                try { tcp?.close() } catch (_: Exception) { }
                // A cancelled older receiver must not clear sockets or locks
                // belonging to a newer receiver started on the replacement IP.
                val finishedJob = currentCoroutineContext()[Job]
                if (wifiReceiveJob === finishedJob) {
                    wifiDiscoverySocket = null
                    wifiServerSocket = null
                    activeWifiSocket = null
                    activeWifiBindAddress = null
                    try {
                        wifiMulticastLock?.let { if (it.isHeld) it.release() }
                    } catch (_: Exception) { }
                    wifiMulticastLock = null
                    wifiReceiving = false
                    wifiReceiveJob = null
                    logWifiConnectivitySnapshot("receiver-stopped")
                }
            }
        }
        startWifiNetworkMonitor()
    }

    private suspend fun handleIncomingWifiClient(client: Socket) {
        var plainSession: WifiPlainSession? = null
        try {
            client.keepAlive = true
            client.tcpNoDelay = true
            client.soTimeout = PRE_AUTH_SOCKET_TIMEOUT_MS
            val identity = withContext(Dispatchers.IO) {
                WifiTransport.readPeerIdentity(client.getInputStream())
            }
            lastInboundPeerAtMillis = System.currentTimeMillis()

            val trustedPeer = withContext(Dispatchers.IO) {
                WifiPairingStore.find(this@MainActivity, identity.deviceId)
            }
            val inviteSecret = groupInviteSecret?.copyOf()
            DiagnosticLogger.info(
                "Wi-Fi",
                "Inbound peer accepted on a live Wi-Fi subnet. PairingRequest=${identity.pairingRequest}; " +
                    "PreviouslyPaired=${trustedPeer != null}."
            )

            val pairingSecret = when {
                identity.pairingRequest -> inviteSecret
                    ?: throw SecurityException("برای جفت‌سازی مجدد، ابتدا یک کد دعوت تازه از این دستگاه بسازید.")
                trustedPeer != null -> trustedPeer.pairingSecret
                else -> inviteSecret
                    ?: throw SecurityException("این دستگاه هنوز عضو گروه نیست؛ ابتدا کد دعوت فعال را وارد کنید.")
            }

            val session = withContext(Dispatchers.IO) {
                WifiPlainSession.open(client)
            }
            plainSession = session
            client.soTimeout = TRANSFER_IDLE_TIMEOUT_MS.toInt()
            val command = withContext(Dispatchers.IO) { session.input.read() }

            if (command == WifiTransport.COMMAND_PING && trustedPeer != null) {
                withContext(Dispatchers.IO) {
                    WifiTransport.writePingResponse(
                        session.output,
                        WifiPairingStore.localDeviceId(this@MainActivity)
                    )
                }
                return
            }

            if (command == WifiTransport.COMMAND_DISCONNECT) {
                if (trustedPeer == null || identity.pairingRequest) {
                    throw SecurityException("درخواست قطع اتصال از دستگاه جفت‌شده معتبر نیست.")
                }
                withContext(Dispatchers.IO) {
                    WifiTransport.writeDisconnectAcknowledgement(session.output)
                    WifiPairingStore.remove(this@MainActivity, identity.deviceId)
                }
                wifiPeers.removeAll { it.deviceId == identity.deviceId }
                selectedWifiHost = wifiPeers.firstOrNull()?.host.orEmpty()
                if (WifiPairingStore.all(this@MainActivity).isEmpty()) {
                    groupInvitation = ""
                    groupInviteSecret?.fill(0)
                    groupInviteSecret = null
                    showGroupInvitationDialog = false
                    showGroupJoinProgressDialog = false
                    showQrScanner = false
                    groupCreationPending = false
                    groupJoinRequested = false
                    stopWifiReceiving()
                }
                wifiStatus = "اتصال قطع شد."
                showDisconnectedNotice()
                DiagnosticLogger.info("Group", "Remote peer requested disconnect.")
                return
            }

            if (command == WifiTransport.COMMAND_CHAT_MESSAGE) {
                if (trustedPeer == null || identity.pairingRequest) {
                    throw SecurityException("ارسال پیام فقط برای دستگاه جفت‌شده مجاز است.")
                }
                val message = withContext(Dispatchers.IO) {
                    WifiTransport.readChatMessage(session.input).also {
                        WifiTransport.writeChatMessageAcknowledgement(session.output)
                    }
                }
                appendChatMessage(
                    ChatMessage(
                        text = message,
                        senderName = identity.name,
                        timestamp = chatTimestamp(),
                        outgoing = false
                    )
                )
                chatStatus = "پیام جدید از " + identity.name
                history = "پیام جدید از " + identity.name
                DiagnosticLogger.info("Chat", "Incoming text message received from a paired device.")
                return
            }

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
                    session.output.write(WifiTransport.COMMAND_PAIR_ACCEPTED)
                    session.output.flush()
                }
                if (inviteSecret != null) {
                    val nextSecret = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }
                    groupInviteSecret = nextSecret
                    val localHost = withContext(Dispatchers.IO) {
                        WifiNetworkAddressSelector.findAnyLocalWifiIpv4Address(context = this@MainActivity)
                    }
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
                groupCreationPending = false
                groupJoinRequested = false
                showGroupInvitationDialog = false
                showGroupJoinProgressDialog = false
                showQrScanner = false
                wifiStatus = "گروه متصل شد؛ هر دو دستگاه می‌توانند فایل بفرستند و دریافت کنند."
                return
            }

            if (trustedPeer == null || command != WifiTransport.COMMAND_TRANSFER) {
                throw SecurityException("درخواست انتقال از دستگاه عضو گروه معتبر نیست.")
            }

            incomingTransferMutex.withLock {
                DiagnosticLogger.info("Wi-Fi", "Incoming transfer request received; awaiting user approval.")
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
                    DiagnosticLogger.warning("Wi-Fi", "Incoming transfer was declined or the approval prompt expired.")
                    wifiStatus = "درخواست دریافت Wi-Fi رد شد یا منقضی شد."
                    return@withLock
                }

                DiagnosticLogger.info("Wi-Fi", "Incoming transfer approved; starting plaintext receive.")
                wifiStatus = "در حال دریافت و بررسی فایل از طریق Wi-Fi…"
                incomingFileTransferActive = true
                val receivedFile = try {
                    withContext(Dispatchers.IO) {
                        fileTransferEngine.receive(session.input, session.output)
                    }
                } finally {
                    incomingFileTransferActive = false
                }
                val receivedAt = chatTimestamp()
                val receivedItem = ReceivedShareItem(
                    name = receivedFile.fileName,
                    mimeType = receivedFile.mimeType,
                    sizeBytes = receivedFile.fileSize,
                    uri = receivedFile.uri,
                    senderName = identity.name,
                    receivedAt = receivedAt
                )
                receivedShareItems.add(0, receivedItem)
                if (autoOpenReceivedFiles) openReceivedItem(receivedItem, preferDefaultHandler = true)
                appendChatMessage(
                    ChatMessage(
                        fileName = receivedFile.fileName,
                        fileKind = chatFileKind(receivedFile.fileName, receivedFile.mimeType),
                        mimeType = receivedFile.mimeType,
                        fileSizeBytes = receivedFile.fileSize,
                        senderName = identity.name,
                        timestamp = receivedAt,
                        outgoing = false,
                        receivedItem = receivedItem
                    )
                )
                while (receivedShareItems.size > 40) {
                    receivedShareItems.removeAt(receivedShareItems.lastIndex)
                }
                history = "دریافت فایل: " + receivedFile.fileName
                DiagnosticLogger.info("Wi-Fi", "Incoming file received and verified.")
                wifiStatus = "فایل در Downloads/Swift Share ذخیره و صحت آن تأیید شد."
            }
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            if (wifiReceiving) {
                DiagnosticLogger.error("Wi-Fi", "Incoming Wi-Fi connection or file transfer failed.", error)
                wifiStatus = "درخواست Wi-Fi نامعتبر رد شد: ${error.message ?: "خطای اتصال"}"
            }
        } finally {
            try { plainSession?.close() } catch (_: Exception) { }
            if (activeWifiSocket === client) activeWifiSocket = null
            activeWifiSockets.remove(client)
            try { client.close() } catch (_: Exception) { }
        }
    }

    private fun logWifiConnectivitySnapshot(reason: String) {
        val inboundAgeSeconds = lastInboundPeerAtMillis?.let {
            ((System.currentTimeMillis() - it).coerceAtLeast(0L) / 1_000L).toString()
        } ?: "none"
        val tcpListening = wifiServerSocket?.let { it.isBound && !it.isClosed } == true
        val udpListening = wifiDiscoverySocket?.let { it.isBound && !it.isClosed } == true
        DiagnosticLogger.info(
            "Wi-Fi",
            "Connectivity snapshot ($reason): receiverJob=${wifiReceiveJob?.isActive == true}; " +
                "tcpListener=$tcpListening; tcpBind=wildcard; udpSocket=$udpListening; " +
                "lastInboundAgeSeconds=$inboundAgeSeconds; " +
                WifiNetworkAddressSelector.describeInterfaces(applicationContext)
        )
    }

    private fun startWifiNetworkMonitor() {
        if (wifiNetworkMonitorJob?.isActive == true) return
        wifiNetworkMonitorJob = lifecycleScope.launch {
            while (isActive && wifiMonitoringRequested) {
                delay(1_500L)
                val currentAddress = withContext(Dispatchers.IO) {
                    WifiNetworkAddressSelector.findAnyLocalWifiIpv4Address(context = this@MainActivity)
                }
                val boundAddress = activeWifiBindAddress
                val receiverActive = wifiReceiveJob?.isActive == true
                val boundAddressStillAssigned = !boundAddress.isNullOrBlank() &&
                    withContext(Dispatchers.IO) {
                        WifiNetworkAddressSelector.isLocalWifiAddressAvailable(
                            boundAddress, this@MainActivity
                        )
                    }

                if (WifiReceiverMonitorPolicy.shouldRebind(
                        boundAddress, boundAddressStillAssigned, currentAddress
                    )
                ) {
                    DiagnosticLogger.warning(
                        "Wi-Fi",
                        "Receiver restart: previous listener address disappeared; " +
                            WifiNetworkAddressSelector.describeInterfaces(this@MainActivity)
                    )
                    stopWifiSocketServices()
                    startWifiReceiving(
                        requireNotNull(currentAddress),
                        reason = "previous bound Wi-Fi address disappeared"
                    )
                    continue
                }

                val state = "receiverActive=$receiverActive;boundAssigned=$boundAddressStillAssigned;" +
                    "replacementAvailable=${!currentAddress.isNullOrBlank()}"
                if (state != lastReceiverMonitorState) {
                    lastReceiverMonitorState = state
                    if (!boundAddressStillAssigned) {
                        wifiStatus = if (currentAddress.isNullOrBlank()) {
                            "هات‌اسپات گوشی در دسترس نیست؛ پس از روشن‌شدن دوباره، اتصال بازیابی می‌شود."
                        } else {
                            "نشانی قبلی Wi-Fi از دست رفته است؛ رابط جایگزین هنوز آمادهٔ راه‌اندازی نیست."
                        }
                    } else if (!receiverActive) {
                        wifiStatus = "گیرنده متوقف شده است؛ نشانی Wi-Fi قبلی هنوز فعال است و برای جلوگیری از قطع‌و‌وصل، خودکار دوباره راه‌اندازی نمی‌شود."
                    } else if (currentAddress != boundAddress) {
                        DiagnosticLogger.verbose(
                            "Wi-Fi",
                            "Keeping the listener on its still-assigned Wi-Fi address; another interface is visible."
                        )
                    }
                    logWifiConnectivitySnapshot("monitor")
                }
            }
        }
    }

    /** Stops only TCP/UDP services; the hotspot reservation and monitor remain owned by the caller. */
    private fun stopWifiSocketServices() {
        wifiReceiving = false
        activeWifiSockets.toList().forEach { client ->
            try { client.close() } catch (_: Exception) { }
        }
        activeWifiSockets.clear()
        try { activeWifiSocket?.close() } catch (_: Exception) { }
        try { wifiDiscoverySocket?.close() } catch (_: Exception) { }
        try { wifiServerSocket?.close() } catch (_: Exception) { }
        wifiReceiveJob?.cancel()
        wifiReceiveJob = null
        wifiDiscoverySocket = null
        wifiServerSocket = null
        activeWifiSocket = null
        activeWifiBindAddress = null
        try {
            wifiMulticastLock?.let { if (it.isHeld) it.release() }
        } catch (_: Exception) { }
        wifiMulticastLock = null
    }

    private fun startWifiHotspotServiceIfNeeded() {
        try {
            // The foreground service takes ownership of the LocalOnlyHotspot
            // reservation and holds Wi-Fi/CPU locks while receiving is active.
            ContextCompat.startForegroundService(
                this,
                Intent(this, WifiHotspotService::class.java)
            )
        } catch (error: Exception) {
            DiagnosticLogger.warning(
                "Wi-Fi",
                "Foreground Wi-Fi service could not start; activity retains the hotspot reservation: ${error.message}"
            )
        }
    }

    private fun stopWifiReceiving() {
        wifiMonitoringRequested = false
        wifiNetworkMonitorJob?.cancel()
        wifiNetworkMonitorJob = null
        stopWifiSocketServices()
        WifiHotspotService.release(this)
        wifiHotspotReservation = null
        wifiHotspotStartRequested = false
        wifiHotspotName = ""
        wifiHotspotPassword = ""
        wifiHotspotStatus = "نقطه اتصال گوشی متوقف شد."
        wifiStatus = "دریافت Wi-Fi متوقف شد."
    }

    private fun answerIncoming(accept: Boolean) {
        incomingApproval?.complete(accept)
    }

    private fun openReceivedItem(
        item: ReceivedShareItem,
        preferDefaultHandler: Boolean = false
    ) {
        val viewIntent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(item.uri, item.mimeType)
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        try {
            startActivity(
                if (preferDefaultHandler) viewIntent
                else Intent.createChooser(viewIntent, "باز کردن فایل")
            )
        } catch (error: Exception) {
            wifiStatus = "برنامه‌ای برای بازکردن این نوع فایل پیدا نشد: ${error.message ?: "خطا"}"
        }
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
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        sendJob?.cancel()
        try { activeWifiSocket?.close() } catch (_: Exception) { }
        try { activeWifiSendSocket?.close() } catch (_: Exception) { }
        stopWifiReceiving()
        super.onDestroy()
    }
}
