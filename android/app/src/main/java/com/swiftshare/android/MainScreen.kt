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
import androidx.compose.runtime.DisposableEffect
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.Brush
import androidx.compose.animation.animateContentSize
import kotlin.math.sin
import kotlin.math.abs
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.changedToUp
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.geometry.Offset
import kotlin.math.cos
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.input.pointer.util.VelocityTracker
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.Canvas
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
import androidx.compose.material.icons.rounded.Download
import androidx.compose.material.icons.rounded.Devices
import androidx.compose.material.icons.rounded.CheckCircle
import androidx.compose.material.icons.rounded.ChatBubbleOutline
import androidx.compose.material.icons.rounded.QrCodeScanner
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.ArrowBack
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
import androidx.compose.runtime.LaunchedEffect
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
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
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
            Column(verticalArrangement = Arrangement.spacedBy(7.dp)) {
                Text("برای اتصال و انتقال فایل، این مجوزها لازم‌اند:")
                Text("• دوربین: اسکن QR")
                Text("• Wi-Fi: ایجاد یا پیوستن به هات‌اسپات")
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    Text("• دستگاه‌های Wi-Fi نزدیک: اتصال مستقیم")
                } else {
                    Text("• مکان‌یابی: الزام Android 10 تا 12 برای راه‌اندازی هات‌اسپات")
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = dontShowAgain, onCheckedChange = onDontShowAgainChange)
                    Text("دیگر نشان داده نشود", color = SharePalette.Text)
                }
            }
        },
        confirmButton = { SoftTextButton(onClick = onContinue) { Text("تأیید و ادامه") } },
        dismissButton = { SoftTextButton(onClick = onDismiss) { Text("فعلاً نه") } },
        containerColor = SharePalette.Surface,
        titleContentColor = SharePalette.Text,
        textContentColor = SharePalette.Muted
    )
}
@androidx.compose.runtime.Composable
internal fun MainScreen(
    progress: Float,
    sending: Boolean,
    outgoingProgress: Float,
    transferStartedAtElapsedMs: Long,
    transferFileName: String,
    transferQueueIndex: Int,
    transferQueueSize: Int,
    onCancelSend: () -> Unit,
    updateAvailable: Boolean,
    onOpenUpdates: () -> Unit,
    onSend: () -> Unit,
    receivedItems: List<ReceivedShareItem>,
    onOpenReceivedItem: (ReceivedShareItem) -> Unit,
    wifiDevices: List<WifiPeer>,
    selectedWifiHost: String,
    wifiStatus: String,
    wifiReceiving: Boolean,
    wifiHotspotName: String,
    wifiHotspotPassword: String,
    wifiHotspotStatus: String,
    onManualHotspotSetup: () -> Unit,
    onSelectWifi: (String) -> Unit,
    onOpenSettings: () -> Unit,
    onOpenChat: () -> Unit,
    hasUnreadChatMessages: Boolean,
    snowEffectEnabled: Boolean,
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
        item { HomeTopBar(updateAvailable, hasUnreadChatMessages, onOpenUpdates, onOpenSettings, onOpenChat) }
        item {
            ConnectionStatusBanner(
                connected = connected,
                deviceName = wifiDevices.firstOrNull { it.host == selectedWifiHost }?.name
                    ?: wifiDevices.firstOrNull()?.name,
                snowEffectEnabled = snowEffectEnabled
            )
        }
        if (sending) {
            item {
                TransferProgressBanner(
                    progress = outgoingProgress,
                    startedAtElapsedMs = transferStartedAtElapsedMs,
                    fileName = transferFileName,
                    queueIndex = transferQueueIndex,
                    queueSize = transferQueueSize,
                    onCancel = onCancelSend
                )
            }
        }
        if (!connected) {
            item { ConnectionHeroCard(onCreateGroup = onCreateGroup, onJoinGroup = onJoinGroup) }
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
        if (!wifiHotspotStatus.isBlank() && connected) {
            item {
                Text(wifiHotspotStatus, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall)
            }
        }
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
                        "لپ‌تاپ را به هات‌اسپات وصل کن و کد دعوت را در ویندوز وارد کن.",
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
                        Text("در حال آماده‌سازی اتصال…", color = SharePalette.Muted)
                    }
                    if (wifiHotspotName.isNotBlank()) {
                        Text("نام شبکه: $wifiHotspotName", color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
                        Text("رمز شبکه: $wifiHotspotPassword", color = SharePalette.Muted)
                    }
                    if (groupInvitation.isNotBlank()) {
                        Text("کد دعوت", color = SharePalette.Muted)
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
                    SoftTextButton(onClick = onManualHotspotSetup) {
                        Text("راه‌اندازی دستی هات‌اسپات")
                    }
                } else {
                    SoftTextButton(onClick = onCopyGroupInvitation) {
                        Text("کپی کد دعوت")
                    }
                }
            },
            dismissButton = { SoftTextButton(onClick = onDismissGroupInvitation) { Text("بستن") } },
            containerColor = SharePalette.Surface,
            titleContentColor = SharePalette.Text,
            textContentColor = SharePalette.Muted
        )
    }

}


@androidx.compose.runtime.Composable
internal fun IncomingTransferDialog(
    deviceName: String,
    onAccept: () -> Unit,
    onReject: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onReject,
        title = { Text("درخواست دریافت فایل") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(deviceName)
                Text("درخواست ارسال فایل دارد.", color = SharePalette.Muted)
            }
        },
        confirmButton = {
            SoftButton(
                onClick = onAccept,
                modifier = Modifier.height(48.dp),
                shape = RoundedCornerShape(14.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = SharePalette.Mint,
                    contentColor = SharePalette.Background
                )
            ) { Text("تأیید") }
        },
        dismissButton = { SoftTextButton(onClick = onReject) { Text("رد") } }
    )
}



@androidx.compose.runtime.Composable
private fun HomeTopBar(
    updateAvailable: Boolean,
    hasUnreadChatMessages: Boolean,
    onOpenUpdates: () -> Unit,
    onOpenSettings: () -> Unit,
    onOpenChat: () -> Unit
) {
    val updateTransition = rememberInfiniteTransition(label = "update-indicator")
    val updatePulse by updateTransition.animateFloat(
        initialValue = 1f,
        targetValue = if (updateAvailable) 0.28f else 1f,
        animationSpec = infiniteRepeatable(animation = tween(760, easing = FastOutSlowInEasing), repeatMode = RepeatMode.Reverse),
        label = "update-indicator-pulse"
    )
    val chatTransition = rememberInfiniteTransition(label = "chat-unread-indicator")
    val chatUnreadPulse by chatTransition.animateFloat(
        initialValue = 0f,
        targetValue = if (hasUnreadChatMessages) 0.48f else 0f,
        animationSpec = infiniteRepeatable(
            animation = tween(620, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse
        ),
        label = "chat-unread-pulse"
    )
    Row(
        modifier = Modifier.fillMaxWidth().padding(top = 3.dp, bottom = 2.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Spacer(Modifier.weight(1f))
        Row(horizontalArrangement = Arrangement.spacedBy(17.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(
                modifier = Modifier.size(42.dp).clip(CircleShape).softClickable(onClick = onOpenChat),
                contentAlignment = Alignment.Center
            ) {
                if (hasUnreadChatMessages) {
                    Box(
                        Modifier.size(30.dp)
                            .graphicsLayer { alpha = chatUnreadPulse }
                            .background(SharePalette.Mint, CircleShape)
                    )
                }
                Icon(
                    imageVector = Icons.Rounded.ChatBubbleOutline,
                    contentDescription = if (AppLanguage.currentLanguage == "en") "Open conversation" else "گفت‌وگو",
                    tint = Color(0xFF88D8FF),
                    modifier = Modifier.size(23.dp)
                )
            }
            Box(
                modifier = Modifier.size(42.dp).clip(CircleShape).softClickable(onClick = onOpenUpdates),
                contentAlignment = Alignment.Center
            ) {
                if (updateAvailable) {
                    Box(
                        Modifier.size(26.dp)
                            .graphicsLayer { alpha = updatePulse * 0.30f }
                            .background(SharePalette.Mint, CircleShape)
                    )
                }
                Box(
                    Modifier.size(9.dp)
                        .graphicsLayer { alpha = if (updateAvailable) updatePulse else 0.78f }
                        .background(if (updateAvailable) SharePalette.Mint else SharePalette.Muted, CircleShape)
                )
            }
            Box(
                modifier = Modifier.size(42.dp).clip(CircleShape).softClickable(onClick = onOpenSettings),
                contentAlignment = Alignment.Center
            ) {
                FourSquareMenuGlyph()
            }
        }
    }
}


private data class SnowfallFlake(
    val normalizedX: Float,
    var yPx: Float,
    val speedPxPerSecond: Float,
    val radiusPx: Float
)

@androidx.compose.runtime.Composable
private fun ConnectionStatusBanner(
    connected: Boolean,
    deviceName: String?,
    snowEffectEnabled: Boolean
) {
    val iconScale by animateFloatAsState(
        targetValue = if (connected) 1f else 0.94f,
        animationSpec = tween(260, easing = FastOutSlowInEasing),
        label = "connection-status-scale"
    )
    Box(
        modifier = Modifier.fillMaxWidth().height(if (snowEffectEnabled) 132.dp else 44.dp),
        contentAlignment = Alignment.BottomCenter
    ) {
        Surface(
            modifier = Modifier.heightIn(min = 44.dp).animateContentSize(
                animationSpec = tween(240, easing = FastOutSlowInEasing)
            ),
            shape = RoundedCornerShape(50),
            color = if (connected) SharePalette.Mint.copy(alpha = 0.13f)
                else SharePalette.SurfaceRaised.copy(alpha = 0.72f),
            border = BorderStroke(
                1.dp,
                if (connected) SharePalette.Mint.copy(alpha = 0.28f)
                else SharePalette.SurfaceSoft
            )
        ) {
            Row(
                modifier = Modifier.padding(horizontal = 17.dp, vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(9.dp)
            ) {
                Icon(
                    if (connected) Icons.Rounded.CheckCircle else Icons.Rounded.Wifi,
                    contentDescription = if (connected) "اتصال برقرار است" else "در انتظار اتصال",
                    tint = if (connected) SharePalette.Mint else SharePalette.Primary,
                    modifier = Modifier.size(21.dp).graphicsLayer {
                        scaleX = iconScale
                        scaleY = iconScale
                    }
                )
                Text(
                    if (connected) {
                        deviceName?.takeIf { it.isNotBlank() }?.let { "متصل به $it" }
                            ?: "اتصال برقرار است"
                    } else {
                        "در انتظار اتصال"
                    },
                    color = if (connected) SharePalette.Text else SharePalette.Muted,
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = FontWeight.SemiBold,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
        if (snowEffectEnabled) {
            SnowEffectLayer(Modifier.fillMaxSize())
        }
    }
}

@androidx.compose.runtime.Composable
private fun SnowEffectLayer(modifier: Modifier = Modifier) {
    data class BurstParticle(val position: Offset, val velocity: Offset, val life: Float)

    var frame by remember { mutableStateOf(0) }
    var snowDepth by remember { mutableFloatStateOf(0f) }
    var snowballRadius by remember { mutableFloatStateOf(0f) }
    var snowballCenter by remember { mutableStateOf(Offset.Zero) }
    var snowballVelocity by remember { mutableStateOf(Offset.Zero) }
    var snowballVisible by remember { mutableStateOf(false) }
    var snowballInFlight by remember { mutableStateOf(false) }
    var burstParticles by remember { mutableStateOf(emptyList<BurstParticle>()) }
    var canvasSize by remember { mutableStateOf(androidx.compose.ui.unit.IntSize.Zero) }

    val density = LocalDensity.current.density
    val groundInsetPx = 44f * density
    val maxSnowDepthPx = 18f * density
    val snowflakes = remember(density) {
        MutableList(18) { index ->
            SnowfallFlake(
                normalizedX = ((index * 37.1f) % 100f) / 100f,
                yPx = 0f,
                speedPxPerSecond = density * (12f + (index % 5) * 4f),
                radiusPx = density * (1f + (index % 3) * 0.48f)
            )
        }
    }
    var snowflakesInitialized by remember { mutableStateOf(false) }

    val lifecycleOwner = LocalLifecycleOwner.current
    var lifecycleStarted by remember(lifecycleOwner) {
        mutableStateOf(lifecycleOwner.lifecycle.currentState.isAtLeast(Lifecycle.State.STARTED))
    }
    DisposableEffect(lifecycleOwner) {
        val observer = LifecycleEventObserver { _, event ->
            when (event) {
                Lifecycle.Event.ON_START -> lifecycleStarted = true
                Lifecycle.Event.ON_STOP -> lifecycleStarted = false
                else -> Unit
            }
        }
        lifecycleOwner.lifecycle.addObserver(observer)
        onDispose { lifecycleOwner.lifecycle.removeObserver(observer) }
    }

    LaunchedEffect(lifecycleStarted) {
        if (lifecycleStarted) {
            var previousFrameNanos = 0L
            while (true) {
                delay(33L)
                val nowNanos = SystemClock.elapsedRealtimeNanos()
                val dt = if (previousFrameNanos == 0L) {
                    1f / 30f
                } else {
                    ((nowNanos - previousFrameNanos) / 1_000_000_000f).coerceIn(0.016f, 0.08f)
                }
                previousFrameNanos = nowNanos

                frame = (frame + 1) % 100_000
                val width = canvasSize.width.toFloat()
                val height = canvasSize.height.toFloat()
                if (width > 1f && height > groundInsetPx) {
                    val groundY = height - groundInsetPx
                    if (!snowflakesInitialized) {
                        snowflakes.forEachIndexed { index, flake ->
                            flake.yPx = groundY * index / snowflakes.size.toFloat()
                        }
                        snowflakesInitialized = true
                    }

                    snowflakes.forEachIndexed { index, flake ->
                        flake.yPx += flake.speedPxPerSecond * dt
                        val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, snowDepth)
                        if (SnowfallPhysics.hasLanded(flake.yPx, flake.radiusPx, snowSurfaceY)) {
                            snowDepth = SnowfallPhysics.accumulate(
                                snowDepth,
                                flake.radiusPx * 0.24f,
                                maxSnowDepthPx
                            )
                            flake.yPx = -(10f + (index % 4) * 9f) * density
                        }
                    }

                    if (snowballInFlight && snowballRadius > 0f) {
                        var nextX = snowballCenter.x + snowballVelocity.x * dt
                        var nextY = snowballCenter.y + snowballVelocity.y * dt
                        var nextVelocityX = snowballVelocity.x
                        var nextVelocityY = snowballVelocity.y + 1_850f * dt
                        if (nextX - snowballRadius < 0f) {
                            nextX = snowballRadius
                            nextVelocityX = abs(nextVelocityX) * 0.58f
                        } else if (nextX + snowballRadius > width) {
                            nextX = width - snowballRadius
                            nextVelocityX = -abs(nextVelocityX) * 0.58f
                        }
                        if (nextY - snowballRadius < 2f) {
                            nextY = snowballRadius + 2f
                            nextVelocityY = abs(nextVelocityY) * 0.56f
                        }

                        val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, snowDepth)
                        if (SnowfallPhysics.hasLanded(nextY, snowballRadius, snowSurfaceY) && nextVelocityY > 0f) {
                            val impactX = nextX.coerceIn(snowballRadius, (width - snowballRadius).coerceAtLeast(snowballRadius))
                            snowballCenter = Offset(impactX, snowSurfaceY - snowballRadius)
                            snowballVisible = false
                            snowballInFlight = false
                            snowDepth = SnowfallPhysics.accumulate(
                                snowDepth,
                                snowballRadius * 0.24f,
                                maxSnowDepthPx
                            )
                            val impactParticles = List(16) { index ->
                                val angle = index * (2f * Math.PI.toFloat() / 16f)
                                val speed = 190f + (index % 4) * 52f
                                BurstParticle(
                                    position = Offset(impactX, snowSurfaceY - 2f),
                                    velocity = Offset(
                                        kotlin.math.cos(angle) * speed,
                                        kotlin.math.sin(angle) * speed - 95f
                                    ),
                                    life = 0.62f
                                )
                            }
                            burstParticles = (burstParticles + impactParticles).takeLast(48)
                            snowballRadius = 0f
                            snowballVelocity = Offset.Zero
                        } else {
                            snowballCenter = Offset(nextX, nextY)
                            snowballVelocity = Offset(nextVelocityX, nextVelocityY)
                        }
                    }

                    burstParticles = burstParticles.mapNotNull { particle ->
                        val nextVelocity = Offset(particle.velocity.x, particle.velocity.y + 1_050f * dt)
                        val nextPosition = particle.position + nextVelocity * dt
                        val nextLife = particle.life - dt
                        if (nextLife <= 0f) null
                        else particle.copy(position = nextPosition, velocity = nextVelocity, life = nextLife)
                    }
                }
            }
        }
    }

    Canvas(
        modifier = modifier
            .onSizeChanged { canvasSize = it }
            .pointerInput(Unit) {
                val groundInset = 44.dp.toPx()
                val maxRadius = 28.dp.toPx()
                val horizontalSlop = 8.dp.toPx()
                val clearSlop = 6.dp.toPx()

                awaitEachGesture {
                    val down = awaitFirstDown(requireUnconsumed = false)
                    val pointerId = down.id
                    val gestureStart = down.position
                    var previousPosition = down.position
                    var holdOffset = Offset.Zero
                    var gestureMode = 0 // 0=pending/none, 1=rolling, 2=clearing, 3=holding

                    val velocityTracker = VelocityTracker().also {
                        it.addPosition(android.os.SystemClock.uptimeMillis(), down.position)
                    }
                    val groundY = size.height.toFloat() - groundInset
                    val initialSnowSurfaceY = SnowfallPhysics.surfaceY(groundY, snowDepth)
                    val onSnowball = snowballVisible && !snowballInFlight &&
                        snowballRadius > 5f &&
                        (down.position - snowballCenter).getDistance() <= snowballRadius + 18.dp.toPx()

                    gestureMode = when {
                        onSnowball -> {
                            holdOffset = snowballCenter - down.position
                            3
                        }
                        down.position.y >= initialSnowSurfaceY - maxOf(snowDepth, 8.dp.toPx()) - 22.dp.toPx() &&
                            down.position.y <= groundY + 12.dp.toPx() -> 0
                        else -> -1
                    }

                    var endedNormally = false
                    while (true) {
                        val event = awaitPointerEvent()
                        val change = event.changes.firstOrNull { it.id == pointerId } ?: break

                        if (change.changedToUp()) {
                            if (gestureMode == 3 && snowballRadius > 0f) {
                                velocityTracker.addPosition(change.uptimeMillis, change.position)
                                val velocity = velocityTracker.calculateVelocity()
                                val launchVelocity = Offset(
                                    velocity.x.coerceIn(-2_200f, 2_200f) * 0.72f,
                                    velocity.y.coerceIn(-2_200f, 2_200f) * 0.72f
                                )
                                val speed = kotlin.math.sqrt(
                                    launchVelocity.x * launchVelocity.x + launchVelocity.y * launchVelocity.y
                                )
                                if (speed > 300f) {
                                    snowballVelocity = launchVelocity
                                    snowballInFlight = true
                                } else {
                                    snowballCenter = Offset(
                                        snowballCenter.x,
                                        SnowfallPhysics.surfaceY(groundY, snowDepth) - snowballRadius
                                    )
                                }
                            }
                            if (SnowfallPhysics.shouldConsumeDrag(gestureMode)) {
                                change.consume()
                            }
                            endedNormally = true
                            break
                        }

                        velocityTracker.addPosition(change.uptimeMillis, change.position)
                        val delta = change.position - previousPosition
                        val total = change.position - gestureStart

                        if (gestureMode == 0) {
                            if (abs(total.x) > horizontalSlop && abs(total.x) > abs(total.y) * 1.15f) {
                                gestureMode = 1
                            } else if (total.y < -clearSlop && abs(total.y) > abs(total.x) * 1.15f) {
                                gestureMode = 2
                            }
                        }

                        when (gestureMode) {
                            1 -> {
                                snowballInFlight = false
                                snowballVisible = true
                                snowballRadius = (snowballRadius + abs(delta.x) * 0.075f).coerceAtMost(maxRadius)
                                snowDepth = (snowDepth - abs(delta.x) * 0.018f).coerceAtLeast(0f)
                                val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, snowDepth)
                                val width = size.width.toFloat()
                                snowballCenter = Offset(
                                    change.position.x.coerceIn(snowballRadius, (width - snowballRadius).coerceAtLeast(snowballRadius)),
                                    snowSurfaceY - snowballRadius
                                )
                                snowballVelocity = Offset.Zero
                            }
                            2 -> {
                                snowDepth = (snowDepth - abs(delta.y) * 0.15f).coerceAtLeast(0f)
                                snowballVisible = false
                                snowballInFlight = false
                                snowballRadius = 0f
                                snowballVelocity = Offset.Zero
                            }
                            3 -> {
                                val width = size.width.toFloat()
                                val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, snowDepth)
                                snowballCenter = Offset(
                                    (change.position.x + holdOffset.x).coerceIn(snowballRadius, (width - snowballRadius).coerceAtLeast(snowballRadius)),
                                    (change.position.y + holdOffset.y).coerceIn(
                                        snowballRadius + 2f,
                                        (snowSurfaceY - snowballRadius).coerceAtLeast(snowballRadius + 2f)
                                    )
                                )
                            }
                        }

                        if (SnowfallPhysics.shouldConsumeDrag(gestureMode)) {
                            change.consume()
                        } else if (change.isConsumed) {
                            break
                        }
                        previousPosition = change.position
                    }

                    if (!endedNormally && gestureMode == 3 && snowballRadius > 0f) {
                        snowballCenter = Offset(
                            snowballCenter.x,
                            SnowfallPhysics.surfaceY(groundY, snowDepth) - snowballRadius
                        )
                        snowballInFlight = false
                    }
                }
            }
    ) {
        val widthPx = size.width.coerceAtLeast(1f)
        val groundY = (size.height - groundInsetPx).coerceIn(0f, size.height)
        val depthPx = snowDepth.coerceAtMost(maxSnowDepthPx)
        val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, depthPx)
        val snowPath = Path().apply {
            moveTo(0f, groundY + 2.dp.toPx())
            for (index in 0..18) {
                val x = widthPx * index / 18f
                val wave = sin(index * 1.18f + frame * 0.018f) * (1.1f + depthPx * 0.025f)
                lineTo(x, (snowSurfaceY + wave).coerceIn(0f, groundY + 2.dp.toPx()))
            }
            lineTo(widthPx, groundY + 2.dp.toPx())
            close()
        }

        snowflakes.forEachIndexed { index, flake ->
            val x = (flake.normalizedX * widthPx + sin(frame * 0.025f + index * 0.86f) * 15.dp.toPx())
                .coerceIn(0f, widthPx)
            drawCircle(
                color = Color.White.copy(alpha = 0.66f + (index % 3) * 0.09f),
                radius = flake.radiusPx,
                center = Offset(x, flake.yPx)
            )
        }

        drawPath(snowPath, Color(0xFFEAF6FF).copy(alpha = 0.98f))
        drawLine(
            Color.White.copy(alpha = 0.95f),
            Offset(0f, snowSurfaceY),
            Offset(widthPx, snowSurfaceY),
            strokeWidth = 1.dp.toPx()
        )

        burstParticles.forEach { particle ->
            drawCircle(
                Color.White.copy(alpha = (particle.life / 0.62f).coerceIn(0f, 1f)),
                radius = 2.2.dp.toPx(),
                center = particle.position
            )
        }

        if (snowballVisible && snowballRadius > 0f) {
            drawCircle(
                Color(0xFFB7CAD9).copy(alpha = 0.40f),
                radius = snowballRadius + 3.dp.toPx(),
                center = snowballCenter + Offset(1.5f, 2f)
            )
            drawCircle(Color(0xFFF7FCFF), radius = snowballRadius, center = snowballCenter)
            drawCircle(
                Color.White.copy(alpha = 0.88f),
                radius = snowballRadius * 0.34f,
                center = snowballCenter + Offset(-snowballRadius * 0.3f, -snowballRadius * 0.32f)
            )
        }
    }
}

@androidx.compose.runtime.Composable
private fun TransferProgressBanner(
    progress: Float,
    startedAtElapsedMs: Long,
    fileName: String,
    queueIndex: Int,
    queueSize: Int,
    onCancel: () -> Unit
) {
    var nowElapsedMs by remember { mutableStateOf(SystemClock.elapsedRealtime()) }
    LaunchedEffect(startedAtElapsedMs) {
        while (true) {
            nowElapsedMs = SystemClock.elapsedRealtime()
            delay(1_000L)
        }
    }
    val animatedProgress by animateFloatAsState(
        targetValue = progress.coerceIn(0f, 1f),
        animationSpec = tween(260, easing = FastOutSlowInEasing),
        label = "outgoing-transfer-progress"
    )
    val remainingSeconds = estimateRemainingSeconds(
        progress = progress,
        startedAtElapsedMs = startedAtElapsedMs,
        nowElapsedMs = nowElapsedMs
    )
    val statusText = when {
        startedAtElapsedMs <= 0L -> "در حال آماده‌سازی فایل و اتصال…"
        progress >= 0.999f -> "در حال تأیید فایل در دستگاه مقصد…"
        remainingSeconds != null -> "حدود $remainingSeconds ثانیه باقی مانده"
        else -> "در حال محاسبهٔ زمان باقی‌مانده…"
    }

    Column(
        modifier = Modifier.fillMaxWidth()
            .animateContentSize(animationSpec = tween(230, easing = FastOutSlowInEasing))
            .background(
                Brush.linearGradient(
                    listOf(Color(0xFF15384A), SharePalette.Surface, SharePalette.SurfaceRaised)
                ),
                RoundedCornerShape(20.dp)
            )
            .padding(horizontal = 16.dp, vertical = 15.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(3.dp)
            ) {
                Text(
                    "در حال ارسال فایل",
                    color = SharePalette.Text,
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.Bold
                )
                Text(
                    fileName.ifBlank { "در حال آماده‌سازی…" },
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
            if (queueSize > 1) {
                Surface(
                    color = SharePalette.Primary.copy(alpha = 0.14f),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text(
                        "فایل $queueIndex از $queueSize",
                        modifier = Modifier.padding(horizontal = 9.dp, vertical = 6.dp),
                        color = SharePalette.Primary,
                        style = MaterialTheme.typography.labelSmall,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }
        }
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(
                statusText,
                color = if (progress >= 0.999f) SharePalette.Mint else SharePalette.Muted,
                style = MaterialTheme.typography.bodySmall,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Text(
                "${(animatedProgress * 100).toInt()}٪",
                color = SharePalette.Text,
                style = MaterialTheme.typography.labelLarge,
                fontWeight = FontWeight.Bold
            )
        }
        LinearProgressIndicator(
            progress = animatedProgress,
            modifier = Modifier.fillMaxWidth().height(9.dp).clip(CircleShape),
            color = SharePalette.Mint,
            trackColor = Color.White.copy(alpha = 0.13f)
        )
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.End
        ) {
            SoftTextButton(
                onClick = onCancel,
                contentPadding = PaddingValues(horizontal = 12.dp, vertical = 4.dp)
            ) {
                Icon(
                    Icons.Rounded.Close,
                    contentDescription = null,
                    modifier = Modifier.size(15.dp)
                )
                Spacer(Modifier.width(5.dp))
                Text("لغو ارسال")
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
            Column(modifier = Modifier.weight(1f)) {
                Text("اتصال مستقیم", color = SharePalette.Text, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
            }
        }
        Column(verticalArrangement = Arrangement.spacedBy(9.dp)) {
            ActionButton(modifier = Modifier.fillMaxWidth(), label = "ایجاد گروه", icon = Icons.Rounded.Wifi, accent = SharePalette.Primary, onClick = onCreateGroup)
            ActionButton(modifier = Modifier.fillMaxWidth(), label = "پیوستن به گروه", icon = Icons.Rounded.QrCodeScanner, accent = SharePalette.SurfaceRaised, contentColor = SharePalette.Text, onClick = onJoinGroup)
        }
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
        Text("دستگاه‌های جفت‌شده", color = SharePalette.Muted, style = MaterialTheme.typography.labelLarge)
        wifiDevices.forEach { peer -> DeviceItem(name = peer.name, detail = peer.host, selected = selectedWifiHost == peer.host, icon = Icons.Rounded.Devices, onClick = { onSelectWifi(peer.host) }) }
        ActionButton(modifier = Modifier.fillMaxWidth(), label = if (sending) "در حال ارسال…" else "انتخاب فایل و ارسال", icon = Icons.Rounded.Send, accent = SharePalette.Primary, enabled = !sending, onClick = onSend)
        if (!sending && progress > 0f) {
            ConnectionCard(wifiReceiving, wifiStatus, progress, sending = false, onCancelSend = onCancelSend)
        } else if (!sending) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(7.dp)) {
                Box(Modifier.size(7.dp).background(SharePalette.Mint, CircleShape))
                Text(wifiStatus, color = SharePalette.Muted, style = MaterialTheme.typography.bodySmall, maxLines = 2, overflow = TextOverflow.Ellipsis)
            }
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
            }
            Surface(shape = RoundedCornerShape(10.dp), color = SharePalette.Primary.copy(alpha = 0.12f)) {
                Text("${items.size} فایل", modifier = Modifier.padding(horizontal = 10.dp, vertical = 6.dp),
                    color = SharePalette.Primary, style = MaterialTheme.typography.labelMedium)
            }
        }
        if (items.isEmpty()) {
            Text("هنوز فایلی دریافت نشده است.",
                modifier = Modifier.fillMaxWidth().padding(vertical = 12.dp),
                color = SharePalette.Muted, style = MaterialTheme.typography.bodyMedium)
        } else {
            items.take(40).forEach { item ->
                val (kind, glyph) = receivedFileKind(item)
                Card(
                    modifier = Modifier.fillMaxWidth().softClickable { onOpen(item) },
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
                        SoftTextButton(onClick = { onOpen(item) }) { Text("باز کردن") }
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
            if (sending || progress > 0f) {
                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End) {
                    Text(
                        (animatedProgress * 100).toInt().toString() + "٪",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.labelMedium
                    )
                }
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
    SoftButton(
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
            .softClickable(enabled = enabled, onClick = onClick)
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
                    "نسخهٔ فعلی: " + currentVersion,
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.labelMedium
                )
                Text(
                    "نسخهٔ جدید: " + info.version,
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
            SoftButton(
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
            SoftTextButton(onClick = onDismiss, enabled = !busy) { Text("بعداً") }
        },
        containerColor = SharePalette.Surface,
        titleContentColor = SharePalette.Text,
        textContentColor = SharePalette.Muted
    )
}
