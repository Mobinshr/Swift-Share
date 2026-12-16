using System.Text.Json;
using System.Text.Json.Serialization;

namespace SwiftShare;

/// <summary>
/// LocalSend Protocol v2.2 wire contract. Network and TLS handling are kept
/// outside these DTOs so the contract can be tested independently.
/// </summary>
internal static class LocalSendProtocol
{
    internal const string Version = "2.2";
    internal const long MaximumFileSize = 107_374_182_400L;
    internal const int DefaultPort = 53317;
    internal const string MulticastAddress = "224.0.0.167";
    internal const int MulticastPort = 53317;
    internal const string ApiBase = "/api/localsend/v2";

    internal const string Register = ApiBase + "/register";
    internal const string PrepareUpload = ApiBase + "/prepare-upload";
    internal const string Upload = ApiBase + "/upload";
    internal const string Cancel = ApiBase + "/cancel";
    internal const string PrepareDownload = ApiBase + "/prepare-download";
    internal const string Download = ApiBase + "/download";
    internal const string Info = ApiBase + "/info";

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static string NormalizeDeviceType(string? value) =>
        value is "mobile" or "desktop" or "web" or "headless" or "server"
            ? value
            : "desktop";

    internal static bool IsSupportedProtocol(string? value) =>
        value is "http" or "https";

    internal static bool IsSupportedVersion(string? value) =>
        value is not null &&
        value.StartsWith("2.", StringComparison.Ordinal) &&
        value.Length > 2 &&
        value[2..].All(character => char.IsAsciiDigit(character) || character == '.');

    internal static bool IsValidFingerprint(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 256;

    internal static string SerializeAnnouncement(LocalSendDeviceInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var announcement = info with { Announce = true };
        ValidateAnnouncement(announcement);
        return JsonSerializer.Serialize(announcement, JsonOptions);
    }

    internal static string SerializeRegister(LocalSendDeviceInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var register = info with { Announce = null };
        if (!IsValidRegisterResponse(register) ||
            register.Port is null ||
            !IsSupportedProtocol(register.Protocol))
            throw new ArgumentException("LocalSend register requests require valid device information, a port and a protocol.", nameof(info));
        return JsonSerializer.Serialize(register, JsonOptions);
    }

    internal static LocalSendDeviceInfo? ParseAnnouncement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var info = JsonSerializer.Deserialize<LocalSendDeviceInfo>(json, JsonOptions);
            if (info is null) return null;
            info = info with { DeviceType = NormalizeDeviceType(info.DeviceType) };
            return IsValidAnnouncement(info) ? info : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static LocalSendDeviceInfo? ParseRegisterResponse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var info = JsonSerializer.Deserialize<LocalSendDeviceInfo>(json, JsonOptions);
            if (info is null) return null;
            info = info with { DeviceType = NormalizeDeviceType(info.DeviceType) };
            return IsValidRegisterResponse(info) ? info : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static bool IsValidAnnouncement(LocalSendDeviceInfo info) =>
        info.Announce == true &&
        IsValidRegisterResponse(info) &&
        info.Port is >= 1 and <= 65535 &&
        IsSupportedProtocol(info.Protocol);

    internal static bool IsValidRegisterResponse(LocalSendDeviceInfo info) =>
        !string.IsNullOrWhiteSpace(info.Alias) &&
        IsSupportedVersion(info.Version) &&
        IsValidFingerprint(info.Fingerprint);

    internal static void ValidateAnnouncement(LocalSendDeviceInfo info)
    {
        if (!IsValidAnnouncement(info))
            throw new ArgumentException("The LocalSend announcement is invalid.", nameof(info));
    }

    internal static LocalSendPrepareUploadResponse? ParsePrepareUploadResponse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var result = JsonSerializer.Deserialize<LocalSendPrepareUploadResponse>(json, JsonOptions);
            if (result is null || string.IsNullOrWhiteSpace(result.SessionId) || result.Files is null)
                return null;
            if (result.Files.Any(entry => string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)))
                return null;
            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal sealed record LocalSendDeviceInfo
{
    public string Alias { get; init; } = "";
    public string Version { get; init; } = LocalSendProtocol.Version;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeviceModel { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeviceType { get; init; }

    public string Fingerprint { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Port { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Protocol { get; init; }

    public bool Download { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Announce { get; init; }
}

internal sealed record LocalSendFileMetadata
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Modified { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Accessed { get; init; }
}

internal sealed record LocalSendFileInfo
{
    public string Id { get; init; } = "";
    public string FileName { get; init; } = "";
    public long Size { get; init; }
    public string FileType { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha256 { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Preview { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalSendFileMetadata? Metadata { get; init; }

    internal bool IsValid() =>
        !string.IsNullOrWhiteSpace(Id) &&
        !string.IsNullOrWhiteSpace(FileName) &&
        !FileName.Contains('/') &&
        !FileName.Contains('\\') &&
        Size >= 0 &&
        Size <= LocalSendProtocol.MaximumFileSize &&
        !string.IsNullOrWhiteSpace(FileType) &&
        (Sha256 is null || (Sha256.Length == 64 && Sha256.All(Uri.IsHexDigit)));
}

internal sealed record LocalSendPrepareUploadRequest
{
    public LocalSendDeviceInfo Info { get; init; } = new();
    public Dictionary<string, LocalSendFileInfo> Files { get; init; } = new();
}

internal sealed record LocalSendPrepareUploadResponse
{
    public string SessionId { get; init; } = "";
    public Dictionary<string, string> Files { get; init; } = new();
}
