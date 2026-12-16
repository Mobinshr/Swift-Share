using System.Text.Json;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class LocalSendProtocolTests
{
    [Fact]
    public void ParsesV22HttpsMulticastAnnouncement()
    {
        const string json = """
        {
          "alias": "Nice Orange",
          "version": "2.2",
          "deviceModel": "Samsung",
          "deviceType": "mobile",
          "fingerprint": "AB12CD34",
          "port": 53317,
          "protocol": "https",
          "download": true,
          "announce": true
        }
        """;

        var peer = LocalSendProtocol.ParseAnnouncement(json);

        Assert.NotNull(peer);
        Assert.Equal("Nice Orange", peer!.Alias);
        Assert.Equal("2.2", peer.Version);
        Assert.Equal("Samsung", peer.DeviceModel);
        Assert.Equal("mobile", peer.DeviceType);
        Assert.Equal("AB12CD34", peer.Fingerprint);
        Assert.Equal(53317, peer.Port);
        Assert.Equal("https", peer.Protocol);
        Assert.True(peer.Download);
        Assert.True(peer.Announce);
    }

    [Fact]
    public void AnnouncementSerializerUsesOfficialV22FieldNames()
    {
        var info = new LocalSendDeviceInfo
        {
            Alias = "Swift Share",
            Version = LocalSendProtocol.Version,
            DeviceModel = "Windows",
            DeviceType = "desktop",
            Fingerprint = "0123456789ABCDEF",
            Port = LocalSendProtocol.DefaultPort,
            Protocol = "https"
        };

        using var document = JsonDocument.Parse(LocalSendProtocol.SerializeAnnouncement(info));
        var json = document.RootElement;

        Assert.Equal("Swift Share", json.GetProperty("alias").GetString());
        Assert.Equal("2.2", json.GetProperty("version").GetString());
        Assert.Equal(53317, json.GetProperty("port").GetInt32());
        Assert.Equal("https", json.GetProperty("protocol").GetString());
        Assert.True(json.GetProperty("announce").GetBoolean());
        Assert.False(json.TryGetProperty("announcement", out _));
    }

    [Fact]
    public void RegisterResponseAllowsFieldsThatAreAbsentByProtocol()
    {
        var peer = LocalSendProtocol.ParseRegisterResponse(
            """{"alias":"PC","version":"2.2","deviceType":"desktop","fingerprint":"pc-cert-hash","download":false}""");

        Assert.NotNull(peer);
        Assert.Equal("PC", peer!.Alias);
        Assert.Null(peer.Port);
        Assert.Null(peer.Protocol);
        Assert.False(peer.Download);
    }

    [Fact]
    public void UnknownDeviceTypeFallsBackToDesktop()
    {
        var peer = LocalSendProtocol.ParseAnnouncement(
            """{"alias":"Device","version":"2.0","deviceType":"printer","fingerprint":"hash","port":53317,"protocol":"http","announce":true}""");

        Assert.Equal("desktop", peer?.DeviceType);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("{\"alias\":\"Device\",\"version\":\"1.0\",\"fingerprint\":\"hash\",\"port\":53317,\"protocol\":\"http\",\"announce\":true}")]
    [InlineData("{\"alias\":\"Device\",\"version\":\"2.0\",\"fingerprint\":\"hash\",\"port\":0,\"protocol\":\"http\",\"announce\":true}")]
    [InlineData("{\"alias\":\"Device\",\"version\":\"2.0\",\"fingerprint\":\"hash\",\"port\":53317,\"protocol\":\"ftp\",\"announce\":true}")]
    [InlineData("{\"alias\":\"Device\",\"version\":\"2.0\",\"fingerprint\":\"hash\",\"port\":53317,\"protocol\":\"http\",\"announce\":false}")]
    public void RejectsMalformedOrUnsupportedAnnouncements(string json)
    {
        Assert.Null(LocalSendProtocol.ParseAnnouncement(json));
    }

    [Fact]
    public void PrepareUploadDtosUseTheProtocolFieldNames()
    {
        var request = new LocalSendPrepareUploadRequest
        {
            Info = new LocalSendDeviceInfo
            {
                Alias = "Swift Share",
                Fingerprint = "sender-fingerprint",
                Port = 53317,
                Protocol = "https"
            },
            Files = new Dictionary<string, LocalSendFileInfo>
            {
                ["file-1"] = new()
                {
                    Id = "file-1",
                    FileName = "photo.jpg",
                    Size = 1234,
                    FileType = "image/jpeg",
                    Sha256 = new string('a', 64),
                    Metadata = new LocalSendFileMetadata { Modified = "2026-12-17T00:00:00Z" }
                }
            }
        };

        var json = JsonSerializer.Serialize(request, LocalSendProtocol.JsonOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("Swift Share", root.GetProperty("info").GetProperty("alias").GetString());
        var file = root.GetProperty("files").GetProperty("file-1");
        Assert.Equal("photo.jpg", file.GetProperty("fileName").GetString());
        Assert.Equal(1234, file.GetProperty("size").GetInt64());
        Assert.Equal("image/jpeg", file.GetProperty("fileType").GetString());
        Assert.Equal(new string('a', 64), file.GetProperty("sha256").GetString());
        Assert.True(file.TryGetProperty("metadata", out _));
    }

    [Fact]
    public void ParsesAcceptedFileTokensAndSessionId()
    {
        var response = LocalSendProtocol.ParsePrepareUploadResponse(
            """{"sessionId":"session-1","files":{"file-1":"token-1"}}""");

        Assert.NotNull(response);
        Assert.Equal("session-1", response!.SessionId);
        Assert.Equal("token-1", response.Files["file-1"]);
    }

    [Fact]
    public void FileDtoRejectsPathTraversalAndInvalidChecksums()
    {
        Assert.False(new LocalSendFileInfo { Id = "f", FileName = "../secret.txt", Size = 1, FileType = "text/plain" }.IsValid());
        Assert.False(new LocalSendFileInfo { Id = "f", FileName = "secret.txt", Size = 1, FileType = "text/plain", Sha256 = "bad" }.IsValid());
        Assert.False(new LocalSendFileInfo { Id = "f", FileName = "huge.bin", Size = LocalSendProtocol.MaximumFileSize + 1, FileType = "application/octet-stream" }.IsValid());
        Assert.True(new LocalSendFileInfo { Id = "f", FileName = "photo.jpg", Size = 1, FileType = "image/jpeg" }.IsValid());
    }

    [Fact]
    public void ExposesTheOfficialLocalSendRoutesAndPorts()
    {
        Assert.Equal(53317, LocalSendProtocol.DefaultPort);
        Assert.Equal("224.0.0.167", LocalSendProtocol.MulticastAddress);
        Assert.Equal("/api/localsend/v2/register", LocalSendProtocol.Register);
        Assert.Equal("/api/localsend/v2/prepare-upload", LocalSendProtocol.PrepareUpload);
        Assert.Equal("/api/localsend/v2/upload", LocalSendProtocol.Upload);
    }
}
