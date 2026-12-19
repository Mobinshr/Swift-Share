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
internal fun PermissionsIntroDialog(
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
                Text("• دوربین: اسکن کد QR و جفت‌سازی QR")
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
internal fun MainScreen(
    progress: Float,
    sending: Boolean,
    onCancelSend: () -> Unit,
    history: String,
    updateAvailable: Boolean,
    onOpenUpdates: () -> Unit,
    incomingDeviceName: String?,
    onSend: () -> Unit,
    onAcceptIncoming: () -> Unit,
    onRejectIncoming: () -> Unit,
    receivedItems: List<ReceivedShareItem>,
    onOpenReceivedItem: (ReceivedShareItem) -> Unit,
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
    onOpenChat: () -> Unit,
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
                val pixels = IntArray(matrix.width * matrix.height) { index ->
                    val x = index % matrix.width
                    val y = index / matrix.width
                    if (matrix[x, y]) android.graphics.Color.BLACK else android.graphics.Color.WHITE
                }
                setPixels(pixels, 0, matrix.width, 0, 0, matrix.width, matrix.height)
            }
        }.getOrNull()
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        item { HomeTopBar(updateAvailable, onOpenUpdates, onOpenSettings) }
        item { ChatEntryCard(connected = connected, onOpenChat = onOpenChat) }
        if (!connected) {
            item { ConnectionHeroCard(onCreateGroup = onCreateGroup, onJoinGroup = onJoinGroup) }
            item {
                HotspotInfoCard(
                    ssid = wifiHotspotName, password = wifiHotspotPassword, status = wifiHotspotStatus,
                    locationRequired = wifiLocationRequired, onCopyPassword = onCopyHotspotPassword, onRetry = onRetryHotspot
                )
            }
        } else {
            item {
                ConnectedDashboard(
                    wifiDevices = wifiDevices, selectedWifiHost = selectedWifiHost, wifiStatus = wifiStatus,
                    wifiReceiving = wifiReceiving, sending = sending, progress = progress,
                    onSelectWifi = onSelectWifi, onSend = onSend, onCancelSend = onCancelSend
                )
            }
            item { ShareConversationSection(receivedItems, onOpenReceivedItem) }
        }
        item { SecurityAssuranceCard() }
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
private fun ChatEntryCard(connected: Boolean, onOpenChat: () -> Unit) {
    val english = AppLanguage.currentLanguage == "en"
    Button(
        onClick = onOpenChat,
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        contentPadding = PaddingValues(horizontal = 16.dp, vertical = 14.dp),
        colors = ButtonDefaults.buttonColors(
            containerColor = SharePalette.SurfaceRaised,
            contentColor = SharePalette.Text
        )
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(13.dp)
        ) {
            Box(
                modifier = Modifier.size(44.dp)
                    .background(Color(0xFF173D3B), RoundedCornerShape(14.dp)),
                contentAlignment = Alignment.Center
            ) { Text("💬", fontSize = 21.sp) }
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(
                    if (english) "Conversation" else "گفت‌وگو",
                    color = SharePalette.Text,
                    fontWeight = FontWeight.Bold,
                    style = MaterialTheme.typography.titleMedium
                )
                Text(
                    if (connected) {
                        if (english) "Send messages and files to the paired device" else "پیام متنی و فایل را با دستگاه جفت‌شده ردوبدل کن"
                    } else {
                        if (english) "Pair a device to start chatting" else "برای شروع گفت‌وگو، ابتدا یک دستگاه را جفت کن"
                    },
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall
                )
            }
            Text("‹", color = SharePalette.Primary, fontSize = 26.sp)
        }
    }
}

@androidx.compose.runtime.Composable
private fun HomeTopBar(updateAvailable: Boolean, onOpenUpdates: () -> Unit, onOpenSettings: () -> Unit) {
    val updateTransition = rememberInfiniteTransition(label = "update-indicator")
    val updatePulse by updateTransition.animateFloat(
        initialValue = 1f,
        targetValue = if (updateAvailable) 0.28f else 1f,
        animationSpec = infiniteRepeatable(animation = tween(760, easing = FastOutSlowInEasing), repeatMode = RepeatMode.Reverse),
        label = "update-indicator-pulse"
    )
    Row(modifier = Modifier.fillMaxWidth().padding(top = 3.dp, bottom = 2.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(11.dp)) {
            Surface(modifier = Modifier.size(46.dp), shape = RoundedCornerShape(15.dp), color = Color(0xFF17324A), border = BorderStroke(1.dp, Color(0xFF31516D))) {
                Box(contentAlignment = Alignment.Center) { SwiftBrandMark() }
            }
            Column(verticalArrangement = Arrangement.spacedBy(1.dp)) {
                Text("Swift Share", color = SharePalette.Text, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text("مستقیم • خصوصی • سریع", color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall, letterSpacing = 0.3.sp)
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
            Surface(modifier = Modifier.size(42.dp).clip(CircleShape).clickable(onClick = onOpenUpdates), shape = CircleShape, color = SharePalette.SurfaceRaised) {
                Box(contentAlignment = Alignment.Center) {
                    if (updateAvailable) Box(Modifier.size(26.dp).graphicsLayer { alpha = updatePulse * 0.30f }.background(SharePalette.Mint, CircleShape))
                    Box(Modifier.size(9.dp).graphicsLayer { alpha = if (updateAvailable) updatePulse else 0.78f }.background(if (updateAvailable) SharePalette.Mint else SharePalette.Muted, CircleShape))
                }
            }
            Surface(modifier = Modifier.size(42.dp).clip(CircleShape).clickable(onClick = onOpenSettings), shape = CircleShape, color = SharePalette.SurfaceRaised) {
                Box(contentAlignment = Alignment.Center) { FourSquareMenuGlyph() }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun ConnectionHeroCard(onCreateGroup: () -> Unit, onJoinGroup: () -> Unit) {
    Column(modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
        .background(Brush.linearGradient(listOf(Color(0xFF1B3B50), Color(0xFF14283D), SharePalette.Surface)), RoundedCornerShape(22.dp))
        .padding(19.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(11.dp)) {
            Surface(modifier = Modifier.size(48.dp), shape = RoundedCornerShape(16.dp), color = SharePalette.Primary.copy(alpha = 0.14f)) {
                Box(contentAlignment = Alignment.Center) { Icon(Icons.Rounded.Wifi, contentDescription = null, tint = SharePalette.Primary, modifier = Modifier.size(25.dp)) }
            }
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
                Text("انتقال مستقیم بدون رمزنگاری", color = SharePalette.Text, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text("بدون کابل، مودم یا اینترنت؛ گوشی میزبان اتصال است.", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
        }
        Surface(shape = RoundedCornerShape(12.dp), color = SharePalette.Mint.copy(alpha = 0.10f), border = BorderStroke(1.dp, SharePalette.Mint.copy(alpha = 0.18f))) {
            Row(modifier = Modifier.fillMaxWidth().padding(horizontal = 11.dp, vertical = 9.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Box(Modifier.size(7.dp).background(SharePalette.Mint, CircleShape))
                Text("آماده برای ایجاد اتصال", color = SharePalette.Mint, style = MaterialTheme.typography.labelMedium, fontWeight = FontWeight.SemiBold)
            }
        }
        Column(verticalArrangement = Arrangement.spacedBy(9.dp)) {
            ActionButton(modifier = Modifier.fillMaxWidth(), label = "ایجاد گروه", icon = Icons.Rounded.Wifi, accent = SharePalette.Primary, onClick = onCreateGroup)
            ActionButton(modifier = Modifier.fillMaxWidth(), label = "پیوستن به گروه", icon = Icons.Rounded.QrCodeScanner, accent = SharePalette.SurfaceRaised, contentColor = SharePalette.Text, onClick = onJoinGroup)
        }
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp), modifier = Modifier.fillMaxWidth()) {
            Box(Modifier.weight(1f)) { ConnectionStepChip("۱  هات‌اسپات") }
            Box(Modifier.weight(1f)) { ConnectionStepChip("۲  اسکن QR") }
            Box(Modifier.weight(1f)) { ConnectionStepChip("۳  ارسال فایل") }
        }
    }
}

@androidx.compose.runtime.Composable
private fun ConnectionStepChip(label: String) {
    Row(
        modifier = Modifier.fillMaxWidth().padding(vertical = 2.dp),
        horizontalArrangement = Arrangement.Center,
        verticalAlignment = Alignment.CenterVertically
    ) {
        Text(
            label,
            color = SharePalette.Muted,
            fontSize = 11.sp,
            fontWeight = FontWeight.Medium,
            maxLines = 1,
            softWrap = false,
            overflow = TextOverflow.Ellipsis
        )
    }
}


@androidx.compose.runtime.Composable
private fun ConnectedDashboard(
    wifiDevices: List<WifiPeer>, selectedWifiHost: String, wifiStatus: String,
    wifiReceiving: Boolean, sending: Boolean, progress: Float,
    onSelectWifi: (String) -> Unit, onSend: () -> Unit, onCancelSend: () -> Unit
) {
    Column(modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
        .background(Brush.linearGradient(listOf(Color(0xFF173B3B), SharePalette.Surface, SharePalette.SurfaceRaised)), RoundedCornerShape(22.dp))
        .padding(18.dp), verticalArrangement = Arrangement.spacedBy(13.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Surface(modifier = Modifier.size(44.dp), shape = RoundedCornerShape(14.dp), color = SharePalette.Mint.copy(alpha = 0.14f)) {
                Box(contentAlignment = Alignment.Center) { Icon(Icons.Rounded.CheckCircle, contentDescription = null, tint = SharePalette.Mint, modifier = Modifier.size(23.dp)) }
            }
            Spacer(Modifier.width(10.dp))
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("گروه متصل است", color = SharePalette.Text, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text("دستگاه‌های مورداعتماد آمادهٔ انتقال هستند", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
            Surface(shape = RoundedCornerShape(10.dp), color = SharePalette.Mint.copy(alpha = 0.12f)) {
                Text("آنلاین", modifier = Modifier.padding(horizontal = 9.dp, vertical = 6.dp), color = SharePalette.Mint, style = MaterialTheme.typography.labelSmall, fontWeight = FontWeight.Bold)
            }
        }
        Text("دستگاه‌های جفت‌شده", color = SharePalette.Muted, style = MaterialTheme.typography.labelLarge)
        wifiDevices.forEach { peer -> DeviceItem(name = peer.name, detail = peer.host, selected = selectedWifiHost == peer.host, icon = Icons.Rounded.Devices, onClick = { onSelectWifi(peer.host) }) }
        Text("هر دو دستگاه می‌توانند فایل ارسال و دریافت کنند.", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
        ActionButton(modifier = Modifier.fillMaxWidth(), label = if (sending) "در حال ارسال…" else "انتخاب فایل و ارسال", icon = Icons.Rounded.Send, accent = SharePalette.Primary, enabled = !sending, onClick = onSend)
        if (sending || progress > 0f) ConnectionCard(wifiReceiving, wifiStatus, progress, sending, onCancelSend)
        else Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(7.dp)) {
            Box(Modifier.size(7.dp).background(SharePalette.Mint, CircleShape))
            Text(wifiStatus, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall, maxLines = 2, overflow = TextOverflow.Ellipsis)
        }
    }
}

@androidx.compose.runtime.Composable
private fun ShareConversationSection(
    items: List<ReceivedShareItem>,
    onOpen: (ReceivedShareItem) -> Unit
) {
    Column(
        modifier = Modifier.fillMaxWidth().animateContentSize()
            .background(SharePalette.Surface, RoundedCornerShape(20.dp))
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("مکالمهٔ اشتراک‌گذاری", color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                Text("فایل‌هایی که دستگاه مقابل می‌فرستد اینجا نمایش داده می‌شوند.",
                    color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
            Surface(shape = RoundedCornerShape(10.dp), color = SharePalette.Primary.copy(alpha = 0.12f)) {
                Text("${items.size} فایل", modifier = Modifier.padding(horizontal = 10.dp, vertical = 6.dp),
                    color = SharePalette.Primary, style = MaterialTheme.typography.labelMedium)
            }
        }
        if (items.isEmpty()) {
            Text("هنوز فایلی دریافت نشده است. پس از ارسال طرف مقابل، پیام فایل اینجا ظاهر می‌شود.",
                modifier = Modifier.fillMaxWidth().padding(vertical = 12.dp),
                color = SharePalette.Muted, style = MaterialTheme.typography.bodyMedium)
        } else {
            items.take(40).forEach { item ->
                val (kind, glyph) = receivedFileKind(item)
                Card(
                    modifier = Modifier.fillMaxWidth().clickable { onOpen(item) },
                    shape = RoundedCornerShape(16.dp),
                    colors = CardDefaults.cardColors(containerColor = SharePalette.SurfaceRaised)
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth().padding(12.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Surface(
                            modifier = Modifier.size(46.dp),
                            shape = RoundedCornerShape(13.dp),
                            color = SharePalette.Primary.copy(alpha = 0.12f)
                        ) {
                            Box(contentAlignment = Alignment.Center) {
                                Text(glyph, style = MaterialTheme.typography.headlineSmall)
                            }
                        }
                        Spacer(Modifier.width(11.dp))
                        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
                            Text(item.name, color = SharePalette.Text, fontWeight = FontWeight.SemiBold,
                                style = MaterialTheme.typography.bodyMedium, maxLines = 2,
                                overflow = TextOverflow.Ellipsis)
                            Text("$kind · ${formatShareSize(item.sizeBytes)}",
                                color = SharePalette.Primary, style = MaterialTheme.typography.labelSmall)
                            Text("از ${item.senderName} · ${item.receivedAt}",
                                color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall,
                                maxLines = 1, overflow = TextOverflow.Ellipsis)
                        }
                        TextButton(onClick = { onOpen(item) }) { Text("باز کردن") }
                    }
                }
            }
        }
    }
}

private fun receivedFileKind(item: ReceivedShareItem): Pair<String, String> {
    val extension = item.name.substringAfterLast('.', "").lowercase()
    return when {
        item.mimeType.startsWith("image/") || extension in setOf("jpg", "jpeg", "png", "gif", "webp", "heic", "bmp") ->
            "عکس" to "🖼️"
        item.mimeType.startsWith("video/") || extension in setOf("mp4", "mkv", "mov", "avi", "webm", "3gp", "m4v") ->
            "ویدیو" to "🎬"
        item.mimeType.startsWith("audio/") || extension in setOf("mp3", "wav", "aac", "flac", "ogg", "m4a") ->
            "صوت" to "🎵"
        extension in setOf("pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "rtf") ->
            "سند" to "📄"
        extension in setOf("zip", "rar", "7z", "tar", "gz") ->
            "فایل فشرده" to "🗜️"
        else -> "فایل" to "📦"
    }
}

private fun formatShareSize(bytes: Long): String {
    if (bytes < 1024L) return "$bytes بایت"
    val units = arrayOf("کیلوبایت", "مگابایت", "گیگابایت")
    var value = bytes.toDouble()
    var unit = -1
    do {
        value /= 1024.0
        unit++
    } while (value >= 1024.0 && unit < units.lastIndex)
    return "${"%.1f".format(value)} ${units[unit]}"
}

@androidx.compose.runtime.Composable
private fun SecurityAssuranceCard() {
    Row(
        modifier = Modifier.fillMaxWidth().padding(vertical = 10.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(11.dp)
    ) {
        Surface(
            modifier = Modifier.size(38.dp),
            shape = RoundedCornerShape(12.dp),
            color = Color(0xFFFFC27A).copy(alpha = 0.10f)
        ) {
            Box(contentAlignment = Alignment.Center) {
                Icon(Icons.Rounded.Info, contentDescription = null, tint = Color(0xFFFFC27A), modifier = Modifier.size(19.dp))
            }
        }
        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text("انتقال بدون رمزنگاری", color = Color(0xFFFFC27A), style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
            Text("فایل‌ها روی Wi-Fi قابل مشاهده‌اند و اطلاعات جفت‌شده هم بدون رمز ذخیره می‌شود؛ فقط از هات‌اسپات خصوصی استفاده کن.", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
        }
    }
}


@androidx.compose.runtime.Composable
private fun SwiftBrandMark() {
    Row(horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Box(Modifier.size(7.dp).background(SharePalette.Primary, CircleShape))
            Box(Modifier.size(7.dp).background(SharePalette.Mint, CircleShape))
        }
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Box(Modifier.size(7.dp).background(SharePalette.Mint, CircleShape))
            Box(Modifier.size(7.dp).background(SharePalette.Primary, CircleShape))
        }
    }
}

@androidx.compose.runtime.Composable
private fun FourSquareMenuGlyph() {
    SwiftBrandMark()
}


@androidx.compose.runtime.Composable
private fun HotspotInfoCard(
    ssid: String, password: String, status: String, locationRequired: Boolean,
    onCopyPassword: () -> Unit, onRetry: () -> Unit
) {
    Column(
        modifier = Modifier.fillMaxWidth().padding(vertical = 8.dp)
            .animateContentSize(animationSpec = tween(240, easing = FastOutSlowInEasing)),
        verticalArrangement = Arrangement.spacedBy(11.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(9.dp)) {
            Surface(modifier = Modifier.size(38.dp), shape = RoundedCornerShape(12.dp), color = SharePalette.Primary.copy(alpha = 0.12f)) {
                Box(contentAlignment = Alignment.Center) {
                    Icon(Icons.Rounded.Wifi, contentDescription = null, tint = SharePalette.Primary)
                }
            }
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
                Text("نقطه اتصال گوشی", color = SharePalette.Text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                Text("شبکهٔ مستقیم برای ارتباط با رایانه", color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
        }
        Text(status, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
        if (ssid.isNotBlank() && password.isNotBlank()) {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
                    Text("نام شبکه", color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall)
                    Text(ssid, color = SharePalette.Text, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                }
                Box(Modifier.fillMaxWidth().height(1.dp).background(SharePalette.SurfaceSoft))
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text("رمز شبکه", color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall)
                        Text(password, color = SharePalette.Text, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                    }
                    TextButton(onClick = onCopyPassword) { Text("کپی رمز") }
                }
            }
            Text(
                "لپ‌تاپ را به این شبکه وصل کن؛ سپس QR ویندوز را با گوشی اسکن کن. اینترنت لازم نیست.",
                color = SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall
            )
        } else {
            ActionButton(
                modifier = Modifier.fillMaxWidth(),
                label = if (locationRequired) "روشن‌کردن مکان‌یابی" else "تلاش دوباره",
                icon = Icons.Rounded.Refresh,
                accent = SharePalette.SurfaceRaised,
                contentColor = SharePalette.Text,
                onClick = onRetry
            )
        }
        Box(Modifier.fillMaxWidth().height(1.dp).background(SharePalette.SurfaceSoft))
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
                if (sending || progress > 0f) {
                    Text(
                        (animatedProgress * 100).toInt().toString() + "٪",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.labelMedium
                    )
                }
            }
            if (sending || progress > 0f) {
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
internal fun ActionButton(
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
        modifier = modifier.height(50.dp).animateContentSize(animationSpec = tween(170)),
        shape = RoundedCornerShape(14.dp),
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
    Row(
        modifier = Modifier.fillMaxWidth()
            .clip(RoundedCornerShape(14.dp))
            .background(if (selected) SharePalette.PrimaryDeep.copy(alpha = 0.38f) else Color.Transparent)
            .clickable(enabled = enabled, onClick = onClick)
            .padding(horizontal = 11.dp, vertical = 9.dp),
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
        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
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


@androidx.compose.runtime.Composable
private fun RecentActivity(history: String) {
    Row(
        modifier = Modifier.fillMaxWidth().padding(vertical = 8.dp),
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
        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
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


@androidx.compose.runtime.Composable
internal fun UpdatePromptDialog(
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
