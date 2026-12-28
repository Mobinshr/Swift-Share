package com.swiftshare.android

import android.view.HapticFeedbackConstants
import android.view.View
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.LocalIndication
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonColors
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp

internal const val PREF_UI_ANIMATIONS = "ui_animations_enabled"
internal const val PREF_UI_HAPTICS = "haptic_feedback_enabled"
internal const val PREF_KEEP_SCREEN_ON = "keep_screen_on_during_transfer"

internal val LocalUiAnimationsEnabled = staticCompositionLocalOf { true }
internal val LocalUiHapticFeedbackEnabled = staticCompositionLocalOf { false }

internal fun performUiHapticFeedback(view: View, enabled: Boolean) {
    if (enabled) view.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
}

@Composable
private fun rememberSoftPressScale(
    interactionSource: MutableInteractionSource,
    enabled: Boolean
): Float {
    val pressed by interactionSource.collectIsPressedAsState()
    val animationsEnabled = LocalUiAnimationsEnabled.current
    return animateFloatAsState(
        targetValue = if (enabled && animationsEnabled && pressed) 0.965f else 1f,
        animationSpec = tween(durationMillis = 125, easing = FastOutSlowInEasing),
        label = "swift-share-soft-press"
    ).value
}

@Composable
internal fun Modifier.softClickable(
    enabled: Boolean = true,
    role: Role? = null,
    onClick: () -> Unit
): Modifier {
    val interactionSource = remember { MutableInteractionSource() }
    val scale = rememberSoftPressScale(interactionSource, enabled)
    val view = LocalView.current
    val hapticsEnabled = LocalUiHapticFeedbackEnabled.current
    return this
        .graphicsLayer(scaleX = scale, scaleY = scale)
        .clickable(
            enabled = enabled,
            interactionSource = interactionSource,
            indication = LocalIndication.current,
            role = role
        ) {
            performUiHapticFeedback(view, hapticsEnabled)
            onClick()
        }
}

@Composable
internal fun SoftTextButton(
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
    contentPadding: PaddingValues = PaddingValues(horizontal = 12.dp, vertical = 8.dp),
    content: @Composable RowScope.() -> Unit
) {
    val interactionSource = remember { MutableInteractionSource() }
    val scale = rememberSoftPressScale(interactionSource, enabled)
    val view = LocalView.current
    val hapticsEnabled = LocalUiHapticFeedbackEnabled.current
    TextButton(
        onClick = {
            performUiHapticFeedback(view, hapticsEnabled)
            onClick()
        },
        modifier = modifier.graphicsLayer(scaleX = scale, scaleY = scale),
        enabled = enabled,
        contentPadding = contentPadding,
        interactionSource = interactionSource,
        content = content
    )
}

@Composable
internal fun SoftButton(
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
    shape: Shape = RoundedCornerShape(14.dp),
    colors: ButtonColors = ButtonDefaults.buttonColors(),
    contentPadding: PaddingValues = PaddingValues(horizontal = 24.dp, vertical = 10.dp),
    content: @Composable RowScope.() -> Unit
) {
    val interactionSource = remember { MutableInteractionSource() }
    val scale = rememberSoftPressScale(interactionSource, enabled)
    val view = LocalView.current
    val hapticsEnabled = LocalUiHapticFeedbackEnabled.current
    Button(
        onClick = {
            performUiHapticFeedback(view, hapticsEnabled)
            onClick()
        },
        modifier = modifier.graphicsLayer(scaleX = scale, scaleY = scale),
        enabled = enabled,
        shape = shape,
        colors = colors,
        contentPadding = contentPadding,
        interactionSource = interactionSource,
        content = content
    )
}
