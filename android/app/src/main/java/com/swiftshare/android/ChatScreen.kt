package com.swiftshare.android

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.softClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.ArrowBack
import androidx.compose.material.icons.rounded.Archive
import androidx.compose.material.icons.rounded.Description
import androidx.compose.material.icons.rounded.Image
import androidx.compose.material.icons.rounded.Movie
import androidx.compose.material.icons.rounded.MusicNote
import androidx.compose.material.icons.rounded.ArrowUpward
import androidx.compose.material.icons.rounded.AttachFile
import androidx.compose.material.icons.rounded.InsertDriveFile
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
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
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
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
    val mimeType: String? = null,
    val fileSizeBytes: Long? = null,
    val senderName: String,
    val timestamp: String,
    val outgoing: Boolean,
    val receivedItem: ReceivedShareItem? = null
)

internal fun chatTimestamp(): String =
    SimpleDateFormat("HH:mm", Locale.getDefault()).format(Date())

internal fun chatFileKind(fileName: String, mimeType: String? = null): String =
    classifyChatFile(fileName, mimeType).persianLabel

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
    val canSend = connected && !sending && draft.isNotBlank()

    val submitMessage: () -> Unit = {
        val value = draft.trim()
        if (value.isNotEmpty() && connected && !sending) {
            onSendMessage(value)
            draft = ""
        }
    }

    LaunchedEffect(messages.size) {
        if (messages.isNotEmpty()) listState.animateScrollToItem(messages.lastIndex)
    }

    Column(modifier = Modifier.fillMaxSize().background(SharePalette.Background)) {
        // Compact header: back icon, conversation title, peer and connection indicator.
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 14.dp, vertical = 9.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Box(
                modifier = Modifier.size(40.dp).clip(CircleShape).softClickable(onClick = onBack),
                contentAlignment = Alignment.Center
            ) {
                Icon(
                    Icons.Rounded.ArrowBack,
                    contentDescription = if (english) "Back" else "بازگشت",
                    tint = SharePalette.Text,
                    modifier = Modifier.size(23.dp)
                )
            }
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(2.dp)
            ) {
                Text(
                    if (english) "Conversation" else "گفت‌وگو",
                    color = SharePalette.Text,
                    fontWeight = FontWeight.Bold,
                    style = MaterialTheme.typography.titleMedium
                )
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    Box(
                        modifier = Modifier.size(7.dp).background(
                            if (connected) SharePalette.Mint else Color(0xFF7B8795),
                            CircleShape
                        )
                    )
                    Text(
                        peerName?.takeIf { it.isNotBlank() }
                            ?: if (connected) {
                                if (english) "Connected" else "متصل"
                            } else {
                                if (english) "Waiting for pairing" else "در انتظار جفت‌سازی"
                            },
                        color = SharePalette.Muted,
                        style = MaterialTheme.typography.labelSmall,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }
            }
        }
        Box(Modifier.fillMaxWidth().padding(horizontal = 14.dp).height(1.dp).background(SharePalette.SurfaceSoft))

        LazyColumn(
            modifier = Modifier.weight(1f).fillMaxWidth(),
            state = listState,
            contentPadding = PaddingValues(horizontal = 13.dp, vertical = 10.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            if (messages.isEmpty()) {
                item {
                    Box(
                        modifier = Modifier.fillMaxWidth().padding(top = 42.dp),
                        contentAlignment = Alignment.Center
                    ) {
                        Text(
                            if (english) "No messages yet" else "هنوز پیامی نیست",
                            color = SharePalette.Muted,
                            fontWeight = FontWeight.Medium,
                            style = MaterialTheme.typography.bodyMedium
                        )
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
                            if (message.receivedItem != null) Modifier.softClickable { onOpenFile(message) }
                            else Modifier
                        ),
                        color = if (message.outgoing) Color(0xFF17463F) else SharePalette.SurfaceRaised,
                        shape = RoundedCornerShape(
                            topStart = 17.dp,
                            topEnd = 17.dp,
                            bottomEnd = if (message.outgoing) 5.dp else 17.dp,
                            bottomStart = if (message.outgoing) 17.dp else 5.dp
                        )
                    ) {
                        Column(
                            modifier = Modifier.padding(horizontal = 12.dp, vertical = 9.dp),
                            verticalArrangement = Arrangement.spacedBy(4.dp)
                        ) {
                            if (!message.outgoing) {
                                Text(
                                    message.senderName,
                                    color = SharePalette.Primary,
                                    style = MaterialTheme.typography.labelSmall,
                                    fontWeight = FontWeight.SemiBold,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis
                                )
                            }
                            message.text?.let {
                                Text(
                                    it,
                                    color = SharePalette.Text,
                                    style = MaterialTheme.typography.bodyMedium
                                )
                            }
                            if (message.fileName != null) {
                                Row(
                                    verticalAlignment = Alignment.CenterVertically,
                                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                                ) {
                                    val fileType = classifyChatFile(message.fileName, message.mimeType)
                                    Icon(
                                        imageVector = when (fileType) {
                                            ChatFileType.IMAGE -> Icons.Rounded.Image
                                            ChatFileType.VIDEO -> Icons.Rounded.Movie
                                            ChatFileType.AUDIO -> Icons.Rounded.MusicNote
                                            ChatFileType.DOCUMENT -> Icons.Rounded.Description
                                            ChatFileType.ARCHIVE -> Icons.Rounded.Archive
                                            ChatFileType.OTHER -> Icons.Rounded.InsertDriveFile
                                        },
                                        contentDescription = if (english) fileType.englishLabel else fileType.persianLabel,
                                        tint = when (fileType) {
                                            ChatFileType.IMAGE -> SharePalette.Primary
                                            ChatFileType.VIDEO -> Color(0xFFB7A1FF)
                                            ChatFileType.AUDIO -> SharePalette.Mint
                                            ChatFileType.DOCUMENT -> Color(0xFF88D8FF)
                                            ChatFileType.ARCHIVE -> SharePalette.Muted
                                            ChatFileType.OTHER -> SharePalette.Primary
                                        },
                                        modifier = Modifier.size(22.dp)
                                    )
                                    Column(verticalArrangement = Arrangement.spacedBy(1.dp)) {
                                        Text(
                                            message.fileName,
                                            color = SharePalette.Text,
                                            fontWeight = FontWeight.SemiBold,
                                            style = MaterialTheme.typography.bodySmall,
                                            maxLines = 2,
                                            overflow = TextOverflow.Ellipsis
                                        )
                                        Text(
                                            listOfNotNull(
                                                if (english) fileType.englishLabel else fileType.persianLabel,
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
                                style = MaterialTheme.typography.labelSmall,
                                fontSize = 10.sp
                            )
                        }
                    }
                }
            }
        }

        // One compact composer: attachment, text input and arrow send action share one surface.
        Column(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 11.dp, vertical = 7.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp)
        ) {
            Surface(
                modifier = Modifier.fillMaxWidth(),
                color = SharePalette.SurfaceRaised,
                shape = RoundedCornerShape(25.dp),
                border = BorderStroke(1.dp, Color(0xFF2B4561))
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 5.dp, vertical = 4.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(4.dp)
                ) {
                    Box(
                        modifier = Modifier.size(38.dp).clip(CircleShape).softClickable(onClick = onAttachFile),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            Icons.Rounded.AttachFile,
                            contentDescription = if (english) "Attach file" else "پیوست فایل",
                            tint = SharePalette.Primary,
                            modifier = Modifier.size(21.dp)
                        )
                    }
                    BasicTextField(
                        value = draft,
                        onValueChange = { draft = it.take(WifiTransport.MAX_CHAT_MESSAGE_BYTES) },
                        modifier = Modifier.weight(1f).padding(horizontal = 5.dp, vertical = 8.dp),
                        textStyle = MaterialTheme.typography.bodyMedium.copy(color = SharePalette.Text),
                        cursorBrush = SolidColor(SharePalette.Primary),
                        maxLines = 4,
                        keyboardOptions = KeyboardOptions(
                            capitalization = KeyboardCapitalization.Sentences,
                            imeAction = ImeAction.Send
                        ),
                        keyboardActions = KeyboardActions(onSend = { submitMessage() }),
                        decorationBox = { innerTextField ->
                            Box(contentAlignment = Alignment.CenterStart) {
                                if (draft.isBlank()) {
                                    Text(
                                        if (english) "Write a message…" else "پیامت را بنویس…",
                                        color = SharePalette.Muted,
                                        style = MaterialTheme.typography.bodyMedium,
                                        maxLines = 1,
                                        overflow = TextOverflow.Ellipsis
                                    )
                                }
                                innerTextField()
                            }
                        }
                    )
                    Box(
                        modifier = Modifier.size(38.dp)
                            .clip(CircleShape)
                            .background(if (canSend) SharePalette.Mint else SharePalette.SurfaceSoft)
                            .softClickable(enabled = canSend, onClick = submitMessage),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            Icons.Rounded.ArrowUpward,
                            contentDescription = if (english) "Send message" else "ارسال پیام",
                            tint = if (canSend) SharePalette.Background else SharePalette.Muted,
                            modifier = Modifier.size(21.dp)
                        )
                    }
                }
            }
            if (sending || (status.isNotBlank() && !status.startsWith("گفت‌وگو با "))) {
                Text(
                    if (sending) {
                        if (english) "Sending message…" else "در حال ارسال پیام…"
                    } else status,
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 7.dp),
                    color = SharePalette.Muted,
                    style = MaterialTheme.typography.labelSmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}
