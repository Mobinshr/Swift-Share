package com.swiftshare.android

import android.Manifest
import android.annotation.SuppressLint
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothServerSocket
import android.bluetooth.BluetoothSocket
import android.content.BroadcastReceiver
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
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
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.security.MessageDigest
import java.util.UUID

private val SERVICE_UUID: UUID = UUID.fromString("A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122")
private const val MINIMUM_FREE_SPACE = 16L * 1024L * 1024L

private data class PairedDevice(val device: BluetoothDevice, val name: String, val address: String)
private data class PreparedTransferFile(val file: File, val name: String, val size: Long, val sha256: ByteArray)


private const val UPDATE_PREFS = "swift_share_update"
private const val APP_PREFS = "swift_share_preferences"
private const val LANGUAGE_KEY = "language"
private const val AUTO_CHECK_UPDATES_KEY = "auto_check_updates"
private const val PENDING_UPDATE_VERSION = "pending_update_version"
private const val UPDATE_APK_FILE = "swift-share-update.apk"

private fun uiText(language: String, fa: String, en: String): String =
    if (language == "en") en else fa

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
    private val pairedDevices = mutableStateListOf<PairedDevice>()
    private var selectedAddress by mutableStateOf("")
    private var status by mutableStateOf("در حال آماده‌سازی بلوتوث")
    private var progress by mutableFloatStateOf(0f)
    private var language by mutableStateOf("fa")
    private var autoCheckUpdates by mutableStateOf(false)
    private var showSettings by mutableStateOf(false)
    private var receiving by mutableStateOf(false)
    private var history by mutableStateOf("هنوز انتقالی انجام نشده است")
    private var incomingDeviceName by mutableStateOf<String?>(null)
    private var incomingApproval: CompletableDeferred<Boolean>? = null
    private var updateStatus by mutableStateOf("نسخه فعلی: ${BuildConfig.VERSION_NAME}")
    private var updateBusy by mutableStateOf(false)
    private var updateRetryAvailable by mutableStateOf(false)
    private var updateProgress by mutableFloatStateOf(0f)
    private var downloadedApk by mutableStateOf<File?>(null)
    private var serverSocket: BluetoothServerSocket? = null
    private var activeReceiveSocket: BluetoothSocket? = null
    private var activeSendSocket: BluetoothSocket? = null
    private var receiveJob: Job? = null

    private val permissionRequest =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) refreshPairedDevices()
            else status = "برای استفاده از بلوتوث، مجوز اتصال لازم است."
        }
    private val filePicker =
        registerForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
            if (uri != null) sendFile(uri)
        }

    private val bluetoothAdapter: BluetoothAdapter?
        @SuppressLint("MissingPermission")
        get() = getSystemService(BluetoothManager::class.java)?.adapter

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        cleanupInstalledUpdate(this)
        val appPreferences = getSharedPreferences(APP_PREFS, MODE_PRIVATE)
        language = appPreferences.getString(LANGUAGE_KEY, "fa")?.takeIf { it == "en" } ?: "fa"
        autoCheckUpdates = appPreferences.getBoolean(AUTO_CHECK_UPDATES_KEY, false)
        setContent {
            MaterialTheme(colorScheme = darkColorScheme(
                primary = Color(0xFF63A7FF),
                secondary = Color(0xFF8DD9C5),
                background = Color(0xFF0B1220),
                surface = Color(0xFF172235)
            )) {
                Surface(Modifier.fillMaxSize(), color = Color(0xFF0B1220)) {
                    MainScreen(
                        devices = pairedDevices,
                        selectedAddress = selectedAddress,
                        status = status,
                        progress = progress,
                        receiving = receiving,
                        history = history,
                        incomingDeviceName = incomingDeviceName,
                        updateStatus = updateStatus,
                        updateBusy = updateBusy,
                        retryAvailable = updateRetryAvailable,
                        updateProgress = updateProgress,
                        hasDownloadedUpdate = downloadedApk?.exists() == true,
                        language = language,
                        autoCheckUpdates = autoCheckUpdates,
                        showSettings = showSettings,
                        onRefresh = { refreshPairedDevices() },
                        onSelect = { selectedAddress = it },
                        onSend = { chooseFile() },
                        onReceive = { toggleReceiving() },
                        onAcceptIncoming = { answerIncoming(true) },
                        onRejectIncoming = { answerIncoming(false) },
                        onCheckUpdates = { checkForUpdates() },
                        onInstallUpdate = { installDownloadedUpdate() },
                        onOpenSettings = { showSettings = true },
                        onCloseSettings = { showSettings = false },
                        onLanguageChange = { selected ->
                            language = if (selected == "en") "en" else "fa"
                            appPreferences.edit().putString(LANGUAGE_KEY, language).apply()
                        },
                        onAutoCheckUpdatesChange = { enabled ->
                            autoCheckUpdates = enabled
                            appPreferences.edit().putBoolean(AUTO_CHECK_UPDATES_KEY, enabled).apply()
                        }
                    )
                }
            }
        }
        refreshPairedDevices()
        if (autoCheckUpdates) checkForUpdates()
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
        withBluetoothPermission {
            val adapter = bluetoothAdapter
            if (adapter == null) {
                status = uiText(language, "این دستگاه از بلوتوث پشتیبانی نمی‌کند.", "This device does not support Bluetooth.")
                return@withBluetoothPermission
            }
            if (!adapter.isEnabled) {
                status = uiText(language, "بلوتوث خاموش است؛ آن را از تنظیمات روشن کنید.", "Bluetooth is off. Turn it on in Settings.")
                pairedDevices.clear()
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
                    uiText(language, "دستگاه جفت‌شده‌ای پیدا نشد؛ ابتدا از تنظیمات بلوتوث Pair کنید.", "No paired devices found. Pair a device in Bluetooth settings first.")
                else uiText(language, "بلوتوث آماده است · ", "Bluetooth ready · ") + found.size + uiText(language, " دستگاه جفت‌شده", " paired devices")
            }
        }
    }

    private fun chooseFile() {
        if (selectedAddress.isBlank()) {
            status = uiText(language, "ابتدا یک دستگاه جفت‌شده را انتخاب کنید.", "Select a paired device first.")
            return
        }
        filePicker.launch(arrayOf("*/*"))
    }

    @SuppressLint("MissingPermission")
    private fun sendFile(uri: Uri) {
        val target = pairedDevices.firstOrNull { it.address == selectedAddress } ?: return
        lifecycleScope.launch {
            progress = 0f
            status = uiText(language, "آماده‌سازی امن فایل برای ارسال…", "Preparing file for secure transfer…")
            var prepared: PreparedTransferFile? = null
            var socket: BluetoothSocket? = null
            try {
                val preparedFile = withContext(Dispatchers.IO) { prepareTransferFile(uri) }
                prepared = preparedFile
                status = uiText(language, "در حال اتصال امن به ", "Connecting securely to ") + target.name + "…"
                val connectedSocket = target.device.createRfcommSocketToServiceRecord(SERVICE_UUID)
                socket = connectedSocket
                activeSendSocket = connectedSocket
                withContext(Dispatchers.IO) {
                    connectedSocket.connect()
                    val output = DataOutputStream(BufferedOutputStream(connectedSocket.outputStream))
                    TransferProtocol.writeHeader(output, preparedFile.name, preparedFile.size, preparedFile.sha256)

                    val secondDigest = MessageDigest.getInstance("SHA-256")
                    FileInputStream(preparedFile.file).use { input ->
                        val buffer = ByteArray(64 * 1024)
                        var sent = 0L
                        val progressLimiter = ProgressUpdateLimiter()
                        while (true) {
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
                    val acknowledgement = DataInputStream(BufferedInputStream(connectedSocket.inputStream)).readUnsignedByte()
                    check(acknowledgement == TransferProtocol.ACK_OK) {
                        "دستگاه مقصد صحت فایل را تأیید نکرد."
                    }
                }
                progress = 1f
                status = uiText(language, "انتقال کامل شد و صحت فایل در مقصد تأیید شد.", "Transfer complete. The receiver verified the file.")
                history = "ارسال " + (prepared?.name ?: "فایل") + " به " + target.name
            } catch (error: Exception) {
                if (error is CancellationException) throw error
                status = "ارسال ناموفق بود: " + (error.message ?: "خطای بلوتوث")
            } finally {
                try { socket?.close() } catch (_: Exception) { }
                activeSendSocket = null
                prepared?.file?.delete()
            }
        }
    }

    private fun prepareTransferFile(uri: Uri): PreparedTransferFile {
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

        val temp = File.createTempFile("swift-share-send-", ".tmp", cacheDir)
        try {
            val digest = MessageDigest.getInstance("SHA-256")
            var total = 0L
            contentResolver.openInputStream(uri).use { input ->
                requireNotNull(input) { "فایل قابل خواندن نیست." }
                FileOutputStream(temp).use { output ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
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
            return PreparedTransferFile(
                temp,
                TransferProtocol.sanitizeFileName(name),
                total,
                digest.digest()
            )
        } catch (error: Exception) {
            temp.delete()
            throw error
        }
    }

    @SuppressLint("MissingPermission")
    private fun toggleReceiving() {
        if (receiving) stopReceiving() else withBluetoothPermission { startReceiving() }
    }

    @SuppressLint("MissingPermission")
    private fun startReceiving() {
        val adapter = bluetoothAdapter
        if (adapter == null || !adapter.isEnabled) {
            status = "ابتدا بلوتوث را از تنظیمات روشن کنید."
            return
        }
        receiving = true
        progress = 0f
        status = uiText(language, "در انتظار اتصال دستگاه جفت‌شده…", "Waiting for a paired device…")
        receiveJob = lifecycleScope.launch {
            var server: BluetoothServerSocket? = null
            try {
                val listeningServer = withContext(Dispatchers.IO) {
                    adapter.listenUsingRfcommWithServiceRecord(uiText(language, "Swift Share", "Swift Share"), SERVICE_UUID)
                }
                server = listeningServer
                serverSocket = listeningServer
                while (isActive) {
                    val socket = withContext(Dispatchers.IO) { listeningServer.accept() }
                    activeReceiveSocket = socket
                    try {
                        val remote = socket.remoteDevice
                        if (remote.bondState != BluetoothDevice.BOND_BONDED) {
                            status = uiText(language, "اتصال دستگاه جفت‌نشده رد شد.", "Connection from an unpaired device was rejected.")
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
                        status = uiText(language, "در حال دریافت و بررسی صحت فایل…", "Receiving and verifying file…")
                        withContext(Dispatchers.IO) { receiveOneFile(socket) }
                    } finally {
                        activeReceiveSocket = null
                        try { socket.close() } catch (_: Exception) { }
                    }
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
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

    private suspend fun receiveOneFile(socket: BluetoothSocket) {
        val input = DataInputStream(BufferedInputStream(socket.inputStream))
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
            val acknowledgement = DataOutputStream(BufferedOutputStream(socket.outputStream))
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
        status = uiText(language, "دریافت متوقف شد.", "Receiving stopped.")
    }

    private fun checkForUpdates() {
        if (updateBusy) return
        lifecycleScope.launch {
            updateBusy = true
            updateRetryAvailable = false
            updateProgress = 0f
            updateStatus = uiText(language, "در حال بررسی نسخه جدید در گیت‌هاب…", "Checking GitHub for updates…")
            try {
                val update = withContext(Dispatchers.IO) {
                    UpdateManager.checkForUpdate(BuildConfig.VERSION_NAME)
                }
                if (update == null) {
                    updateStatus = uiText(language, "برنامه به‌روز است · نسخه ${BuildConfig.VERSION_NAME}", "App is up to date · version ${BuildConfig.VERSION_NAME}")
                    downloadedApk = null
                    updateRetryAvailable = false
                } else {
                    updateStatus = uiText(language, "نسخه ${update.version} موجود است؛ در حال دریافت و بررسی فایل…", "Version ${update.version} is available; downloading and verifying…")
                    val apk = withContext(Dispatchers.IO) {
                        UpdateManager.downloadVerified(
                            update,
                            File(cacheDir, "swift-share-update.apk")
                        ) { value ->
                            runOnUiThread { updateProgress = value }
                        }
                    }
                    downloadedApk = apk
                    updateRetryAvailable = false
                    getSharedPreferences(UPDATE_PREFS, MODE_PRIVATE).edit()
                        .putString(PENDING_UPDATE_VERSION, update.version)
                        .apply()
                    updateStatus = uiText(language, "نسخه ${update.version} آماده نصب است. ${update.notes.take(140)}", "Version ${update.version} is ready to install. ${update.notes.take(140)}")
                }
            } catch (error: Exception) {
                updateRetryAvailable = true
                updateStatus = "بررسی یا دریافت به‌روزرسانی ناموفق بود: " +
                    (error.message ?: "خطای شبکه")
            } finally {
                updateBusy = false
            }
        }
    }

    private fun installDownloadedUpdate() {
        val apk = downloadedApk
        if (apk == null || !apk.exists()) {
            updateStatus = uiText(language, "ابتدا به‌روزرسانی را بررسی و دریافت کنید.", "Check for and download an update first.")
            return
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !packageManager.canRequestPackageInstalls()) {
            updateStatus = uiText(language, "اجازه نصب از این منبع را فعال کنید، سپس دوباره نصب را بزنید.", "Allow installs from this source, then try again.")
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

    override fun onDestroy() {
        try { activeSendSocket?.close() } catch (_: Exception) { }
        stopReceiving()
        super.onDestroy()
    }
}

@androidx.compose.runtime.Composable
private fun MainScreen(
    devices: List<PairedDevice>,
    selectedAddress: String,
    status: String,
    progress: Float,
    receiving: Boolean,
    history: String,
    incomingDeviceName: String?,
    updateStatus: String,
    updateBusy: Boolean,
    retryAvailable: Boolean,
    updateProgress: Float,
    hasDownloadedUpdate: Boolean,
    language: String,
    autoCheckUpdates: Boolean,
    showSettings: Boolean,
    onRefresh: () -> Unit,
    onSelect: (String) -> Unit,
    onSend: () -> Unit,
    onReceive: () -> Unit,
    onAcceptIncoming: () -> Unit,
    onRejectIncoming: () -> Unit,
    onCheckUpdates: () -> Unit,
    onInstallUpdate: () -> Unit,
    onOpenSettings: () -> Unit,
    onCloseSettings: () -> Unit,
    onLanguageChange: (String) -> Unit,
    onAutoCheckUpdatesChange: (Boolean) -> Unit
) {
    val panel = Color(0xFF17263D)
    val panelSoft = Color(0xFF1B304B)
    val muted = Color(0xFFA9B9CE)
    val blue = Color(0xFF69B4FF)
    val mint = Color(0xFF79DFC5)

    LazyColumn(
        modifier = Modifier.fillMaxSize().padding(horizontal = 18.dp),
        contentPadding = PaddingValues(top = 22.dp, bottom = 28.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Card(
                    modifier = Modifier.size(54.dp),
                    shape = RoundedCornerShape(17.dp),
                    colors = CardDefaults.cardColors(containerColor = Color(0xFF24518A))
                ) {
                    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                        Text("S", color = Color.White, style = MaterialTheme.typography.headlineMedium)
                    }
                }
                Column(Modifier.weight(1f).padding(start = 13.dp)) {
                    Text(uiText(language, "Swift Share", "Swift Share"), color = Color.White, style = MaterialTheme.typography.headlineMedium)
                    Text(uiText(language, "ارسال و دریافت مستقیم فایل", "Direct file transfer"), color = muted, style = MaterialTheme.typography.bodySmall)
                }
                Card(
                    shape = RoundedCornerShape(50),
                    colors = CardDefaults.cardColors(containerColor = Color(0xFF183C43))
                ) {
                    Text(
                        "BLUETOOTH",
                        modifier = Modifier.padding(horizontal = 10.dp, vertical = 7.dp),
                        color = mint,
                        style = MaterialTheme.typography.labelSmall
                    )
                }
            }
        }

        item {
            Card(
                modifier = Modifier.fillMaxWidth(),
                shape = RoundedCornerShape(22.dp),
                colors = CardDefaults.cardColors(containerColor = panel)
            ) {
                Column(
                    Modifier.padding(17.dp),
                    verticalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text(uiText(language, "وضعیت ارتباط", "Connection status"), color = mint, style = MaterialTheme.typography.titleMedium)
                            Text(status, color = Color.White, style = MaterialTheme.typography.bodyMedium)
                        }
                        Card(
                            shape = RoundedCornerShape(12.dp),
                            colors = CardDefaults.cardColors(containerColor = panelSoft)
                        ) {
                            Text(
                                if (receiving) uiText(language, "در حال دریافت", "Receiving") else uiText(language, "Swift Share", "Swift Share"),
                                modifier = Modifier.padding(horizontal = 10.dp, vertical = 8.dp),
                                color = if (receiving) mint else blue,
                                style = MaterialTheme.typography.labelMedium
                            )
                        }
                    }
                    LinearProgressIndicator(
                        progress = progress,
                        modifier = Modifier.fillMaxWidth(),
                        color = blue,
                        trackColor = Color(0xFF30445F)
                    )
                }
            }
        }

        item {
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Card(
                    modifier = Modifier.weight(1f),
                    shape = RoundedCornerShape(19.dp),
                    colors = CardDefaults.cardColors(containerColor = Color(0xFF172D48))
                ) {
                    Column(Modifier.padding(13.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(uiText(language, "ارسال فایل", "Send files"), color = Color.White, style = MaterialTheme.typography.titleMedium)
                        Text(uiText(language, "یک دستگاه جفت‌شده را انتخاب کنید.", "Select a paired device."), color = muted, style = MaterialTheme.typography.bodySmall)
                        Button(
                            onClick = onSend,
                            enabled = selectedAddress.isNotBlank(),
                            modifier = Modifier.fillMaxWidth(),
                            shape = RoundedCornerShape(12.dp),
                            colors = ButtonDefaults.buttonColors(
                                containerColor = blue,
                                contentColor = Color(0xFF071629)
                            )
                        ) {
                            Text(uiText(language, "انتخاب و ارسال", "Choose and send"))
                        }
                    }
                }
                Card(
                    modifier = Modifier.weight(1f),
                    shape = RoundedCornerShape(19.dp),
                    colors = CardDefaults.cardColors(containerColor = Color(0xFF17343A))
                ) {
                    Column(Modifier.padding(13.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(uiText(language, "دریافت فایل", "Receive files"), color = Color.White, style = MaterialTheme.typography.titleMedium)
                        Text(uiText(language, "دریافت را روشن یا متوقف کنید.", "Start or stop receiving."), color = muted, style = MaterialTheme.typography.bodySmall)
                        Button(
                            onClick = onReceive,
                            modifier = Modifier.fillMaxWidth(),
                            shape = RoundedCornerShape(12.dp),
                            colors = ButtonDefaults.buttonColors(
                                containerColor = mint,
                                contentColor = Color(0xFF09201D)
                            )
                        ) {
                            Text(if (receiving) uiText(language, "توقف دریافت", "Stop receiving") else uiText(language, "شروع دریافت", "Start receiving"))
                        }
                    }
                }
            }
        }

        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text(uiText(language, "دستگاه‌های جفت‌شده", "Paired devices"), color = Color.White, style = MaterialTheme.typography.titleLarge)
                    Text(uiText(language, "گوشی و رایانه را از تنظیمات بلوتوث Pair کنید.", "Pair your phone and PC in Bluetooth settings."), color = muted, style = MaterialTheme.typography.bodySmall)
                }
                TextButton(onClick = onRefresh) {
                    Text(uiText(language, "تازه‌سازی", "Refresh"), color = blue)
                }
            }
        }

        if (devices.isEmpty()) {
            item {
                Card(
                    modifier = Modifier.fillMaxWidth(),
                    shape = RoundedCornerShape(17.dp),
                    colors = CardDefaults.cardColors(containerColor = panel)
                ) {
                    Column(
                        Modifier.fillMaxWidth().padding(18.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(5.dp)
                    ) {
                        Text(uiText(language, "هنوز دستگاهی متصل نشده", "No paired devices yet"), color = Color.White, style = MaterialTheme.typography.titleMedium)
                        Text(uiText(language, "پس از Pair کردن دستگاه‌ها، اینجا نمایش داده می‌شوند.", "Paired devices will appear here."), color = muted, style = MaterialTheme.typography.bodySmall)
                    }
                }
            }
        } else {
            items(devices, key = { it.address }) { item ->
                Card(
                    modifier = Modifier.fillMaxWidth(),
                    onClick = { onSelect(item.address) },
                    shape = RoundedCornerShape(15.dp),
                    colors = CardDefaults.cardColors(
                        containerColor = if (selectedAddress == item.address) Color(0xFF244A72) else panel
                    )
                ) {
                    Row(
                        Modifier.fillMaxWidth().padding(horizontal = 15.dp, vertical = 13.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(Modifier.weight(1f)) {
                            Text(item.name, color = Color.White, style = MaterialTheme.typography.titleSmall)
                            Text(item.address, color = muted, style = MaterialTheme.typography.bodySmall)
                        }
                        Text(
                            if (selectedAddress == item.address) uiText(language, "انتخاب‌شده", "Selected") else uiText(language, "انتخاب", "Select"),
                            color = if (selectedAddress == item.address) mint else blue,
                            style = MaterialTheme.typography.labelSmall
                        )
                    }
                }
            }
        }

        item {
            Card(
                modifier = Modifier.fillMaxWidth(),
                shape = RoundedCornerShape(18.dp),
                colors = CardDefaults.cardColors(containerColor = panel)
            ) {
                Column(Modifier.padding(15.dp), verticalArrangement = Arrangement.spacedBy(7.dp)) {
                    Text(uiText(language, "آخرین فعالیت", "Recent activity"), color = Color.White, style = MaterialTheme.typography.titleSmall)
                    Text(history, color = muted, style = MaterialTheme.typography.bodySmall)
                }
            }
        }

        item {
            Card(
                modifier = Modifier.fillMaxWidth(),
                shape = RoundedCornerShape(18.dp),
                colors = CardDefaults.cardColors(containerColor = panel)
            ) {
                Column(Modifier.padding(15.dp), verticalArrangement = Arrangement.spacedBy(9.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(uiText(language, "به‌روزرسانی برنامه", "App updates"), color = Color.White, style = MaterialTheme.typography.titleMedium)
                        Spacer(Modifier.weight(1f))
                        Text("UPDATE", color = blue, style = MaterialTheme.typography.labelSmall)
                    }
                    Text(updateStatus, color = muted, style = MaterialTheme.typography.bodySmall)
                    if (updateBusy) {
                        LinearProgressIndicator(
                            progress = updateProgress,
                            modifier = Modifier.fillMaxWidth(),
                            color = blue,
                            trackColor = Color(0xFF30445F)
                        )
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = onCheckUpdates,
                            enabled = !updateBusy,
                            modifier = Modifier.weight(1f),
                            shape = RoundedCornerShape(12.dp),
                            colors = ButtonDefaults.buttonColors(containerColor = panelSoft, contentColor = Color.White)
                        ) {
                            Text(if (updateBusy) uiText(language, "در حال بررسی…", "Checking…") else if (retryAvailable) uiText(language, "تلاش دوباره", "Retry") else uiText(language, "بررسی نسخه", "Check for updates"))
                        }
                        if (hasDownloadedUpdate) {
                            Button(
                                onClick = onInstallUpdate,
                                modifier = Modifier.weight(1f),
                                shape = RoundedCornerShape(12.dp),
                                colors = ButtonDefaults.buttonColors(containerColor = mint, contentColor = Color(0xFF09201D))
                            ) {
                                Text(uiText(language, "نصب نسخه جدید", "Install update"))
                            }
                        }
                    }
                }
            }
        }
    }

    if (incomingDeviceName != null) {
        AlertDialog(
            onDismissRequest = onRejectIncoming,
            title = { Text(uiText(language, "درخواست دریافت فایل", "Incoming transfer")) },
            text = {
                Text(
                    if (language == "en")
                        "$incomingDeviceName wants to send you a file. Accept only if you trust this device."
                    else
                        "$incomingDeviceName می‌خواهد برای شما فایل بفرستد. فقط درصورتی دریافت را تأیید کنید که به این دستگاه اعتماد دارید."
                )
            },
            confirmButton = {
                TextButton(onClick = onAcceptIncoming) { Text(uiText(language, "تأیید دریافت", "Accept")) }
            },
            dismissButton = {
                TextButton(onClick = onRejectIncoming) { Text(uiText(language, "رد درخواست", "Reject")) }
            }
        )
    }

    if (showSettings) {
        AlertDialog(
            onDismissRequest = onCloseSettings,
            title = { Text(uiText(language, "تنظیمات", "Settings")) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text(uiText(language, "زبان برنامه", "App language"), color = Color.White)
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        TextButton(onClick = { onLanguageChange("fa") }) {
                            Text(if (language == "fa") "✓ فارسی" else "فارسی")
                        }
                        TextButton(onClick = { onLanguageChange("en") }) {
                            Text(if (language == "en") "✓ English" else "English")
                        }
                    }
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text(uiText(language, "بررسی خودکار به‌روزرسانی", "Check for updates automatically"), color = Color.White)
                            Text(
                                uiText(language, "هنگام بازشدن برنامه نسخهٔ جدید بررسی می‌شود.", "Check for a new version when the app opens."),
                                color = muted,
                                style = MaterialTheme.typography.bodySmall
                            )
                        }
                        Switch(
                            checked = autoCheckUpdates,
                            onCheckedChange = onAutoCheckUpdatesChange
                        )
                    }
                    Text(
                        uiText(language, "محل دریافت فایل‌ها: Downloads/Swift Share", "Received files folder: Downloads/Swift Share"),
                        color = muted,
                        style = MaterialTheme.typography.bodySmall
                    )
                    Text(
                        uiText(language, "تأیید دریافت از دستگاه مقابل همیشه فعال است.", "Incoming transfers always require your approval."),
                        color = muted,
                        style = MaterialTheme.typography.bodySmall
                    )
                }
            },
            confirmButton = {
                TextButton(onClick = onCloseSettings) { Text(uiText(language, "بستن", "Done")) }
            }
        )
    }
}
