package com.swiftshare.android

import org.junit.Assert.assertEquals
import org.junit.Test

class ChatFileClassifierTest {
    @Test
    fun identifiesImageByMimeTypeEvenWhenExtensionIsMisleading() {
        assertEquals(ChatFileType.IMAGE, classifyChatFile("shared.dat", "image/jpeg"))
    }

    @Test
    fun identifiesVideoAndMusicByMimeType() {
        assertEquals(ChatFileType.VIDEO, classifyChatFile("clip.bin", "video/mp4"))
        assertEquals(ChatFileType.AUDIO, classifyChatFile("track.bin", "audio/mpeg"))
    }

    @Test
    fun fallsBackToFileExtensionWhenProviderMimeIsGeneric() {
        assertEquals(ChatFileType.IMAGE, classifyChatFile("photo.HEIC", "application/octet-stream"))
        assertEquals(ChatFileType.VIDEO, classifyChatFile("movie.MP4", null))
        assertEquals(ChatFileType.AUDIO, classifyChatFile("song.m4a", "application/octet-stream"))
        assertEquals(ChatFileType.DOCUMENT, classifyChatFile("notes.PDF", null))
        assertEquals(ChatFileType.ARCHIVE, classifyChatFile("backup.7z", null))
    }

    @Test
    fun recognizesDocumentMimeTypes() {
        assertEquals(
            ChatFileType.DOCUMENT,
            classifyChatFile("unknown.bin", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")
        )
    }

    @Test
    fun unknownTypesRemainGenericFiles() {
        assertEquals(ChatFileType.OTHER, classifyChatFile("data.unknown", "application/octet-stream"))
    }
}
