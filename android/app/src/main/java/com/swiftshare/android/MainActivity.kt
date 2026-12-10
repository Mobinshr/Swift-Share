package com.swiftshare.android

import android.Manifest
import android.annotation.SuppressLint
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothServerSocket
import android.bluetooth.BluetoothSocket
import android.content.ContentValues
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.provider.MediaStore
import android.provider.OpenableColumns
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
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
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.io.FileOutputStream
import java.io.InputStream
import java.util.UUID

private val SERVICE_UUID: UUID = UUID.fromString("A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122")
private const val PROTOCOL_VERSION = 1
private const val ACK_OK = 0x06
private const val MAX_FILE_SIZE = 107374182400L

private data class PairedDevice(val device: BluetoothDevice, val name: String, val address: String)

class MainActivity : ComponentActivity() {
    private val pairedDevices = mutableStateListOf<PairedDevice>()
    private var selectedAddress by mutableStateOf("")
    private var status by mutableStateOf("در حال آماده‌سازی بلوتوث")
    private var progress by mutableFloatStateOf(0f)
    private var receiving by mutableStateOf(false)
    private var history by mutableStateOf("هنوز انتقالی انجام نشده است")
    private var serverSocket: BluetoothServerSocket? = null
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
                        onRefresh = { refreshPairedDevices() },
                        onSelect = { selectedAddress = it },
                        onSend = { chooseFile() },
                        onReceive = { toggleReceiving() }
                    )
                }
            }
        }
        refreshPairedDevices()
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
                status = "این دستگاه از بلوتوث پشتیبانی نمی‌کند."
                return@withBluetoothPermission
            }
            if (!adapter.isEnabled) {
                status = "بلوتوث خاموش است؛ آن را از تنظیمات روشن کنید."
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
                    "دستگاه جفت‌شده‌ای پیدا نشد؛ ابتدا از تنظیمات بلوتوث Pair کنید."
                else "بلوتوث آماده است · " + found.size + " دستگاه جفت‌شده"
            }
        }
    }

    private fun chooseFile() {
        if (selectedAddress.isBlank()) {
            status = "ابتدا یک دستگاه جفت‌شده را انتخاب کنید."
            return
        }
        filePicker.launch(arrayOf("*/*"))
    }

    @SuppressLint("MissingPermission")
    private fun sendFile(uri: Uri) {
        val target = pairedDevices.firstOrNull { it.address == selectedAddress } ?: return
        lifecycleScope.launch {
            progress = 0f
            status = "در حال اتصال به " + target.name + "…"
            try {
                withContext(Dispatchers.IO) {
                    val details = readFileDetails(uri)
                    val socket = target.device.createRfcommSocketToServiceRecord(SERVICE_UUID)
                    try {
                        socket.connect()
                        val output = DataOutputStream(BufferedOutputStream(socket.outputStream))
                        val nameBytes = details.first.toByteArray(Charsets.UTF_8)
                        require(nameBytes.isNotEmpty() && nameBytes.size <= 255) {
                            "نام فایل بیش از حد طولانی است."
                        }
                        require(details.second in 0..MAX_FILE_SIZE) { "اندازه فایل پشتیبانی نمی‌شود." }
                        output.write(byteArrayOf(83, 87, 70, 84))
                        output.writeInt(PROTOCOL_VERSION)
                        output.writeLong(details.second)
                        output.writeInt(nameBytes.size)
                        output.write(nameBytes)

                        contentResolver.openInputStream(uri).use { input ->
                            requireNotNull(input) { "فایل قابل خواندن نیست." }
                            copyWithProgress(input, output, details.second)
                        }
                        output.flush()
                        val acknowledgement = DataInputStream(socket.inputStream).readUnsignedByte()
                        check(acknowledgement == ACK_OK) { "دستگاه مقصد انتقال را تأیید نکرد." }
                    } finally {
                        socket.close()
                    }
                }
                progress = 1f
                status = "انتقال با موفقیت تأیید شد."
                history = "ارسال فایل به " + target.name
            } catch (error: Exception) {
                status = "ارسال ناموفق بود: " + (error.message ?: "خطای بلوتوث")
            }
        }
    }

    private fun readFileDetails(uri: Uri): Pair<String, Long> {
        var name = "shared-file"
        var size = -1L
        contentResolver.query(
            uri,
            arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE),
            null, null, null
        )?.use { cursor ->
            if (cursor.moveToFirst()) {
                val nameIndex = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                val sizeIndex = cursor.getColumnIndex(OpenableColumns.SIZE)
                if (nameIndex >= 0) name = cursor.getString(nameIndex) ?: name
                if (sizeIndex >= 0 && !cursor.isNull(sizeIndex)) size = cursor.getLong(sizeIndex)
            }
        }
        if (size < 0) {
            val temp = File.createTempFile("swift-share-", ".tmp", cacheDir)
            contentResolver.openInputStream(uri).use { input ->
                requireNotNull(input) { "فایل قابل خواندن نیست." }
                FileOutputStream(temp).use { output -> input.copyTo(output) }
            }
            size = temp.length()
            temp.delete()
        }
        return sanitizeName(name) to size
    }

    private fun copyWithProgress(input: InputStream, output: DataOutputStream, total: Long) {
        val buffer = ByteArray(64 * 1024)
        var copied = 0L
        while (true) {
            val count = input.read(buffer)
            if (count < 0) break
            output.write(buffer, 0, count)
            copied += count
            val value = if (total == 0L) 1f else (copied.toDouble() / total).toFloat().coerceIn(0f, 1f)
            runOnUiThread { progress = value }
        }
        check(copied == total) { "اندازه فایل در زمان ارسال تغییر کرد." }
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
        status = "در انتظار اتصال دستگاه جفت‌شده…"
        receiveJob = lifecycleScope.launch {
            try {
                val server = withContext(Dispatchers.IO) {
                    adapter.listenUsingRfcommWithServiceRecord("Swift Share", SERVICE_UUID)
                }
                serverSocket = server
                while (isActive) {
                    val socket = withContext(Dispatchers.IO) { server.accept() }
                    withContext(Dispatchers.IO) {
                        socket.use { receiveOneFile(it) }
                    }
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (error: Exception) {
                if (receiving) status = "دریافت متوقف شد: " + (error.message ?: "خطای بلوتوث")
            } finally {
                serverSocket?.close()
                serverSocket = null
                receiving = false
            }
        }
    }

    private suspend fun receiveOneFile(socket: BluetoothSocket) {
        val input = DataInputStream(BufferedInputStream(socket.inputStream))
        val magic = ByteArray(4)
        input.readFully(magic)
        require(magic.contentEquals(byteArrayOf(83, 87, 70, 84))) { "شناسه پروتکل نامعتبر است." }
        require(input.readInt() == PROTOCOL_VERSION) { "نسخه پروتکل پشتیبانی نمی‌شود." }
        val size = input.readLong()
        require(size in 0..MAX_FILE_SIZE) { "اندازه فایل نامعتبر است." }
        val nameLength = input.readInt()
        require(nameLength in 1..255) { "نام فایل نامعتبر است." }
        val nameBytes = ByteArray(nameLength)
        input.readFully(nameBytes)
        val fileName = sanitizeName(String(nameBytes, Charsets.UTF_8))

        val values = ContentValues().apply {
            put(MediaStore.Downloads.DISPLAY_NAME, fileName)
            put(MediaStore.Downloads.MIME_TYPE, "application/octet-stream")
            put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Swift Share")
            put(MediaStore.Downloads.IS_PENDING, 1)
        }
        val destination = contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
            ?: throw IllegalStateException("ساخت فایل مقصد ناموفق بود.")
        try {
            contentResolver.openOutputStream(destination).use { output ->
                requireNotNull(output) { "مسیر ذخیره‌سازی در دسترس نیست." }
                val buffer = ByteArray(64 * 1024)
                var received = 0L
                while (received < size) {
                    val wanted = minOf(buffer.size.toLong(), size - received).toInt()
                    val count = input.read(buffer, 0, wanted)
                    if (count < 0) throw IllegalStateException("ارتباط پیش از پایان فایل قطع شد.")
                    output.write(buffer, 0, count)
                    received += count
                    val value = if (size == 0L) 1f else (received.toDouble() / size).toFloat()
                    withContext(Dispatchers.Main) { progress = value }
                }
                output.flush()
            }
            val completed = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
            contentResolver.update(destination, completed, null, null)
            DataOutputStream(BufferedOutputStream(socket.outputStream)).use { ack ->
                ack.writeByte(ACK_OK)
                ack.flush()
            }
            withContext(Dispatchers.Main) {
                progress = 1f
                history = "دریافت فایل: " + fileName
                status = "فایل در Downloads/Swift Share ذخیره شد."
            }
        } catch (error: Exception) {
            contentResolver.delete(destination, null, null)
            throw error
        }
    }

    private fun stopReceiving() {
        receiving = false
        receiveJob?.cancel()
        receiveJob = null
        try { serverSocket?.close() } catch (_: Exception) { }
        serverSocket = null
        status = "دریافت متوقف شد."
    }

    override fun onDestroy() {
        stopReceiving()
        super.onDestroy()
    }
}

private fun sanitizeName(value: String): String {
    val cleaned = value.substringAfterLast('/').substringAfterLast('\\')
        .filter { it.code >= 32 && it !in "<>:\u0022/\\|?*" }
        .trim()
        .take(180)
    return cleaned.ifBlank { "received-file" }
}

@androidx.compose.runtime.Composable
private fun MainScreen(
    devices: List<PairedDevice>,
    selectedAddress: String,
    status: String,
    progress: Float,
    receiving: Boolean,
    history: String,
    onRefresh: () -> Unit,
    onSelect: (String) -> Unit,
    onSend: () -> Unit,
    onReceive: () -> Unit
) {
    Column(
        modifier = Modifier.fillMaxSize().padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        Text("Swift Share", style = MaterialTheme.typography.headlineLarge, color = Color.White)
        Text("انتقال سریع فایل با Bluetooth Classic", color = Color(0xFFA8B7CC))
        Card(
            colors = CardDefaults.cardColors(containerColor = Color(0xFF172235)),
            shape = RoundedCornerShape(18.dp),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text("وضعیت اتصال", color = Color(0xFF8DD9C5), style = MaterialTheme.typography.titleMedium)
                Text(status, color = Color.White)
                LinearProgressIndicator(
                    progress = progress,
                    modifier = Modifier.fillMaxWidth(),
                    color = Color(0xFF63A7FF),
                    trackColor = Color(0xFF314158)
                )
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Button(onClick = onRefresh, modifier = Modifier.weight(1f)) { Text("به‌روزرسانی دستگاه‌ها") }
            Button(onClick = onReceive, modifier = Modifier.weight(1f)) {
                Text(if (receiving) "توقف دریافت" else "آماده دریافت")
            }
        }
        Text("دستگاه‌های جفت‌شده", style = MaterialTheme.typography.titleLarge, color = Color.White)
        if (devices.isEmpty()) {
            Text("ابتدا گوشی و رایانه را از تنظیمات بلوتوث Pair کنید.", color = Color(0xFFA8B7CC))
        } else {
            LazyColumn(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                items(devices, key = { it.address }) { item ->
                    Card(
                        modifier = Modifier.fillMaxWidth(),
                        onClick = { onSelect(item.address) },
                        colors = CardDefaults.cardColors(
                            containerColor = if (selectedAddress == item.address) Color(0xFF24446B) else Color(0xFF172235)
                        )
                    ) {
                        Column(Modifier.padding(14.dp)) {
                            Text(item.name, color = Color.White, style = MaterialTheme.typography.titleMedium)
                            Text(item.address, color = Color(0xFFA8B7CC), style = MaterialTheme.typography.bodySmall)
                        }
                    }
                }
            }
        }
        Button(
            onClick = onSend,
            enabled = selectedAddress.isNotBlank(),
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) { Text("انتخاب فایل و ارسال") }
        Spacer(Modifier.height(2.dp))
        Text("آخرین فعالیت: " + history, color = Color(0xFFA8B7CC), style = MaterialTheme.typography.bodySmall)
    }
}
