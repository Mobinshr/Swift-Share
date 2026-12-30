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
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.animateContentSize
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.slideOutVertically
import kotlin.math.sin
import kotlin.math.abs
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.changedToUp
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.geometry.Offset
import kotlin.math.cos
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.layout.positionInRoot
import androidx.compose.ui.layout.onGloballyPositioned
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
import androidx.compose.runtime.withFrameNanos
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
    snowfallIntensity: String,
    showTransferDetails: Boolean,
    onCreateGroup: () -> Unit,
    onJoinGroup: () -> Unit,
    groupInvitation: String,
    showGroupInvitationDialog: Boolean,
    onDismissGroupInvitation: () -> Unit,
    onCopyGroupInvitation: () -> Unit,
    showGroupJoinProgressDialog: Boolean,
    onCancelGroupSetup: () -> Unit,
    onDisconnect: () -> Unit,
    canDisconnect: Boolean,
    disconnectNoticeVisible: Boolean,
    disconnectNoticeText: String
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

    val density = LocalDensity.current
    val groundInsetPx = with(density) { 44.dp.toPx() }
    val maxSnowDepthPx = with(density) { 42.dp.toPx() }
    val maxSnowballRadiusPx = with(density) { 28.dp.toPx() }
    val snowTimeState = remember { mutableFloatStateOf(0f) }
    val snowProfileState = remember {
        mutableStateOf(FloatArray(SnowfallPhysics.PROFILE_SEGMENTS))
    }
    val snowGroundLeftState = remember { mutableFloatStateOf(0f) }
    val snowGroundRightState = remember { mutableFloatStateOf(0f) }
    val buildingSnowballRadiusState = remember { mutableFloatStateOf(0f) }
    val buildingSnowballCenterState = remember { mutableStateOf(Offset.Zero) }
    val snowCanvasSizeState = remember { mutableStateOf(androidx.compose.ui.unit.IntSize.Zero) }
    val snowParticlesState = remember { mutableStateOf(emptyList<SnowBurstParticle>()) }
    val snowflakesInitializedState = remember { mutableStateOf(false) }
    val snowballs = remember { mutableStateListOf<InteractiveSnowball>() }
    val snowflakeCount = when (snowfallIntensity) {
        "low" -> 60
        "high" -> 180
        else -> 120
    }
    val snowflakes = remember(density, snowfallIntensity) {
        MutableList(snowflakeCount) { index ->
            val depth = ((index * 37) % 100) / 100f
            SnowfallFlake(
                depth = depth,
                normalizedX = ((index * 29.7f + 13f) % 100f) / 100f,
                xPx = 0f,
                yPx = 0f,
                speedPxPerSecond = density.density * (18f + depth * 50f),
                radiusPx = density.density * (0.7f + depth * depth * 2.4f),
                windPxPerSecond = density.density * (((index % 7) - 3) * 4.5f),
                swayPhase = index * 0.91f,
                gustAmplitudePx = density.density * (4f + (index % 6) * 1.7f),
                gustFrequency = 0.45f + (index % 5) * 0.17f,
                verticalFlutterPxPerSecond = density.density * (1f + (index % 4) * 1.2f),
                rotationSpeedRadiansPerSecond = ((index % 7) - 3) * 0.22f
            )
        }
    }
    val snowGroundYState = remember { mutableFloatStateOf(0f) }
    val waitingWifiIconBoundsState = remember {
        mutableStateOf(androidx.compose.ui.geometry.Rect.Zero)
    }
    val waitingWifiIconBounds = waitingWifiIconBoundsState.value
    val screenOriginState = remember { mutableStateOf(Offset.Zero) }
    val snowCoveredWifiArcs = if (
        !connected && snowEffectEnabled && waitingWifiIconBounds.width > 0f &&
        snowGroundYState.floatValue > 0f &&
        snowGroundRightState.floatValue > snowGroundLeftState.floatValue
    ) {
        val iconCenterX = waitingWifiIconBounds.center.x
        val supportLeft = snowGroundLeftState.floatValue
        val supportRight = snowGroundRightState.floatValue
        if (SnowfallPhysics.isInsideSupport(iconCenterX, supportLeft, supportRight)) {
            val localGroundY = SnowfallPhysics.roundedGroundY(
                snowGroundYState.floatValue,
                iconCenterX,
                supportLeft,
                supportRight,
                22f * density.density
            )
            val localSnowDepth = SnowfallPhysics.depthAtX(
                snowProfileState.value,
                iconCenterX,
                supportLeft,
                supportRight
            )
            val localSnowSurfaceY = SnowfallPhysics.surfaceY(localGroundY, localSnowDepth)
            SnowfallPhysics.coveredWifiArcCount(
                localSnowSurfaceY,
                waitingWifiIconBounds.top,
                waitingWifiIconBounds.height
            )
        } else 0
    } else 0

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

    LaunchedEffect(snowfallIntensity) {
        snowflakesInitializedState.value = false
    }

    LaunchedEffect(snowEffectEnabled, lifecycleStarted, connected) {
        if (snowEffectEnabled && lifecycleStarted && !connected) {
            var previousFrameNanos = 0L
            while (true) {
                val nowNanos = withFrameNanos { it }
                val dt = if (previousFrameNanos == 0L) {
                    1f / 60f
                } else {
                    ((nowNanos - previousFrameNanos) / 1_000_000_000f).coerceIn(0.001f, 0.05f)
                }
                previousFrameNanos = nowNanos

                snowTimeState.floatValue = (snowTimeState.floatValue + dt) % 3_600f
                val width = snowCanvasSizeState.value.width.toFloat()
                val height = snowCanvasSizeState.value.height.toFloat()
                if (width > 1f && height > groundInsetPx) {
                    val groundY = (snowGroundYState.floatValue.takeIf { it > 0f } ?: (height - groundInsetPx))
                        .coerceIn(groundInsetPx, height - 4f)
                    val snowLeft = snowGroundLeftState.floatValue.coerceIn(0f, width)
                    val snowSupportMeasured = snowGroundRightState.floatValue > snowLeft + 1f
                    val snowRight = snowGroundRightState.floatValue
                        .takeIf { snowSupportMeasured }?.coerceIn(snowLeft + 1f, width) ?: width
                    val supportWidth = (snowRight - snowLeft).coerceAtLeast(1f)
                    if (!snowflakesInitializedState.value && snowSupportMeasured) {
                        snowflakes.forEachIndexed { index, flake ->
                            flake.yPx = SnowfallPhysics.staggeredSnowflakeSpawnY(
                                index, snowflakes.size, height
                            )
                            flake.xPx = width * flake.normalizedX
                        }
                        snowflakesInitializedState.value = true
                    }

                    val sideFadeDistance = 68f * density.density
                    snowflakes.forEachIndexed { index, flake ->
                        val previousX = flake.xPx
                        val previousY = flake.yPx
                        val phase = snowTimeState.floatValue * 1.92f + flake.swayPhase
                        val gust = sin(
                            snowTimeState.floatValue * 0.48f + flake.swayPhase * 1.73f
                        ) * flake.gustAmplitudePx
                        val crosswind = sin(phase) * 4.5f * density.density
                        val verticalFlutter = sin(phase * 0.7f) * flake.verticalFlutterPxPerSecond
                        flake.xPx += (flake.windPxPerSecond + gust + crosswind) * dt
                        flake.rotationRadians += flake.rotationSpeedRadiansPerSecond * dt
                        if (flake.xPx < -flake.radiusPx) {
                            flake.xPx = width + flake.radiusPx
                        } else if (flake.xPx > width + flake.radiusPx) {
                            flake.xPx = -flake.radiusPx
                        }
                        flake.yPx += (flake.speedPxPerSecond + verticalFlutter) * dt

                        val segment = if (snowSupportMeasured &&
                            SnowfallPhysics.isInsideSupport(flake.xPx, snowLeft, snowRight)) {
                            SnowfallPhysics.segmentIndex(flake.xPx, snowLeft, snowRight)
                        } else null
                        if (segment != null) {
                            val localDepth = SnowfallPhysics.depthAt(snowProfileState.value, segment)
                            val localGroundY = SnowfallPhysics.roundedGroundY(
                                groundY, flake.xPx, snowLeft, snowRight, 22f * density.density
                            )
                            val snowSurfaceY = SnowfallPhysics.surfaceY(localGroundY, localDepth)
                            flake.alpha = 0.82f + (index % 4) * 0.045f
                            val landingFraction = SnowfallPhysics.landingFraction(
                                previousY, flake.yPx, flake.radiusPx, snowSurfaceY
                            )
                            if (landingFraction != null) {
                                val impactX = previousX + (flake.xPx - previousX) * landingFraction
                                val impactSegment = SnowfallPhysics.segmentIndex(impactX, snowLeft, snowRight)
                                if (impactSegment != null) {
                                    snowProfileState.value = SnowfallPhysics.accumulateAt(
                                        snowProfileState.value,
                                        impactSegment,
                                        flake.radiusPx * (0.13f + (index % 3) * 0.018f),
                                        maxSnowDepthPx
                                    )
                                }
                                flake.yPx = -(12f + (index % 5) * 11f) * density.density
                                flake.normalizedX = kotlin.random.Random.nextFloat()
                                flake.xPx = width * flake.normalizedX
                                flake.alpha = 1f
                            }
                        } else {
                            flake.alpha = SnowfallPhysics.edgeFadeAlpha(
                                flake.yPx + flake.radiusPx, height, sideFadeDistance
                            )
                        }
                        if (flake.yPx >= height) {
                            flake.normalizedX = kotlin.random.Random.nextFloat()
                            flake.xPx = width * flake.normalizedX
                            flake.yPx = -(14f + (index % 6) * 12f) * density.density
                            flake.alpha = 1f
                        }
                    }

                    snowballs.toList().forEach { ball ->
                        if (ball.isOnSnowPile && !ball.isFlying) {
                            val localGroundY = SnowfallPhysics.roundedGroundY(
                                groundY, ball.center.x, snowLeft, snowRight, 22f * density.density
                            )
                            val currentSurface = SnowfallPhysics.surfaceYAt(
                                localGroundY, snowProfileState.value, ball.center.x, snowLeft, snowRight
                            )
                            ball.center = Offset(ball.center.x, currentSurface - ball.radiusPx)
                        }
                        if (!ball.isFlying) return@forEach

                        if (ball.topReturnDelaySeconds > 0f) {
                            ball.topReturnDelaySeconds = (ball.topReturnDelaySeconds - dt).coerceAtLeast(0f)
                            if (ball.topReturnDelaySeconds == 0f) {
                                ball.center = Offset(ball.center.x, -ball.radiusPx + 1f)
                            }
                            ball.rotationRadians += ball.angularVelocity * dt
                            return@forEach
                        }

                        val previous = ball.center
                        val nextX = previous.x + ball.velocity.x * dt
                        val nextY = previous.y + ball.velocity.y * dt
                        val airDrag = kotlin.math.exp(-0.035f * dt)
                        val velocityX = ball.velocity.x * airDrag
                        val velocityY = ball.velocity.y + 1_600f * dt
                        ball.angularVelocity = (velocityX / ball.radiusPx.coerceAtLeast(5f)) * 0.72f
                        ball.rotationRadians += ball.angularVelocity * dt

                        if (SnowfallPhysics.hasExitedHorizontally(nextX, ball.radiusPx, width)) {
                            snowballs.remove(ball)
                            return@forEach
                        }

                        val cardTop = snowGroundYState.floatValue
                        val contactSurfaceY = SnowfallPhysics.surfaceYAt(
                            cardTop, snowProfileState.value, nextX, snowLeft, snowRight
                        )
                        val impactX = SnowfallPhysics.cardTopImpactX(
                            previous.x, previous.y, nextX, nextY, ball.radiusPx,
                            snowLeft, contactSurfaceY, snowRight
                        )
                        if (impactX != null && velocityY > 0f) {
                            snowProfileState.value = SnowfallPhysics.depositSnowMassAt(
                                snowProfileState.value,
                                impactX,
                                snowLeft,
                                snowRight,
                                ball.snowMass,
                                maxSnowDepthPx,
                                ball.radiusPx
                            )
                            snowballs.remove(ball)
                            snowParticlesState.value = (snowParticlesState.value +
                                snowBurst(Offset(impactX, contactSurfaceY))).takeLast(240)
                            return@forEach
                        }

                        if (!ball.hasExitedTop && ball.velocity.y < -280f && nextY + ball.radiusPx < -2f) {
                            val returnVelocity = SnowfallPhysics.returnVelocityAtTop(velocityX, velocityY)
                            ball.center = Offset(nextX, -ball.radiusPx - 8f)
                            ball.velocity = Offset(returnVelocity.x, returnVelocity.y)
                            ball.hasExitedTop = true
                            ball.topReturnDelaySeconds = 0.16f
                            ball.angularVelocity = -ball.angularVelocity * 0.82f
                            return@forEach
                        }

                        if (SnowfallPhysics.hasLanded(nextY, ball.radiusPx, height - 4f) && velocityY > 0f) {
                            val impact = Offset(
                                nextX.coerceIn(ball.radiusPx, (width - ball.radiusPx).coerceAtLeast(ball.radiusPx)),
                                height - ball.radiusPx - 2f
                            )
                            snowballs.remove(ball)
                            snowParticlesState.value =
                                (snowParticlesState.value + snowBurst(impact)).takeLast(240)
                        } else {
                            ball.center = Offset(nextX, nextY)
                            ball.velocity = Offset(velocityX, velocityY)
                        }
                    }

                    snowParticlesState.value = snowParticlesState.value.mapNotNull { particle ->
                        val velocity = Offset(particle.velocity.x, particle.velocity.y + 1_050f * dt)
                        val position = particle.position + velocity * dt
                        val life = particle.life - dt
                        if (life <= 0f) null
                        else particle.copy(position = position, velocity = velocity, life = life)
                    }
                }
            }
        } else if (connected || !snowEffectEnabled) {
            delay(600) // Let the canvas fade out before dropping the snow.
            snowProfileState.value = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
            snowballs.clear()
            snowParticlesState.value = emptyList()
            buildingSnowballRadiusState.floatValue = 0f
            snowflakesInitializedState.value = false
        }
    }

    Box(
        modifier = Modifier.fillMaxSize()
            .onGloballyPositioned { screenOriginState.value = it.positionInRoot() }
            .pointerInput(snowEffectEnabled, connected) {
            if (snowEffectEnabled && !connected) {
                awaitEachGesture {
                    val down = awaitFirstDown(
                        requireUnconsumed = false,
                        pass = PointerEventPass.Initial
                    )
                    val pointerId = down.id
                    val start = down.position
                    var previous = down.position
                    var holdOffset = Offset.Zero
                    var heldBall: InteractiveSnowball? = null
                    var gestureMode = 0 // 0=pending/none, 1=rolling, 2=clearing, 3=holding
                    var gestureFinished = false
                    var buildingRadius = 0f
                    var buildingSnowMass = 0f
                    var buildingCenter = Offset.Zero
                    val velocityTracker = VelocityTracker().also {
                        it.addPosition(android.os.SystemClock.uptimeMillis(), down.position)
                    }
                    val groundY = (snowGroundYState.floatValue.takeIf { it > 0f } ?: (size.height - groundInsetPx))
                        .coerceIn(groundInsetPx, size.height.toFloat() - 4f)
                    val snowLeft = snowGroundLeftState.floatValue
                    val snowSupportMeasured = snowGroundRightState.floatValue > snowLeft + 1f
                    val snowRight = snowGroundRightState.floatValue
                        .takeIf { snowSupportMeasured } ?: size.width.toFloat()
                    val localDepth = SnowfallPhysics.depthAtX(
                        snowProfileState.value, down.position.x, snowLeft, snowRight
                    )
                    val snowSurfaceY = SnowfallPhysics.surfaceY(groundY, localDepth)
                    val maxSnowDepth = SnowfallPhysics.maximumDepth(snowProfileState.value)
                    val hitBall = snowballs.lastOrNull { ball ->
                        !ball.isFlying && (down.position - ball.center).getDistance() <= ball.radiusPx + 18.dp.toPx()
                    }

                    gestureMode = when {
                        hitBall != null -> {
                            heldBall = hitBall
                            hitBall.isOnSnowPile = false
                            holdOffset = hitBall.center - down.position
                            down.consume()
                            3
                        }
                        snowSupportMeasured && down.position.x in snowLeft..snowRight &&
                            down.position.y >= snowSurfaceY - maxOf(maxSnowDepth, 8.dp.toPx()) - 24.dp.toPx() &&
                            down.position.y <= groundY + 12.dp.toPx() -> 0
                        else -> -1
                    }

                    while (true) {
                        val event = awaitPointerEvent(PointerEventPass.Initial)
                        val change = event.changes.firstOrNull { it.id == pointerId } ?: break

                        if (change.changedToUp()) {
                            when (gestureMode) {
                                1 -> {
                                    val retainedRadius = SnowfallPhysics.retainedSnowballRadius(
                                        buildingRadius, buildingSnowMass, 6.dp.toPx()
                                    )
                                    if (retainedRadius != null) {
                                        velocityTracker.addPosition(change.uptimeMillis, change.position)
                                        val velocity = velocityTracker.calculateVelocity()
                                        val launch = Offset(
                                            velocity.x.coerceIn(-2_800f, 2_800f) * 0.88f,
                                            velocity.y.coerceIn(-2_800f, 2_800f) * 0.88f
                                        )
                                        val speed = kotlin.math.sqrt(launch.x * launch.x + launch.y * launch.y)
                                        val shouldLaunch = speed > 320f
                                        val retainedCenter = Offset(
                                            buildingCenter.x,
                                            buildingCenter.y - (retainedRadius - buildingRadius)
                                        )
                                        val launchVelocity = Offset(
                                            launch.x,
                                            SnowfallPhysics.upwardExitVelocity(
                                                retainedCenter.y, retainedRadius, launch.y, 1_600f
                                            )
                                        )
                                        snowballs.add(
                                            InteractiveSnowball(
                                                center = retainedCenter,
                                                radiusPx = retainedRadius,
                                                snowMass = buildingSnowMass,
                                                velocity = if (shouldLaunch) launchVelocity else Offset.Zero,
                                                isFlying = shouldLaunch,
                                                isOnSnowPile = !shouldLaunch,
                                                angularVelocity = if (shouldLaunch) {
                                                    launchVelocity.x / retainedRadius.coerceAtLeast(5f) * 0.82f
                                                } else 0f
                                            )
                                        )
                                    }
                                    buildingSnowballRadiusState.floatValue = 0f
                                }
                                3 -> {
                                    val ball = heldBall
                                    if (ball != null) {
                                        velocityTracker.addPosition(change.uptimeMillis, change.position)
                                        val velocity = velocityTracker.calculateVelocity()
                                        val launch = Offset(
                                            velocity.x.coerceIn(-2_800f, 2_800f) * 0.88f,
                                            velocity.y.coerceIn(-2_800f, 2_800f) * 0.88f
                                        )
                                        val speed = kotlin.math.sqrt(launch.x * launch.x + launch.y * launch.y)
                                        ball.center = change.position + holdOffset
                                        if (speed > 300f) {
                                            ball.velocity = Offset(
                                                launch.x,
                                                SnowfallPhysics.upwardExitVelocity(
                                                    ball.center.y, ball.radiusPx, launch.y, 1_600f
                                                )
                                            )
                                            ball.angularVelocity = ball.velocity.x / ball.radiusPx.coerceAtLeast(5f) * 0.82f
                                            ball.isOnSnowPile = false
                                            ball.isFlying = true
                                        } else {
                                            ball.velocity = Offset.Zero
                                            ball.angularVelocity = 0f
                                            ball.isFlying = false
                                            ball.isOnSnowPile = true
                                        }
                                    }
                                }
                            }
                            if (gestureMode in 1..3) change.consume()
                            gestureFinished = true
                            break
                        }

                        velocityTracker.addPosition(change.uptimeMillis, change.position)
                        val delta = change.position - previous
                        val total = change.position - start
                        if (gestureMode == 0) {
                            if (abs(total.x) > 8.dp.toPx() && abs(total.x) > abs(total.y) * 1.15f) {
                                gestureMode = 1
                            } else if (total.y < -70.dp.toPx() && abs(total.y) > abs(total.x) * 1.15f) {
                                gestureMode = 2
                            }
                        }

                        // Keep the list from scrolling while a long upward clear swipe builds.
                        if (gestureMode == 0 && total.y < -6.dp.toPx() && abs(total.y) > abs(total.x)) {
                            change.consume()
                        }

                        when (gestureMode) {
                            1 -> {
                                val snowLeft = snowGroundLeftState.floatValue
                                val snowRight = snowGroundRightState.floatValue
                                    .takeIf { it > snowLeft + 1f } ?: size.width.toFloat()
                                val rollingX = change.position.x.coerceIn(snowLeft, snowRight)
                                val scoop = SnowfallPhysics.scoopAt(
                                    snowProfileState.value,
                                    rollingX,
                                    snowLeft,
                                    snowRight,
                                    buildingRadius,
                                    abs(delta.x)
                                )
                                snowProfileState.value = scoop.profile
                                buildingSnowMass += scoop.removedMass
                                buildingRadius = (buildingRadius + scoop.removedDepth * 0.55f)
                                    .coerceAtMost(maxSnowballRadiusPx)
                                val boundedX = rollingX.coerceIn(
                                    snowLeft + buildingRadius,
                                    (snowRight - buildingRadius).coerceAtLeast(snowLeft + buildingRadius)
                                )
                                val localGroundY = SnowfallPhysics.roundedGroundY(
                                    groundY, boundedX, snowLeft, snowRight, 22f * density.density
                                )
                                buildingCenter = Offset(
                                    boundedX,
                                    SnowfallPhysics.surfaceYAt(
                                        localGroundY, snowProfileState.value, boundedX, snowLeft, snowRight
                                    ) - buildingRadius
                                )
                                buildingSnowballCenterState.value = buildingCenter
                                buildingSnowballRadiusState.floatValue = buildingRadius
                            }
                            2 -> {
                                snowProfileState.value = FloatArray(SnowfallPhysics.PROFILE_SEGMENTS)
                                buildingSnowballRadiusState.floatValue = 0f
                            }
                            3 -> {
                                val ball = heldBall
                                if (ball != null) {
                                    val width = size.width.toFloat()
                                    ball.center = Offset(
                                        (change.position.x + holdOffset.x).coerceIn(ball.radiusPx, (width - ball.radiusPx).coerceAtLeast(ball.radiusPx)),
                                        (change.position.y + holdOffset.y).coerceIn(ball.radiusPx + 2f, (size.height.toFloat() - ball.radiusPx - 2f).coerceAtLeast(ball.radiusPx + 2f))
                                    )
                                }
                            }
                        }

                        if (gestureMode in 1..3) {
                            change.consume()
                        } else if (gestureMode == -1 && change.isConsumed) {
                            break
                        }
                        previous = change.position
                    }

                    if (!gestureFinished) {
                        heldBall?.let {
                            it.isFlying = false
                            it.isOnSnowPile = true
                            it.velocity = Offset.Zero
                            it.angularVelocity = 0f
                        }
                        if (gestureMode == 1) {
                            val retainedRadius = SnowfallPhysics.retainedSnowballRadius(
                                buildingRadius, buildingSnowMass, 6.dp.toPx()
                            )
                            if (retainedRadius != null) {
                                snowballs.add(
                                    InteractiveSnowball(
                                        center = Offset(
                                            buildingCenter.x,
                                            buildingCenter.y - (retainedRadius - buildingRadius)
                                        ),
                                        radiusPx = retainedRadius,
                                        snowMass = buildingSnowMass,
                                        isOnSnowPile = true
                                    )
                                )
                            }
                        }
                        buildingSnowballRadiusState.floatValue = 0f
                    }
                }
            }
        }
    ) {
        LazyColumn(
            modifier = Modifier.fillMaxSize(),
            contentPadding = PaddingValues(horizontal = 18.dp, vertical = 14.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            item { HomeTopBar(updateAvailable, hasUnreadChatMessages, onOpenUpdates, onOpenSettings, onOpenChat) }
            if (!connected) {
                // Push the waiting indicator and card down to leave more sky for the snow.
                item { Spacer(Modifier.fillParentMaxHeight(0.18f)) }
            }
            item {
                ConnectionStatusBanner(
                    connected = connected,
                    deviceName = wifiDevices.firstOrNull { it.host == selectedWifiHost }?.name
                        ?: wifiDevices.firstOrNull()?.name,
                    snowEffectEnabled = snowEffectEnabled,
                    onWifiIconPositioned = { bounds -> waitingWifiIconBoundsState.value = bounds }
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
                        showDetails = showTransferDetails,
                        onCancel = onCancelSend
                    )
                }
            }
            if (!connected) {
                item {
                    ConnectionHeroCard(
                        onCreateGroup = onCreateGroup,
                        onJoinGroup = onJoinGroup,
                        onSnowGroundChanged = { y, left, right ->
                            snowGroundYState.floatValue = y
                            snowGroundLeftState.floatValue = left
                            snowGroundRightState.floatValue = right
                        }
                    )
                }
            } else {
                item {
                    ConnectedDashboard(
                        wifiDevices = wifiDevices, selectedWifiHost = selectedWifiHost, wifiStatus = wifiStatus,
                        wifiReceiving = wifiReceiving, sending = sending, progress = progress,
                        onSelectWifi = onSelectWifi, onSend = onSend, onCancelSend = onCancelSend,
                        onDisconnect = onDisconnect, canDisconnect = canDisconnect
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

        val snowAlpha by animateFloatAsState(
            targetValue = if (snowEffectEnabled && !connected) 1f else 0f,
            animationSpec = tween(550),
            label = "snowAlpha"
        )
        if (snowAlpha > 0.01f) {
            SnowfallCanvas(
                modifier = Modifier.fillMaxSize().graphicsLayer { alpha = snowAlpha },
                timeState = snowTimeState,
                snowProfileState = snowProfileState,
                groundYState = snowGroundYState,
                groundLeftState = snowGroundLeftState,
                groundRightState = snowGroundRightState,
                flakes = snowflakes,
                snowballs = snowballs,
                particlesState = snowParticlesState,
                buildingRadiusState = buildingSnowballRadiusState,
                buildingCenterState = buildingSnowballCenterState,
                onSizeChanged = { snowCanvasSizeState.value = it }
            )
        }

        if (!connected && waitingWifiIconBounds.width > 0f && waitingWifiIconBounds.height > 0f) {
            SnowAwareWifiIcon(
                snowCoveredArcCount = snowCoveredWifiArcs,
                tint = SharePalette.Primary,
                modifier = Modifier
                    // Absolute: in RTL the default TopStart is the right edge, which pushed the icon off screen.
                    .align(androidx.compose.ui.AbsoluteAlignment.TopLeft)
                    .size(
                        with(density) { waitingWifiIconBounds.width.toDp() },
                        with(density) { waitingWifiIconBounds.height.toDp() }
                    )
                    .graphicsLayer {
                        translationX = waitingWifiIconBounds.left - screenOriginState.value.x
                        translationY = waitingWifiIconBounds.top - screenOriginState.value.y
                    }
            )
        }

        AnimatedVisibility(
            visible = disconnectNoticeVisible,
            modifier = Modifier.align(Alignment.BottomCenter).padding(horizontal = 18.dp, vertical = 22.dp),
            enter = fadeIn(tween(180)) + slideInVertically(tween(180)) { it / 3 },
            exit = fadeOut(tween(220)) + slideOutVertically(tween(220)) { it / 3 }
        ) {
            Surface(shape = RoundedCornerShape(18.dp), color = Color(0xFF173B3B), shadowElevation = 12.dp) {
                Row(
                    modifier = Modifier.padding(horizontal = 18.dp, vertical = 13.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(9.dp)
                ) {
                    Icon(Icons.Rounded.CheckCircle, contentDescription = null, tint = SharePalette.Mint)
                    Text(disconnectNoticeText, color = Color.White, fontWeight = FontWeight.SemiBold)
                }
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
            dismissButton = { SoftTextButton(onClick = onDismissGroupInvitation) { Text("لغو اتصال") } },
            containerColor = SharePalette.Surface,
            titleContentColor = SharePalette.Text,
            textContentColor = SharePalette.Muted
        )
    }

    if (showGroupJoinProgressDialog) {
        AlertDialog(
            onDismissRequest = onCancelGroupSetup,
            title = { Text("در حال آماده‌سازی اتصال") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
                    Text(wifiStatus, color = SharePalette.Muted)
                }
            },
            confirmButton = {
                SoftTextButton(onClick = onCancelGroupSetup) { Text("لغو اتصال") }
            },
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


@androidx.compose.runtime.Composable
private fun ConnectionStatusBanner(
    connected: Boolean,
    deviceName: String?,
    snowEffectEnabled: Boolean,
    onWifiIconPositioned: (androidx.compose.ui.geometry.Rect) -> Unit
) {
    val iconScale by animateFloatAsState(
        targetValue = if (connected) 1f else 0.94f,
        animationSpec = tween(260, easing = FastOutSlowInEasing),
        label = "connection-status-scale"
    )
    Box(
        modifier = Modifier.fillMaxWidth()
            .height(if (!connected && snowEffectEnabled) 36.dp else 44.dp),
        contentAlignment = if (!connected && snowEffectEnabled) {
            Alignment.BottomCenter
        } else {
            Alignment.Center
        }
    ) {
        if (connected) {
            Surface(
                modifier = Modifier.heightIn(min = 44.dp).animateContentSize(
                    animationSpec = tween(240, easing = FastOutSlowInEasing)
                ),
                shape = RoundedCornerShape(50),
                color = SharePalette.Mint.copy(alpha = 0.13f),
                border = BorderStroke(1.dp, SharePalette.Mint.copy(alpha = 0.28f))
            ) {
                Row(
                    modifier = Modifier.padding(horizontal = 17.dp, vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(9.dp)
                ) {
                    Icon(
                        Icons.Rounded.CheckCircle,
                        contentDescription = "اتصال برقرار است",
                        tint = SharePalette.Mint,
                        modifier = Modifier.size(21.dp).graphicsLayer {
                            scaleX = iconScale
                            scaleY = iconScale
                        }
                    )
                    Text(
                        deviceName?.takeIf { it.isNotBlank() }?.let { "متصل به $it" }
                            ?: "اتصال برقرار است",
                        color = SharePalette.Text,
                        style = MaterialTheme.typography.labelLarge,
                        fontWeight = FontWeight.SemiBold,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }
            }
        } else {
            DisposableEffect(Unit) {
                onDispose { onWifiIconPositioned(androidx.compose.ui.geometry.Rect.Zero) }
            }
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.Center
            ) {
                Box(
                    modifier = Modifier.size(21.dp).onGloballyPositioned { coordinates ->
                        val position = coordinates.positionInRoot()
                        onWifiIconPositioned(
                            androidx.compose.ui.geometry.Rect(
                                position.x,
                                position.y,
                                position.x + coordinates.size.width,
                                position.y + coordinates.size.height
                            )
                        )
                    }
                )
                Spacer(Modifier.width(9.dp))
                Text(
                    "در انتظار اتصال",
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = FontWeight.SemiBold,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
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
    showDetails: Boolean,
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
            if (showDetails) {
                Text(
                    statusText,
                    color = if (progress >= 0.999f) SharePalette.Mint else SharePalette.Muted,
                    style = MaterialTheme.typography.bodySmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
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
private fun SnowAwareWifiIcon(
    snowCoveredArcCount: Int,
    tint: Color,
    modifier: Modifier = Modifier
) {
    val iconScale by animateFloatAsState(
        targetValue = 0.94f,
        animationSpec = tween(260, easing = FastOutSlowInEasing),
        label = "connection-status-scale"
    )
    val covered = snowCoveredArcCount.coerceIn(0, 3)

    Box(
        modifier = modifier.graphicsLayer {
            scaleX = iconScale
            scaleY = iconScale
        }
    ) {
        // Use the original Material rounded Wi-Fi glyph from the earlier Android UI.
        Icon(
            imageVector = Icons.Rounded.Wifi,
            contentDescription = null,
            tint = tint,
            modifier = Modifier.fillMaxSize()
        )

        // Recolor the original glyph's own vector components as snow reaches them:
        // dot first, then the inner band, and finally the outer band.
        if (covered > 0) {
            Canvas(Modifier.fillMaxSize()) {
                val scaleX = size.width / 24f
                val scaleY = size.height / 24f
                fun x(value: Float) = value * scaleX
                fun y(value: Float) = value * scaleY
                val red = Color(0xFFFF5964)

                if (covered >= 1) {
                    val dot = Path().apply {
                        moveTo(x(9f), y(17f))
                        lineTo(x(10f), y(18f))
                        lineTo(x(11f), y(17f))
                        cubicTo(x(10.45f), y(16.45f), x(9.55f), y(16.45f), x(9f), y(17f))
                        close()
                    }
                    drawPath(dot, red)
                }

                if (covered >= 2) {
                    val innerBand = Path().apply {
                        moveTo(x(5f), y(13f))
                        lineTo(x(6.41f), y(14.41f))
                        cubicTo(x(8.36f), y(12.46f), x(11.64f), y(12.46f), x(13.59f), y(14.41f))
                        lineTo(x(15f), y(13f))
                        cubicTo(x(12.27f), y(10.27f), x(7.73f), y(10.27f), x(5f), y(13f))
                        close()
                    }
                    drawPath(innerBand, red)
                }

                if (covered >= 3) {
                    val outerBand = Path().apply {
                        moveTo(x(1f), y(9f))
                        lineTo(x(2.41f), y(10.41f))
                        cubicTo(x(7.19f), y(5.63f), x(14.81f), y(5.63f), x(19.59f), y(10.41f))
                        lineTo(x(21f), y(9f))
                        cubicTo(x(15.44f), y(3.44f), x(6.57f), y(3.44f), x(1f), y(9f))
                        close()
                    }
                    drawPath(outerBand, red)
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
private fun ConnectionHeroCard(
    onCreateGroup: () -> Unit,
    onJoinGroup: () -> Unit,
    onSnowGroundChanged: (y: Float, left: Float, right: Float) -> Unit
) {
    Column(
        modifier = Modifier.fillMaxWidth()
            .onGloballyPositioned { coordinates ->
                val position = coordinates.positionInRoot()
                onSnowGroundChanged(position.y, position.x, position.x + coordinates.size.width)
            }
            .animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
        .background(Brush.linearGradient(listOf(Color(0xFF1B3B50), Color(0xFF14283D), SharePalette.Surface)), RoundedCornerShape(22.dp))
        .padding(19.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Row(
            modifier = Modifier.fillMaxWidth().height(48.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.Center
        ) {
            Surface(
                modifier = Modifier.size(48.dp),
                shape = RoundedCornerShape(16.dp),
                color = SharePalette.Primary.copy(alpha = 0.14f)
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Icon(
                        Icons.Rounded.Wifi,
                        contentDescription = null,
                        tint = SharePalette.Primary,
                        modifier = Modifier.size(25.dp)
                    )
                }
            }
            Spacer(Modifier.width(10.dp))
            Text(
                "اتصال مستقیم",
                color = SharePalette.Text,
                style = MaterialTheme.typography.titleLarge,
                fontWeight = FontWeight.Bold,
                textAlign = TextAlign.Center,
                maxLines = 1
            )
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
    onSelectWifi: (String) -> Unit, onSend: () -> Unit, onCancelSend: () -> Unit,
    onDisconnect: () -> Unit, canDisconnect: Boolean
) {
    Column(modifier = Modifier.fillMaxWidth().animateContentSize(animationSpec = tween(280, easing = FastOutSlowInEasing))
        .background(Brush.linearGradient(listOf(Color(0xFF173B3B), SharePalette.Surface, SharePalette.SurfaceRaised)), RoundedCornerShape(22.dp))
        .padding(18.dp), verticalArrangement = Arrangement.spacedBy(13.dp)) {
        Text("دستگاه‌های جفت‌شده", color = SharePalette.Muted, style = MaterialTheme.typography.labelLarge)
        wifiDevices.forEach { peer -> DeviceItem(name = peer.name, detail = peer.host, selected = selectedWifiHost == peer.host, icon = Icons.Rounded.Devices, onClick = { onSelectWifi(peer.host) }) }
        ActionButton(modifier = Modifier.fillMaxWidth(), label = if (sending) "در حال ارسال…" else "انتخاب فایل و ارسال", icon = Icons.Rounded.Send, accent = SharePalette.Primary, enabled = !sending, onClick = onSend)
        ActionButton(
            modifier = Modifier.fillMaxWidth(),
            label = "قطع اتصال",
            icon = Icons.Rounded.Close,
            accent = Color(0xFF5A2D3A),
            contentColor = Color.White,
            enabled = canDisconnect,
            onClick = onDisconnect
        )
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
