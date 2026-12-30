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
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.expandVertically
import androidx.compose.animation.shrinkVertically
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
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
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.KeyboardArrowUp
import androidx.compose.material.icons.rounded.Tune
import androidx.compose.material.icons.Icons
import androidx.compose.foundation.shape.CircleShape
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
import androidx.compose.ui.platform.LocalView
import android.view.HapticFeedbackConstants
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
    updateBusy: Boolean,
    retryAvailable: Boolean,
    updateProgress: Float,
    hasDownloadedUpdate: Boolean,
    uiAnimationsEnabled: Boolean,
    hapticFeedbackEnabled: Boolean,
    keepScreenOnDuringTransfer: Boolean,
    snowEffectEnabled: Boolean,
    autoCheckUpdatesEnabled: Boolean,
    autoDeviceDiscoveryEnabled: Boolean,
    showTransferDetails: Boolean,
    autoOpenReceivedFiles: Boolean,
    snowfallIntensity: String,
    canManagePairedDevices: Boolean,
    onLanguageChange: (String) -> Unit,
    onBack: () -> Unit,
    onCheckUpdates: () -> Unit,
    onInstallUpdate: () -> Unit,
    onUiAnimationsChange: (Boolean) -> Unit,
    onHapticFeedbackChange: (Boolean) -> Unit,
    onKeepScreenOnChange: (Boolean) -> Unit,
    onSnowEffectChange: (Boolean) -> Unit,
    onAutoCheckUpdatesChange: (Boolean) -> Unit,
    onAutoDeviceDiscoveryChange: (Boolean) -> Unit,
    onShowTransferDetailsChange: (Boolean) -> Unit,
    onAutoOpenReceivedFilesChange: (Boolean) -> Unit,
    onSnowfallIntensityChange: (String) -> Unit,
    onDiscoverDevices: () -> Unit,
    onClearPairedDevices: () -> Unit
) {
    val context = LocalContext.current
    var pairedDevices by remember(context) { mutableStateOf(WifiPairingStore.all(context)) }
    var showClearPairedConfirmation by remember { mutableStateOf(false) }
    val installedVersion = remember(context) {
        runCatching {
            context.packageManager.getPackageInfo(context.packageName, 0).versionName
        }.getOrNull()?.takeIf { it.isNotBlank() } ?: "—"
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(0.dp)
    ) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Surface(
                    modifier = Modifier.size(42.dp).clip(CircleShape).softClickable(onClick = onBack),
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
                                .softClickable(onClick = { onLanguageChange(code) }),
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
            SettingsInfoPanel(if (language == "en") "General" else "عمومی", Icons.Rounded.Info) {
                PreferenceSwitchRow(
                    title = if (language == "en") "Automatic update checks" else "بررسی خودکار به‌روزرسانی‌ها",
                    description = if (language == "en") "Check for stable updates in the background" else "بررسی نسخه‌های پایدار در پس‌زمینه",
                    checked = autoCheckUpdatesEnabled,
                    onCheckedChange = onAutoCheckUpdatesChange
                )
            }
        }
        item {
            UpdatePanel(
                busy = updateBusy,
                retryAvailable = retryAvailable,
                progress = updateProgress,
                hasDownloadedUpdate = hasDownloadedUpdate,
                onCheck = onCheckUpdates,
                onInstall = onInstallUpdate
            )
        }
        item {
            SettingsInfoPanel(if (language == "en") "Connection and devices" else "اتصال و دستگاه‌ها", Icons.Rounded.Devices) {
                PreferenceSwitchRow(
                    title = if (language == "en") "Automatic device discovery" else "جست‌وجوی خودکار دستگاه‌ها",
                    description = if (language == "en") "Look for paired devices every 20 seconds while idle" else "هنگام بیکاری، هر ۲۰ ثانیه دستگاه‌های جفت‌شده را پیدا کن",
                    checked = autoDeviceDiscoveryEnabled,
                    onCheckedChange = onAutoDeviceDiscoveryChange
                )
                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End) {
                    SoftTextButton(onClick = onDiscoverDevices) {
                        Icon(Icons.Rounded.Search, contentDescription = null, modifier = Modifier.size(16.dp))
                        Spacer(Modifier.size(5.dp))
                        Text(if (language == "en") "Search now" else "جست‌وجوی دستی")
                    }
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
                        Text(if (language == "en") "Paired devices" else "دستگاه‌های جفت‌شده", color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
                        Text(
                            pairedDevices.size.toString() + if (language == "en") " saved device(s)" else " دستگاه ذخیره‌شده",
                            color = SharePalette.Muted,
                            style = MaterialTheme.typography.bodySmall
                        )
                    }
                    SoftTextButton(
                        onClick = { showClearPairedConfirmation = true },
                        enabled = canManagePairedDevices && pairedDevices.isNotEmpty()
                    ) { Text(if (language == "en") "Clear all" else "حذف همه") }
                }
            }
        }
        item {
            SettingsInfoPanel(if (language == "en") "File transfer" else "انتقال فایل", Icons.Rounded.Send) {
                PreferenceSwitchRow(
                    title = if (language == "en") "Show transfer details" else "نمایش جزئیات انتقال",
                    description = if (language == "en") "Show estimated time remaining while sending" else "نمایش زمان تقریبی باقی‌مانده هنگام ارسال",
                    checked = showTransferDetails,
                    onCheckedChange = onShowTransferDetailsChange
                )
                PreferenceSwitchRow(
                    title = if (language == "en") "Open received files automatically" else "بازکردن خودکار فایل دریافتی",
                    description = if (language == "en") "Open a received file with its default app after verification" else "پس از تأیید فایل دریافتی، آن را با برنامهٔ پیش‌فرض باز کن",
                    checked = autoOpenReceivedFiles,
                    onCheckedChange = onAutoOpenReceivedFilesChange
                )
            }
        }
        item {
            SettingsInfoPanel("تجربهٔ کاربری و نمایش", Icons.Rounded.Tune) {
                PreferenceSwitchRow(
                    title = "انیمیشن نرم دکمه‌ها",
                    description = "واکنش نرم هنگام لمس دکمه‌ها",
                    checked = uiAnimationsEnabled,
                    onCheckedChange = onUiAnimationsChange
                )
                PreferenceSwitchRow(
                    title = "بازخورد لمسی",
                    description = "لرزش کوتاه هنگام لمس گزینه‌ها",
                    checked = hapticFeedbackEnabled,
                    onCheckedChange = onHapticFeedbackChange
                )
                PreferenceSwitchRow(
                    title = "روشن ماندن صفحه هنگام انتقال",
                    description = "جلوگیری از خاموش شدن نمایشگر حین ارسال یا دریافت",
                    checked = keepScreenOnDuringTransfer,
                    onCheckedChange = onKeepScreenOnChange
                )
                PreferenceSwitchRow(
                    title = if (language == "en") "Interactive snowfall" else "بارش برف تعاملی",
                    description = if (language == "en") {
                        "Build as many snowballs as you like. Drag one anywhere across the app, then flick to throw it or release gently to make it burst at that spot. Swipe upward on the snow pile to clear it."
                    } else {
                        "هرچقدر می‌خواهی گلوله بساز؛ آن را به هر قسمت برنامه بکش و با حرکت سریع پرتاب کن یا آرام رها کن تا همان‌جا پخش شود. با کشیدن رو به بالا روی توده، برف را پاک کن."
                    },
                    checked = snowEffectEnabled,
                    onCheckedChange = onSnowEffectChange
                )
                Text(
                    if (language == "en") "Snowfall intensity" else "شدت بارش برف",
                    color = SharePalette.Text,
                    fontWeight = FontWeight.SemiBold
                )
                SnowfallIntensitySelector(
                    value = snowfallIntensity,
                    language = language,
                    enabled = snowEffectEnabled,
                    onChange = onSnowfallIntensityChange
                )
            }
        }
        item {
            SettingsInfoPanel("دربارهٔ برنامه", Icons.Rounded.Info) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.SpaceBetween
                ) {
                    Text(
                        "نسخهٔ نصب‌شده",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.bodyMedium
                    )
                    Text(
                        installedVersion,
                        color = SharePalette.Text,
                        fontWeight = FontWeight.Bold,
                        style = MaterialTheme.typography.titleMedium
                    )
                }
            }
        }
        item { DiagnosticsPanel() }
    }

    if (showClearPairedConfirmation) {
        AlertDialog(
            onDismissRequest = { showClearPairedConfirmation = false },
            title = { Text(if (language == "en") "Clear paired devices?" else "دستگاه‌های جفت‌شده حذف شوند؟") },
            text = {
                Text(
                    if (language == "en") "All saved pairing records will be removed. You will need to pair the devices again before transferring files."
                    else "همه اطلاعات جفت‌سازی ذخیره‌شده حذف می‌شوند. برای انتقال دوباره باید دستگاه‌ها را مجدداً جفت‌سازی کنی."
                )
            },
            confirmButton = {
                SoftTextButton(onClick = {
                    onClearPairedDevices()
                    pairedDevices = emptyList()
                    showClearPairedConfirmation = false
                }) { Text(if (language == "en") "Clear" else "حذف") }
            },
            dismissButton = {
                SoftTextButton(onClick = { showClearPairedConfirmation = false }) {
                    Text(if (language == "en") "Cancel" else "لغو")
                }
            },
            containerColor = SharePalette.Surface,
            titleContentColor = SharePalette.Text,
            textContentColor = SharePalette.Muted
        )
    }
}

@androidx.compose.runtime.Composable
private fun SnowfallIntensitySelector(
    value: String,
    language: String,
    enabled: Boolean,
    onChange: (String) -> Unit
) {
    Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        listOf(
            "low" to if (language == "en") "Low" else "کم",
            "normal" to if (language == "en") "Normal" else "معمولی",
            "high" to if (language == "en") "High" else "زیاد"
        ).forEach { (key, label) ->
            Surface(
                modifier = Modifier.weight(1f).height(42.dp).clip(RoundedCornerShape(11.dp))
                    .softClickable(enabled = enabled, onClick = { onChange(key) }),
                color = if (value == key) SharePalette.PrimaryDeep else SharePalette.SurfaceRaised,
                shape = RoundedCornerShape(11.dp)
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Text(
                        label,
                        color = if (enabled) SharePalette.Text else SharePalette.Muted,
                        fontWeight = if (value == key) FontWeight.Bold else FontWeight.Medium
                    )
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun PreferenceSwitchRow(
    title: String,
    description: String,
    checked: Boolean,
    onCheckedChange: (Boolean) -> Unit
) {
    val view = LocalView.current
    val hapticsEnabled = LocalUiHapticFeedbackEnabled.current
    Row(
        modifier = Modifier.fillMaxWidth().padding(vertical = 3.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Text(title, color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
            Text(description, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
        }
        Switch(
            checked = checked,
            onCheckedChange = {
                performUiHapticFeedback(view, hapticsEnabled)
                onCheckedChange(it)
            }
        )
    }
}

@androidx.compose.runtime.Composable
private fun DiagnosticsPanel() {
    var expanded by remember { mutableStateOf(false) }
    Column(
        modifier = Modifier.fillMaxWidth()
            .padding(vertical = 11.dp)
            .animateContentSize(animationSpec = tween(230, easing = FastOutSlowInEasing)),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth()
                .clip(RoundedCornerShape(14.dp))
                .background(SharePalette.SurfaceRaised.copy(alpha = 0.55f))
                .softClickable(onClick = { expanded = !expanded })
                .padding(horizontal = 13.dp, vertical = 12.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Icon(Icons.Rounded.Info, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(21.dp))
            Spacer(Modifier.size(10.dp))
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(
                    "گزارش‌گیری و عیب‌یابی",
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.Bold
                )
                Text(
                    "برای مشاهدهٔ گزارش‌های فنی باز کن",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
            }
            Icon(
                if (expanded) Icons.Rounded.KeyboardArrowUp else Icons.Rounded.KeyboardArrowDown,
                contentDescription = if (expanded) "بستن گزارش‌ها" else "نمایش گزارش‌ها",
                tint = SharePalette.Primary,
                modifier = Modifier.size(25.dp)
            )
        }
        AnimatedVisibility(
            visible = expanded,
            enter = expandVertically(animationSpec = tween(230, easing = FastOutSlowInEasing)) + fadeIn(animationSpec = tween(180)),
            exit = shrinkVertically(animationSpec = tween(190, easing = FastOutSlowInEasing)) + fadeOut(animationSpec = tween(130))
        ) {
            DiagnosticsContent()
        }
        Box(Modifier.fillMaxWidth().height(1.dp).background(SharePalette.SurfaceSoft))
    }
}

@androidx.compose.runtime.Composable
private fun DiagnosticsContent() {
    val context = LocalContext.current
    var enabled by remember { mutableStateOf(DiagnosticLogger.isEnabled()) }
    var selectedLevel by remember { mutableStateOf(DiagnosticLogger.minimumLevel()) }
    var entries by remember { mutableStateOf(DiagnosticLogger.readRecent(100)) }
    var summary by remember { mutableStateOf(DiagnosticLogger.summary()) }
    var showClearConfirmation by remember { mutableStateOf(false) }
    var feedback by remember { mutableStateOf("") }

    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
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
                            .softClickable(onClick = {
                                selectedLevel = level
                                DiagnosticLogger.setMinimumLevel(level)
                            }),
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
            SoftTextButton(onClick = {
                entries = DiagnosticLogger.readRecent(100)
                summary = DiagnosticLogger.summary()
                feedback = "گزارش‌ها تازه‌سازی شدند"
            }) { Text("تازه‌سازی") }
            SoftTextButton(onClick = {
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
            SoftTextButton(onClick = {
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
            SoftTextButton(onClick = { showClearConfirmation = true }) { Text("حذف") }
        }
        if (feedback.isNotBlank()) {
            Text(feedback, color = SharePalette.Mint, style = MaterialTheme.typography.bodySmall)
        }
    }

    if (showClearConfirmation) {
        AlertDialog(
            onDismissRequest = { showClearConfirmation = false },
            title = { Text("حذف گزارش‌ها") },
            text = { Text("همه گزارش‌های ذخیره‌شده حذف شوند؟") },
            confirmButton = {
                SoftTextButton(onClick = {
                    DiagnosticLogger.clear()
                    entries = DiagnosticLogger.readRecent(100)
                    summary = DiagnosticLogger.summary()
                    feedback = "گزارش‌ها حذف شدند"
                    showClearConfirmation = false
                }) { Text("حذف") }
            },
            dismissButton = { SoftTextButton(onClick = { showClearConfirmation = false }) { Text("لغو") } },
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
    busy: Boolean,
    retryAvailable: Boolean,
    progress: Float,
    hasDownloadedUpdate: Boolean,
    onCheck: () -> Unit,
    onInstall: () -> Unit
) {
    Column(
        modifier = Modifier.fillMaxWidth().padding(vertical = 11.dp),
        verticalArrangement = Arrangement.spacedBy(9.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Row(
                modifier = Modifier.weight(1f),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(9.dp)
            ) {
                Icon(
                    Icons.Rounded.Update,
                    contentDescription = null,
                    tint = SharePalette.Primary,
                    modifier = Modifier.size(22.dp)
                )
                Text(
                    "به‌روزرسانی",
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.Bold
                )
            }
            SoftTextButton(
                onClick = { if (hasDownloadedUpdate) onInstall() else onCheck() },
                enabled = !busy,
                contentPadding = PaddingValues(horizontal = 8.dp, vertical = 5.dp)
            ) {
                Icon(
                    if (hasDownloadedUpdate) Icons.Rounded.CheckCircle else Icons.Rounded.Refresh,
                    contentDescription = null,
                    modifier = Modifier.size(16.dp)
                )
                Spacer(Modifier.size(5.dp))
                Text(
                    when {
                        hasDownloadedUpdate -> "نصب"
                        retryAvailable -> "تلاش دوباره"
                        else -> "بررسی"
                    },
                    fontSize = 12.sp,
                    maxLines = 1
                )
            }
        }
        if (busy) {
            if (progress < 0f) {
                LinearProgressIndicator(
                    modifier = Modifier.fillMaxWidth().height(4.dp).clip(CircleShape),
                    color = SharePalette.Primary,
                    trackColor = SharePalette.SurfaceSoft
                )
            } else {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    LinearProgressIndicator(
                        progress = progress.coerceIn(0f, 1f),
                        modifier = Modifier.weight(1f).height(4.dp).clip(CircleShape),
                        color = SharePalette.Primary,
                        trackColor = SharePalette.SurfaceSoft
                    )
                    Spacer(Modifier.size(8.dp))
                    Text(
                        (progress.coerceIn(0f, 1f) * 100).toInt().toString() + "٪",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.labelSmall
                    )
                }
            }
        }
    }
}

