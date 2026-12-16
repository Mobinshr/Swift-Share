using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwiftShare;

/// <summary>Streams files to a LocalSend v2 peer using its pinned discovery identity.</summary>
internal static class LocalSendTransferClient
{
    internal static async Task SendFileAsync(
        LocalSendDiscoveredDevice peer,
        LocalSendDeviceInfo localInfo,
        string filePath,
        IProgress<double>? progress,
        CancellationToken token)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists) throw new FileNotFoundException("The selected file no longer exists.", filePath);

        var fileId = Guid.NewGuid().ToString("N");
        string sha256;
        await using (var input = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            sha256 = Convert.ToHexString(await SHA256.HashDataAsync(input, token).ConfigureAwait(false));
        }

        var metadata = new LocalSendFileInfo
        {
            Id = fileId,
            FileName = Path.GetFileName(filePath),
            Size = fileInfo.Length,
            FileType = GetContentType(filePath),
            Sha256 = sha256
        };
        var request = new LocalSendPrepareUploadRequest
        {
            Info = localInfo,
            Files = new Dictionary<string, LocalSendFileInfo> { [fileId] = metadata }
        };

        using var handler = CreateHandler(peer);
        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        var baseAddress = new UriBuilder(peer.Protocol, peer.Address.ToString(), peer.Port).Uri;
        var prepareUri = new Uri(baseAddress, LocalSendProtocol.PrepareUpload);
        using var prepareBody = new StringContent(
            JsonSerializer.Serialize(request, LocalSendProtocol.JsonOptions), Encoding.UTF8, "application/json");
        using var prepareResponse = await client.PostAsync(prepareUri.AbsoluteUri, prepareBody, token).ConfigureAwait(false);
        if (prepareResponse.StatusCode == HttpStatusCode.NoContent) return;
        if (!prepareResponse.IsSuccessStatusCode)
            throw new HttpRequestException("The LocalSend receiver rejected file preparation: " +
                (int)prepareResponse.StatusCode + " " + prepareResponse.ReasonPhrase);

        var responseJson = await prepareResponse.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        var preparation = LocalSendProtocol.ParsePrepareUploadResponse(responseJson)
            ?? throw new InvalidDataException("The LocalSend receiver returned an invalid upload token.");
        if (!preparation.Files.TryGetValue(fileId, out var uploadToken))
            throw new InvalidDataException("The LocalSend receiver did not issue a token for the selected file.");

        try
        {
            var uploadUri = new Uri(baseAddress,
                LocalSendProtocol.Upload + "?sessionId=" + Uri.EscapeDataString(preparation.SessionId) +
                "&fileId=" + Uri.EscapeDataString(fileId) +
                "&token=" + Uri.EscapeDataString(uploadToken));
            await using var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var content = new StreamContent(file, 128 * 1024);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(metadata.FileType);
            using var uploadRequest = new HttpRequestMessage(HttpMethod.Post, uploadUri.AbsoluteUri) { Content = content };
            using var uploadResponse = await client.SendAsync(
                uploadRequest, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (!uploadResponse.IsSuccessStatusCode)
                throw new HttpRequestException("The LocalSend receiver did not verify the file: " +
                    (int)uploadResponse.StatusCode + " " + uploadResponse.ReasonPhrase);
            progress?.Report(1d);
        }
        catch
        {
            try
            {
                using var cancel = new HttpRequestMessage(
                    HttpMethod.Post,
                    new Uri(baseAddress, LocalSendProtocol.Cancel + "?sessionId=" +
                        Uri.EscapeDataString(preparation.SessionId)).AbsoluteUri);
                using var ignored = await client.SendAsync(cancel, token).ConfigureAwait(false);
            }
            catch { }
            throw;
        }
    }

    private static HttpClientHandler CreateHandler(LocalSendDiscoveredDevice peer)
    {
        var handler = new HttpClientHandler();
        if (peer.Protocol == "https")
        {
            handler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                LocalSendTlsIdentity.ValidatePeerCertificate(certificate, peer.Fingerprint);
        }
        else if (peer.Protocol != "http")
        {
            handler.Dispose();
            throw new InvalidOperationException("Unsupported LocalSend transport.");
        }
        return handler;
    }

    private static string GetContentType(string filePath)
    {
        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            ".txt" or ".log" => "text/plain",
            ".html" or ".htm" => "text/html",
            ".css" => "text/css",
            ".js" or ".mjs" => "text/javascript",
            ".json" => "application/json",
            ".zip" => "application/zip",
            ".mp3" => "audio/mpeg",
            ".mp4" => "video/mp4",
            _ => "application/octet-stream"
        };
    }
}
