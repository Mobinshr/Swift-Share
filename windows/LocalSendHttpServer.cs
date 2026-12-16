using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace SwiftShare;

/// <summary>LocalSend v2 HTTP upload server. TLS identity is pinned by peers during discovery.</summary>
internal sealed class LocalSendHttpServer : IDisposable
{
    private const int MaximumHeaderBytes = 16 * 1024;
    private const int MaximumMetadataBytes = 2 * 1024 * 1024;
    private readonly TcpListener _listener;
    private readonly LocalSendDeviceInfo _localInfo;
    private readonly Func<string, IReadOnlyList<LocalSendFileInfo>, CancellationToken, Task<bool>> _approve;
    private readonly Action<string>? _onReceived;
    private readonly string _saveFolder;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<string, IncomingSession> _sessions = new(StringComparer.Ordinal);
    private Task? _acceptTask;

    private sealed class IncomingFile(LocalSendFileInfo metadata, string token)
    {
        internal LocalSendFileInfo Metadata { get; } = metadata;
        internal string Token { get; } = token;
    }

    private sealed class IncomingSession(IPAddress remoteAddress, Dictionary<string, IncomingFile> files)
    {
        internal IPAddress RemoteAddress { get; } = remoteAddress;
        internal ConcurrentDictionary<string, IncomingFile> Files { get; } =
            new(files, StringComparer.Ordinal);
    }

    internal LocalSendHttpServer(
        LocalSendDeviceInfo localInfo,
        string saveFolder,
        Func<string, IReadOnlyList<LocalSendFileInfo>, CancellationToken, Task<bool>> approve,
        Action<string>? onReceived = null)
    {
        _localInfo = localInfo;
        _saveFolder = Path.GetFullPath(saveFolder);
        _approve = approve;
        _onReceived = onReceived;
        _listener = new TcpListener(IPAddress.Any, LocalSendProtocol.DefaultPort);
        _listener.Start(24);
    }

    internal void Start()
    {
        if (_acceptTask is not null) return;
        _acceptTask = AcceptLoopAsync(_stop.Token);
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (token.IsCancellationRequested) { break; }
            catch (SocketException) when (token.IsCancellationRequested) { break; }

            _ = HandleClientAsync(client, token);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        using (var tls = new SslStream(client.GetStream(), leaveInnerStreamOpen: false))
        {
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificate = LocalSendTlsIdentity.Certificate,
                    ClientCertificateRequired = false,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    CertificateRevocationCheckMode = X509RevocationMode.NoCheck
                }, token).ConfigureAwait(false);

                var requestLine = await ReadLineAsync(tls, token).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(requestLine))
                {
                    await RespondAsync(tls, 400, "Bad Request", "", token).ConfigureAwait(false);
                    return;
                }

                var requestParts = requestLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                if (requestParts.Length != 3 || !requestParts[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
                {
                    await RespondAsync(tls, 400, "Bad Request", "", token).ConfigureAwait(false);
                    return;
                }

                var headers = await ReadHeadersAsync(tls, token).ConfigureAwait(false);
                var requestUri = new Uri("http://localhost" + requestParts[1]);
                var remoteAddress = (client.Client.RemoteEndPoint as IPEndPoint)?.Address
                    ?? IPAddress.None;

                switch (requestParts[0].ToUpperInvariant() + " " + requestUri.AbsolutePath)
                {
                    case "POST " + LocalSendProtocol.Register:
                        await HandleRegisterAsync(tls, headers, token).ConfigureAwait(false);
                        break;
                    case "POST " + LocalSendProtocol.PrepareUpload:
                        await HandlePrepareUploadAsync(tls, headers, remoteAddress, token).ConfigureAwait(false);
                        break;
                    case "POST " + LocalSendProtocol.Upload:
                        await HandleUploadAsync(tls, headers, requestUri, remoteAddress, token).ConfigureAwait(false);
                        break;
                    case "POST " + LocalSendProtocol.Cancel:
                        HandleCancel(requestUri);
                        await RespondAsync(tls, 200, "OK", "", token).ConfigureAwait(false);
                        break;
                    case "GET " + LocalSendProtocol.Info:
                        await RespondJsonAsync(tls, 200, "OK",
                            LocalSendProtocol.SerializeRegister(_localInfo), token).ConfigureAwait(false);
                        break;
                    default:
                        await RespondAsync(tls, 404, "Not Found", "", token).ConfigureAwait(false);
                        break;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (AuthenticationException) { }
            catch (IOException) { }
            catch (Exception)
            {
                try { await RespondAsync(tls, 500, "Internal Server Error", "", CancellationToken.None).ConfigureAwait(false); }
                catch { }
            }
        }
    }

    private async Task HandleRegisterAsync(Stream stream, IReadOnlyDictionary<string, string> headers, CancellationToken token)
    {
        var body = await ReadBodyBytesAsync(stream, headers, MaximumMetadataBytes, token).ConfigureAwait(false);
        var info = LocalSendProtocol.ParseRegisterResponse(Encoding.UTF8.GetString(body));
        if (info is null)
        {
            await RespondAsync(stream, 400, "Bad Request", "", token).ConfigureAwait(false);
            return;
        }

        // On HTTPS the announce fingerprint is authenticated by the TLS
        // certificate pin at the registering client. The register body itself
        // is not used as a trust decision on this server.
        await RespondJsonAsync(stream, 200, "OK",
            LocalSendProtocol.SerializeRegister(_localInfo), token).ConfigureAwait(false);
    }

    private async Task HandlePrepareUploadAsync(
        Stream stream,
        IReadOnlyDictionary<string, string> headers,
        IPAddress remoteAddress,
        CancellationToken token)
    {
        var body = await ReadBodyBytesAsync(stream, headers, MaximumMetadataBytes, token).ConfigureAwait(false);
        LocalSendPrepareUploadRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<LocalSendPrepareUploadRequest>(body, LocalSendProtocol.JsonOptions);
        }
        catch (JsonException)
        {
            request = null;
        }

        if (request?.Info is null || !LocalSendProtocol.IsValidRegisterResponse(request.Info) ||
            request.Files.Count is < 1 or > 100 ||
            request.Files.Any(entry => entry.Key != entry.Value.Id || !entry.Value.IsValid() ||
                entry.Value.Size > LocalSendProtocol.MaximumFileSize))
        {
            await RespondAsync(stream, 400, "Bad Request", "", token).ConfigureAwait(false);
            return;
        }

        var files = request.Files.Values.ToArray();
        var accepted = await _approve(request.Info.Alias, files, token).ConfigureAwait(false);
        if (!accepted)
        {
            await RespondAsync(stream, 403, "Forbidden", "", token).ConfigureAwait(false);
            return;
        }

        var tokens = files.ToDictionary(
            file => file.Id,
            _ => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
            StringComparer.Ordinal);
        var sessionId = Guid.NewGuid().ToString("N");
        var sessionFiles = files.ToDictionary(
            file => file.Id,
            file => new IncomingFile(file, tokens[file.Id]),
            StringComparer.Ordinal);
        _sessions[sessionId] = new IncomingSession(remoteAddress, sessionFiles);

        var response = JsonSerializer.Serialize(new { sessionId, files = tokens }, LocalSendProtocol.JsonOptions);
        await RespondJsonAsync(stream, 200, "OK", response, token).ConfigureAwait(false);
    }

    private async Task HandleUploadAsync(
        Stream stream,
        IReadOnlyDictionary<string, string> headers,
        Uri uri,
        IPAddress remoteAddress,
        CancellationToken token)
    {
        var query = ParseQuery(uri.Query);
        if (!query.TryGetValue("sessionId", out var sessionId) ||
            !query.TryGetValue("fileId", out var fileId) ||
            !query.TryGetValue("token", out var fileToken) ||
            !_sessions.TryGetValue(sessionId, out var session) ||
            !session.RemoteAddress.Equals(remoteAddress) ||
            !session.Files.TryGetValue(fileId, out var incoming) ||
            !FixedEquals(incoming.Token, fileToken))
        {
            await RespondAsync(stream, 403, "Forbidden", "", token).ConfigureAwait(false);
            return;
        }

        if (!headers.TryGetValue("content-length", out var lengthText) ||
            !long.TryParse(lengthText, out var contentLength) ||
            contentLength != incoming.Metadata.Size)
        {
            await RespondAsync(stream, 400, "Bad Request", "", token).ConfigureAwait(false);
            return;
        }

        Directory.CreateDirectory(_saveFolder);
        var safeName = SanitizeFileName(incoming.Metadata.FileName);
        var temporaryPath = Path.Combine(_saveFolder, "." + Guid.NewGuid().ToString("N") + ".part");
        try
        {
            using var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[128 * 1024];
            long remaining = contentLength;
            while (remaining > 0)
            {
                var wanted = (int)Math.Min(buffer.Length, remaining);
                var read = await stream.ReadAsync(buffer.AsMemory(0, wanted), token).ConfigureAwait(false);
                if (read == 0) throw new EndOfStreamException("The upload ended before its declared size.");
                await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                remaining -= read;
            }
            await output.FlushAsync(token).ConfigureAwait(false);

            var actualHash = Convert.ToHexString(hash.GetHashAndReset());
            if (incoming.Metadata.Sha256 is not null &&
                !actualHash.Equals(incoming.Metadata.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                await RespondAsync(stream, 422, "Unprocessable Content", "", token).ConfigureAwait(false);
                return;
            }

            var destination = GetUniqueDestination(_saveFolder, safeName);
            File.Move(temporaryPath, destination);
            session.Files.TryRemove(fileId, out _);
            if (session.Files.IsEmpty) _sessions.TryRemove(sessionId, out _);
            _onReceived?.Invoke(destination);
            await RespondAsync(stream, 200, "OK", "", token).ConfigureAwait(false);
        }
        finally
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
        }
    }

    private void HandleCancel(Uri uri)
    {
        var query = ParseQuery(uri.Query);
        if (query.TryGetValue("sessionId", out var sessionId))
            _sessions.TryRemove(sessionId, out _);
    }

    private static async Task<Dictionary<string, string>> ReadHeadersAsync(Stream stream, CancellationToken token)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var total = 0;
        while (true)
        {
            var line = await ReadLineAsync(stream, token).ConfigureAwait(false);
            if (line is null) throw new EndOfStreamException();
            total += line.Length + 2;
            if (total > MaximumHeaderBytes) throw new InvalidDataException("HTTP headers are too large.");
            if (line.Length == 0) return headers;
            var separator = line.IndexOf(':');
            if (separator <= 0) throw new InvalidDataException("Malformed HTTP header.");
            headers[line[..separator].Trim()] = line[(separator + 1)..].Trim();
        }
    }

    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var one = new byte[1];
        while (buffer.Length <= MaximumHeaderBytes)
        {
            var count = await stream.ReadAsync(one.AsMemory(0, 1), token).ConfigureAwait(false);
            if (count == 0) return buffer.Length == 0 ? null : Encoding.ASCII.GetString(buffer.ToArray());
            if (one[0] == 10) return Encoding.ASCII.GetString(buffer.ToArray()).TrimEnd('\r');
            buffer.WriteByte(one[0]);
        }
        throw new InvalidDataException("HTTP line is too long.");
    }

    private static async Task<byte[]> ReadBodyBytesAsync(
        Stream stream, IReadOnlyDictionary<string, string> headers, int maximum, CancellationToken token)
    {
        if (!headers.TryGetValue("content-length", out var lengthText) ||
            !int.TryParse(lengthText, out var length) || length < 0 || length > maximum)
            throw new InvalidDataException("Invalid HTTP content length.");
        var bytes = new byte[length];
        var offset = 0;
        while (offset < bytes.Length)
        {
            var read = await stream.ReadAsync(bytes.AsMemory(offset), token).ConfigureAwait(false);
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }
        return bytes;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator < 1) continue;
            result[Uri.UnescapeDataString(pair[..separator].Replace('+', ' '))] =
                Uri.UnescapeDataString(pair[(separator + 1)..].Replace('+', ' '));
        }
        return result;
    }

    private static bool FixedEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));

    private static string SanitizeFileName(string value)
    {
        var name = Path.GetFileName(value).Trim().Trim('.');
        foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..") return "received-file";
        return name.Length > 180 ? name[..180] : name;
    }

    private static string GetUniqueDestination(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        if (!File.Exists(path)) return path;
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var index = 1; index < 10_000; index++)
        {
            path = Path.Combine(folder, $"{stem} ({index}){extension}");
            if (!File.Exists(path)) return path;
        }
        throw new IOException("No unique destination file name is available.");
    }

    private static async Task RespondJsonAsync(Stream stream, int status, string reason, string json, CancellationToken token) =>
        await RespondAsync(stream, status, reason, json, token, "application/json; charset=utf-8").ConfigureAwait(false);

    private static async Task RespondAsync(
        Stream stream, int status, string reason, string body, CancellationToken token, string contentType = "text/plain; charset=utf-8")
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var header = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} {reason}\r\nContent-Type: {contentType}\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, token).ConfigureAwait(false);
        if (bytes.Length > 0) await stream.WriteAsync(bytes, token).ConfigureAwait(false);
        await stream.FlushAsync(token).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _listener.Stop(); } catch { }
        _stop.Dispose();
    }
}
