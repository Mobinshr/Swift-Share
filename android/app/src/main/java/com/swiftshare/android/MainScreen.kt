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
internal fun Text(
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
