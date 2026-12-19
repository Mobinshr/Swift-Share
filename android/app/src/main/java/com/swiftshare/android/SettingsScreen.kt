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

@androidx.compose.runtime.Composable
internal fun SettingsScreen(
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
        verticalArrangement = Arrangement.spacedBy(0.dp)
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
                            Text(label, color = SharePalette.Text, fontSize = 11.sp,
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
            fontSize = 11.sp,
            lineHeight = 15.sp
        )
        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(5.dp)) {
            TextButton(onClick = {
                entries = DiagnosticLogger.readRecent(100)
                summary = DiagnosticLogger.summary()
                feedback = "گزارش‌ها تازه‌سازی شدند"
            }) { Text("تازه‌سازی") }
            TextButton(onClick = {
                try {
                    val report = DiagnosticLogger.exportReportText()
                    val sendIntent = Intent(Intent.ACTION_SEND).apply {
                        type = "text/plain"
                        putExtra(Intent.EXTRA_SUBJECT, "Swift Share diagnostic report")
                        putExtra(Intent.EXTRA_TEXT, report)
                    }
                    context.startActivity(Intent.createChooser(sendIntent, "اشتراک گزارش Swift Share"))
                    feedback = "گزارش به‌صورت متن آمادهٔ ارسال است"
                } catch (error: Exception) {
                    DiagnosticLogger.error("Diagnostics", "Could not share diagnostic text report.", error)
                    feedback = "اشتراک گزارش ناموفق بود"
                }
            }) { Text("اشتراک متن") }
            TextButton(onClick = {
                try {
                    val clipboard = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                    clipboard.setPrimaryClip(
                        ClipData.newPlainText("Swift Share diagnostic report", DiagnosticLogger.exportReportText())
                    )
                    feedback = "گزارش کپی شد؛ آن را اینجا جای‌گذاری کن"
                } catch (error: Exception) {
                    DiagnosticLogger.error("Diagnostics", "Could not copy diagnostic report.", error)
                    feedback = "کپی گزارش ناموفق بود"
                }
            }) { Text("کپی گزارش") }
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
    Column(
        modifier = Modifier.fillMaxWidth().padding(vertical = 11.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(20.dp))
            Spacer(Modifier.size(9.dp))
            Text(title, color = SharePalette.Text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
        }
        content()
        Box(Modifier.fillMaxWidth().height(1.dp).background(SharePalette.SurfaceSoft))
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
    Column(
        modifier = Modifier.fillMaxWidth().padding(vertical = 11.dp),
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
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("به‌روزرسانی برنامه", color = SharePalette.Text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                Text("نسخهٔ " + version, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
        }
        Text(status, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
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
                    Text((progress.coerceIn(0f, 1f) * 100).toInt().toString() + "٪", color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall)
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
