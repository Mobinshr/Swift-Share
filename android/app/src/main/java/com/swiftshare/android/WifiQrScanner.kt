package com.swiftshare.android

import android.graphics.ImageFormat
import androidx.camera.core.Camera
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.gestures.detectTransformGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import androidx.camera.core.ExperimentalGetImage
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.NotFoundException
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import java.util.EnumMap
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

@Composable
internal fun WifiQrScannerDialog(
    onQrDetected: (String) -> Unit,
    onDismiss: () -> Unit
) {
    Dialog(
        onDismissRequest = onDismiss,
        properties = DialogProperties(usePlatformDefaultWidth = false)
    ) {
        Surface(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 18.dp),
            shape = MaterialTheme.shapes.extraLarge,
            color = MaterialTheme.colorScheme.surface
        ) {
            Column(
                modifier = Modifier.padding(18.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Text(AppLanguage.text("اسکن کد اتصال"), style = MaterialTheme.typography.titleLarge)
                Text(
                    AppLanguage.text("کد QR نمایش‌داده‌شده در برنامه ویندوز را داخل کادر دوربین قرار دهید."),
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                CameraQrPreview(
                    onQrDetected = onQrDetected,
                    modifier = Modifier.fillMaxWidth().height(340.dp)
                )
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.End
                ) {
                    SoftTextButton(onClick = onDismiss) { Text(AppLanguage.text("لغو اتصال")) }
                }
            }
        }
    }
}

@OptIn(ExperimentalGetImage::class)
@Composable
private fun CameraQrPreview(
    onQrDetected: (String) -> Unit,
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val currentCallback = rememberUpdatedState(onQrDetected)
    val previewView = remember(context) {
        PreviewView(context).apply {
            scaleType = PreviewView.ScaleType.FILL_CENTER
        }
    }
    var cameraError by remember { mutableStateOf<String?>(null) }
    var activeCamera by remember(previewView) { mutableStateOf<Camera?>(null) }

    Box(
        modifier = modifier.pointerInput(activeCamera) {
            detectTransformGestures { _, _, zoomChange, _ ->
                val camera = activeCamera ?: return@detectTransformGestures
                val zoomState = camera.cameraInfo.zoomState.value
                    ?: return@detectTransformGestures
                val nextZoom = (zoomState.zoomRatio * zoomChange)
                    .coerceIn(zoomState.minZoomRatio, zoomState.maxZoomRatio)
                camera.cameraControl.setZoomRatio(nextZoom)
            }
        }
    ) {
        AndroidView(
            factory = { previewView },
            modifier = Modifier.fillMaxWidth().height(340.dp)
        )
        Surface(
            modifier = Modifier.align(Alignment.BottomCenter).padding(10.dp),
            color = MaterialTheme.colorScheme.surface.copy(alpha = 0.88f),
            shape = MaterialTheme.shapes.medium
        ) {
            Text(
                AppLanguage.text("برای بزرگ‌نمایی، دو انگشت را باز یا جمع کن"),
                modifier = Modifier.padding(horizontal = 10.dp, vertical = 7.dp),
                style = MaterialTheme.typography.labelSmall,
                color = MaterialTheme.colorScheme.onSurface
            )
        }
        cameraError?.let { message ->
            Text(
                message,
                modifier = Modifier.align(Alignment.Center).padding(16.dp),
                color = MaterialTheme.colorScheme.error
            )
        }
    }

    DisposableEffect(previewView, lifecycleOwner) {
        val executor = Executors.newSingleThreadExecutor()
        val disposed = AtomicBoolean(false)
        val resultDelivered = AtomicBoolean(false)
        val providerFuture = ProcessCameraProvider.getInstance(context)
        var provider: ProcessCameraProvider? = null

        val hints = EnumMap<DecodeHintType, Any>(DecodeHintType::class.java).apply {
            put(DecodeHintType.POSSIBLE_FORMATS, listOf(BarcodeFormat.QR_CODE))
            put(DecodeHintType.TRY_HARDER, true)
        }
        val reader = MultiFormatReader().apply { setHints(hints) }
        val analysis = ImageAnalysis.Builder()
            .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
            .build()

        analysis.setAnalyzer(executor) { image ->
            val value = try {
                decodeQrCode(image, reader)
            } catch (_: Exception) {
                null
            } finally {
                image.close()
            }

            if (value != null && resultDelivered.compareAndSet(false, true)) {
                ContextCompat.getMainExecutor(context).execute {
                    if (!disposed.get()) currentCallback.value(value)
                }
            }
        }

        providerFuture.addListener({
            if (!disposed.get()) {
                try {
                    val cameraProvider = providerFuture.get()
                    provider = cameraProvider
                    val preview = Preview.Builder().build().also {
                        it.setSurfaceProvider(previewView.surfaceProvider)
                    }
                    cameraProvider.unbindAll()
                    activeCamera = cameraProvider.bindToLifecycle(
                        lifecycleOwner,
                        CameraSelector.DEFAULT_BACK_CAMERA,
                        preview,
                        analysis
                    )
                } catch (error: Exception) {
                    cameraError = "دوربین در دسترس نیست: ${error.message ?: "خطای ناشناخته"}"
                }
            }
        }, ContextCompat.getMainExecutor(context))

        onDispose {
            disposed.set(true)
            activeCamera = null
            runCatching { provider?.unbindAll() }
            runCatching { analysis.clearAnalyzer() }
            executor.shutdownNow()
        }
    }
}

private fun decodeQrCode(image: ImageProxy, reader: MultiFormatReader): String? {
    if (image.format != ImageFormat.YUV_420_888) return null
    val plane = image.planes.firstOrNull() ?: return null
    val buffer = plane.buffer
    val start = buffer.position()
    val width = image.width
    val height = image.height
    val bytes = ByteArray(width * height)

    for (row in 0 until height) {
        val rowStart = start + row * plane.rowStride
        for (column in 0 until width) {
            bytes[row * width + column] =
                buffer.get(rowStart + column * plane.pixelStride)
        }
    }

    val source = PlanarYUVLuminanceSource(
        bytes, width, height, 0, 0, width, height, false
    )
    return try {
        reader.decodeWithState(BinaryBitmap(HybridBinarizer(source))).text
    } catch (_: NotFoundException) {
        try {
            reader.decodeWithState(
                BinaryBitmap(HybridBinarizer(source.rotateCounterClockwise()))
            ).text
        } catch (_: NotFoundException) {
            null
        }
    } finally {
        reader.reset()
    }
}
