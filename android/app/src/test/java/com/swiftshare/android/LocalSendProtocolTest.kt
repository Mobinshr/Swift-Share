package com.swiftshare.android

import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class LocalSendProtocolTest {
    @Test
    fun parsesV22HttpsMulticastAnnouncement() {
        val json = """{
            "alias":"Nice Orange",
            "version":"2.2",
            "deviceModel":"Samsung",
            "deviceType":"mobile",
            "fingerprint":"AB12CD34",
            "port":53317,
            "protocol":"https",
            "download":true,
            "announce":true
        }"""

        val peer = LocalSendDeviceInfo.parseAnnouncement(json)

        assertNotNull(peer)
        assertEquals("Nice Orange", peer?.alias)
        assertEquals("2.2", peer?.version)
        assertEquals("Samsung", peer?.deviceModel)
        assertEquals("mobile", peer?.deviceType)
        assertEquals("AB12CD34", peer?.fingerprint)
        assertEquals(53317, peer?.port)
        assertEquals("https", peer?.protocol)
        assertTrue(peer?.download == true)
        assertTrue(peer?.announce == true)
    }

    @Test
    fun announcementSerializerUsesOfficialV22FieldNames() {
        val info = LocalSendDeviceInfo(
            alias = "Swift Share",
            version = LocalSendProtocol.VERSION,
            deviceModel = "Android",
            deviceType = "mobile",
            fingerprint = "0123456789ABCDEF",
            port = LocalSendProtocol.DEFAULT_PORT,
            protocol = "https",
            download = false
        )

        val json = info.toAnnouncementJson()

        assertEquals("Swift Share", json.getString("alias"))
        assertEquals("2.2", json.getString("version"))
        assertEquals(53317, json.getInt("port"))
        assertEquals("https", json.getString("protocol"))
        assertTrue(json.getBoolean("announce"))
        assertFalse(json.has("announcement"))
    }

    @Test
    fun registerResponseAllowsFieldsThatAreAbsentByProtocol() {
        val parsed = LocalSendDeviceInfo.parseRegisterResponse(
            """{"alias":"PC","version":"2.2","deviceType":"desktop","fingerprint":"pc-cert-hash","download":false}"""
        )

        assertNotNull(parsed)
        assertEquals("PC", parsed?.alias)
        assertNull(parsed?.port)
        assertNull(parsed?.protocol)
        assertFalse(parsed?.download == true)
    }

    @Test
    fun unknownDeviceTypeFallsBackToDesktop() {
        val parsed = LocalSendDeviceInfo.parseAnnouncement(
            """{"alias":"Device","version":"2.0","deviceType":"printer","fingerprint":"hash","port":53317,"protocol":"http","announce":true}"""
        )

        assertEquals("desktop", parsed?.deviceType)
    }

    @Test
    fun rejectsMalformedOrUnsupportedAnnouncements() {
        assertNull(LocalSendDeviceInfo.parseAnnouncement("not-json"))
        assertNull(LocalSendDeviceInfo.parseAnnouncement(
            """{"alias":"Device","version":"1.0","fingerprint":"hash","port":53317,"protocol":"http","announce":true}"""
        ))
        assertNull(LocalSendDeviceInfo.parseAnnouncement(
            """{"alias":"Device","version":"2.0","fingerprint":"hash","port":0,"protocol":"http","announce":true}"""
        ))
        assertNull(LocalSendDeviceInfo.parseAnnouncement(
            """{"alias":"Device","version":"2.0","fingerprint":"hash","port":53317,"protocol":"ftp","announce":true}"""
        ))
        assertNull(LocalSendDeviceInfo.parseAnnouncement(
            """{"alias":"Device","version":"2.0","fingerprint":"hash","port":53317,"protocol":"http","announce":false}"""
        ))
    }

    @Test
    fun buildsPrepareUploadMetadataWithV22FieldNames() {
        val info = LocalSendDeviceInfo(
            alias = "Swift Share",
            version = LocalSendProtocol.VERSION,
            fingerprint = "sender-fingerprint",
            port = 53317,
            protocol = "https"
        )
        val file = LocalSendFileInfo(
            id = "file-1",
            fileName = "photo.jpg",
            size = 1234L,
            fileType = "image/jpeg",
            sha256 = "a".repeat(64),
            metadata = LocalSendFileMetadata(modified = "2026-12-17T00:00:00Z")
        )
        val request = LocalSendPrepareUploadRequest(info, mapOf(file.id to file))
        val json = request.toJson()

        assertEquals("Swift Share", json.getJSONObject("info").getString("alias"))
        assertEquals("photo.jpg", json.getJSONObject("files").getJSONObject("file-1").getString("fileName"))
        assertEquals(1234L, json.getJSONObject("files").getJSONObject("file-1").getLong("size"))
        assertEquals("image/jpeg", json.getJSONObject("files").getJSONObject("file-1").getString("fileType"))
        assertEquals("a".repeat(64), json.getJSONObject("files").getJSONObject("file-1").getString("sha256"))
        assertTrue(json.getJSONObject("files").getJSONObject("file-1").has("metadata"))
    }

    @Test
    fun parsesAcceptedFileTokensAndSessionId() {
        val result = LocalSendPrepareUploadResponse.fromJson(
            JSONObject("""{"sessionId":"session-1","files":{"file-1":"token-1"}}""")
        )

        assertNotNull(result)
        assertEquals("session-1", result?.sessionId)
        assertEquals("token-1", result?.files?.get("file-1"))
    }

    @Test
    fun rejectsUnsafeFileNamesAndInvalidChecksums() {
        assertFalse(LocalSendFileInfo("f", "../secret.txt", 1, "text/plain").isValid())
        assertFalse(LocalSendFileInfo("f", "secret.txt", 1, "text/plain", "bad").isValid())
        assertFalse(LocalSendFileInfo("f", "huge.bin", LocalSendProtocol.MAX_FILE_SIZE + 1, "application/octet-stream").isValid())
        assertTrue(LocalSendFileInfo("f", "photo.jpg", 1, "image/jpeg").isValid())
    }

    @Test
    fun exposesTheOfficialLocalSendApiRoutesAndPorts() {
        assertEquals(53317, LocalSendProtocol.DEFAULT_PORT)
        assertEquals("224.0.0.167", LocalSendProtocol.MULTICAST_ADDRESS)
        assertEquals("/api/localsend/v2/register", LocalSendProtocol.REGISTER)
        assertEquals("/api/localsend/v2/prepare-upload", LocalSendProtocol.PREPARE_UPLOAD)
        assertEquals("/api/localsend/v2/upload", LocalSendProtocol.UPLOAD)
    }
}
