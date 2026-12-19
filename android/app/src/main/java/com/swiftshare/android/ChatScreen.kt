package com.swiftshare.android

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

internal data class ChatMessage(
    val id: String = java.util.UUID.randomUUID().toString(),
    val text: String? = null,
    val fileName: String? = null,
    val fileKind: String? = null,
    val fileSizeBytes: Long? = null,
    val senderName: String,
    val timestamp: String,
    val outgoing: Boolean,
    val receivedItem: ReceivedShareItem? = null
)

internal fun chatTimestamp(): String =
    SimpleDateFormat("HH:mm", Locale.getDefault()).format(Date())

internal fun chatFileKind(fileName: String): String = when (
    fileName.substringAfterLast('.', "").lowercase(Locale.ROOT)
) {
    "jpg", "jpeg", "png", "gif", "webp", "bmp", "heic" -> "عکس"
    "mp4", "mkv", "mov", "avi", "webm", "3gp", "m4v" -> "ویدیو"
    "mp3", "wav", "aac", "flac", "ogg", "m4a" -> "صوت"
    "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "rtf" -> "سند"
    "zip", "rar", "7z", "tar", "gz" -> "فایل فشرده"
    else -> "فایل"
}

private fun formatChatFileSize(size: Long): String {
    if (size < 1024) return "$size B"
    val units = listOf("KB", "MB", "GB", "TB")
    var value = size.toDouble()
    var unit = -1
    do {
        value /= 1024.0
        unit++
    } while (value >= 1024.0 && unit < units.lastIndex)
    return String.format(Locale.ROOT, "%.1f %s", value, units[unit])
}

@Composable
internal fun ChatScreen(
    messages: List<ChatMessage>,
    peerName: String?,
    connected: Boolean,
    sending: Boolean,
    status: String,
    onBack: () -> Unit,
    onSendMessage: (String) -> Unit,
    onAttachFile: () -> Unit,
    onOpenFile: (ChatMessage) -> Unit
) {
    val english = AppLanguage.currentLanguage == "en"
    var draft by remember { mutableStateOf("") }
    val listState = rememberLazyListState()
    LaunchedEffect(messages.size) {
        if (messages.isNotEmpty()) listState.animateScrollToItem(messages.lastIndex)
    }

    Column(modifier = Modifier.fillMaxSize().background(SharePalette.Background)) {
        Surface(color = SharePalette.Surface, tonalElevation = 2.dp) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 14.dp, vertical = 12.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Button(
                    onClick = onBack,
                    contentPadding = PaddingValues(horizontal = 15.dp, vertical = 10.dp),
                    colors = ButtonDefaults.buttonColors(
                        containerColor = SharePalette.SurfaceRaised,
                        contentColor = SharePalette.Text
                    )
                ) { Text(if (english) "Back" else "بازگشت") }
                Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                    Text(
                        if (english) "Conversation" else "گفت‌وگو",
                        color = SharePalette.Text,
                        fontWeight = FontWeight.Bold,
                        style = MaterialTheme.typography.titleLarge
                    )
                    Text(
                        peerName ?: if (english) "No paired device" else "دستگاه جفت‌شده‌ای نیست",
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.labelSmall
                    )
                }
                Box(
                    modifier = Modifier.size(10.dp).background(
                        if (connected) SharePalette.Mint else Color(0xFF7B8795), CircleShape
                    )
                )
            }
        }

        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 9.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Text(
                if (connected) {
                    if (english) "Connected" else "متصل"
                } else {
                    if (english) "Waiting for pairing" else "در انتظار جفت‌سازی"
                },
                color = if (connected) SharePalette.Mint else SharePalette.Muted,
                fontWeight = FontWeight.SemiBold,
                style = MaterialTheme.typography.labelMedium
            )
            Text("• $status", color = SharePalette.Muted, style = MaterialTheme.typography.labelSmall)
        }

        LazyColumn(
            modifier = Modifier.weight(1f).fillMaxWidth(),
            state = listState,
            contentPadding = PaddingValues(horizontal = 16.dp, vertical = 12.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            if (messages.isEmpty()) {
                item {
                    Surface(
                        modifier = Modifier.fillMaxWidth().padding(vertical = 22.dp),
                        color = SharePalette.Surface,
                        shape = RoundedCornerShape(18.dp)
                    ) {
                        Column(
                            modifier = Modifier.padding(20.dp),
                            horizontalAlignment = Alignment.CenterHorizontally,
                            verticalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            Text("💬", fontSize = 30.sp)
                            Text(
                                if (english) "Your conversation starts here" else "گفت‌وگوی شما از اینجا شروع می‌شود",
                                color = SharePalette.Text,
                                fontWeight = FontWeight.SemiBold
                            )
                            Text(
                                if (english) "Send a text message or attach a file." else "یک پیام بنویس یا فایلی را پیوست کن.",
                                color = SharePalette.Muted,
                                style = MaterialTheme.typography.bodySmall
                            )
                        }
                    }
                }
            }
            items(messages, key = { it.id }) { message ->
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = if (message.outgoing) Arrangement.End else Arrangement.Start
                ) {
                    Surface(
                        modifier = Modifier.widthIn(max = 340.dp).then(
                            if (message.receivedItem != null) Modifier.clickable { onOpenFile(message) }
                            else Modifier
                        ),
                        color = if (message.outgoing) Color(0xFF17463F) else SharePalette.SurfaceRaised,
                        shape = RoundedCornerShape(
                            topStart = 18.dp,
                            topEnd = 18.dp,
                            bottomEnd = if (message.outgoing) 5.dp else 18.dp,
                            bottomStart = if (message.outgoing) 18.dp else 5.dp
                        ),
                        border = BorderStroke(
                            1.dp,
                            if (message.outgoing) Color(0xFF2E776A) else Color(0xFF2B4561)
                        )
                    ) {
                        Column(
                            modifier = Modifier.padding(horizontal = 14.dp, vertical = 11.dp),
                            verticalArrangement = Arrangement.spacedBy(5.dp)
                        ) {
                            Text(
                                if (message.outgoing) {
                                    if (english) "You" else "شما"
                                } else message.senderName,
                                color = if (message.outgoing) SharePalette.Mint else SharePalette.Primary,
                                style = MaterialTheme.typography.labelSmall,
                                fontWeight = FontWeight.SemiBold
                            )
                            message.text?.let {
                                Text(it, color = SharePalette.Text, style = MaterialTheme.typography.bodyLarge)
                            }
                            if (message.fileName != null) {
                                Row(
                                    verticalAlignment = Alignment.CenterVertically,
                                    horizontalArrangement = Arrangement.spacedBy(9.dp)
                                ) {
                                    Text("📎", fontSize = 22.sp)
                                    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                                        Text(message.fileName, color = SharePalette.Text, fontWeight = FontWeight.SemiBold)
                                        Text(
                                            listOfNotNull(
                                                message.fileKind,
                                                message.fileSizeBytes?.let(::formatChatFileSize)
                                            ).joinToString(" • "),
                                            color = SharePalette.Muted,
                                            style = MaterialTheme.typography.labelSmall
                                        )
                                    }
                                }
                            }
                            Text(
                                message.timestamp,
                                modifier = Modifier.align(Alignment.End),
                                color = SharePalette.Muted,
                                style = MaterialTheme.typography.labelSmall
                            )
                        }
                    }
                }
            }
        }

        Surface(color = SharePalette.Surface) {
            Column(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 10.dp),
                verticalArrangement = Arrangement.spacedBy(7.dp)
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.Bottom,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Button(
                        onClick = onAttachFile,
                        contentPadding = PaddingValues(horizontal = 12.dp, vertical = 14.dp),
                        colors = ButtonDefaults.buttonColors(
                            containerColor = SharePalette.SurfaceRaised,
                            contentColor = SharePalette.Primary
                        )
                    ) { Text("📎") }
                    OutlinedTextField(
                        value = draft,
                        onValueChange = { draft = it.take(WifiTransport.MAX_CHAT_MESSAGE_BYTES) },
                        modifier = Modifier.weight(1f),
                        placeholder = { Text(if (english) "Write a message…" else "پیامت را بنویس…") },
                        maxLines = 4,
                        shape = RoundedCornerShape(18.dp)
                    )
                    Button(
                        onClick = {
                            val value = draft.trim()
                            if (value.isNotEmpty()) {
                                onSendMessage(value)
                                draft = ""
                            }
                        },
                        enabled = connected && !sending && draft.isNotBlank(),
                        contentPadding = PaddingValues(horizontal = 14.dp, vertical = 14.dp),
                        colors = ButtonDefaults.buttonColors(
                            containerColor = SharePalette.Mint,
                            contentColor = SharePalette.Background
                        )
                    ) { Text(if (english) "Send" else "ارسال") }
                }
                Text(
                    if (sending) {
                        if (english) "Sending message…" else "در حال ارسال پیام…"
                    } else status,
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.labelSmall
                )
            }
        }
    }
}
