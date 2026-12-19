using System.IO;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace SwiftShare;

internal sealed record TransferHeader(string FileName, long FileSize, byte[] Sha256);

internal static class TransferProtocol
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SWFT");
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private const int Version = 2;
    private const byte Acknowledgement = 0x06;
    private const int MaximumNameBytes = 255;
    private const int Sha256Length = 32;
    private const long MaximumFileSize = 107_374_182_400L;
    private const long MinimumFreeSpace = 16L * 1024L * 1024L;
    internal const int PreAuthenticationTimeoutSeconds = 30;
    internal const int TransferIdleTimeoutSeconds = 120;
    private static readonly TimeSpan TransferIdleTimeout = TimeSpan.FromSeconds(TransferIdleTimeoutSeconds);

    internal static void WriteHeader(Stream stream, string fileName, long fileSize, byte[] sha256)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (fileSize is < 0 or > MaximumFileSize)
            throw new InvalidDataException("The file size is outside the supported range.");
        if (sha256.Length != Sha256Length)
            throw new InvalidDataException("The SHA-256 digest is invalid.");

        var safeName = SanitizeFileName(fileName);
        var nameBytes = Encoding.UTF8.GetBytes(safeName);
        if (nameBytes.Length is < 1 or > MaximumNameBytes)
            throw new InvalidDataException("The file name is too long.");

        stream.Write(Magic);
        Span<byte> header = stackalloc byte[16];
        BinaryPrimitives.WriteInt32BigEndian(header[..4], Version);
        BinaryPrimitives.WriteInt64BigEndian(header.Slice(4, 8), fileSize);
        BinaryPrimitives.WriteInt32BigEndian(header.Slice(12, 4), nameBytes.Length);
        stream.Write(header);
        stream.Write(nameBytes);
        stream.Write(sha256);
    }

    internal static TransferHeader ReadHeader(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> magic = stackalloc byte[4];
        stream.ReadExactly(magic);
        if (!magic.SequenceEqual(Magic))
            throw new InvalidDataException("This is not a Swift Share transfer.");

        Span<byte> header = stackalloc byte[16];
        stream.ReadExactly(header);
        var version = BinaryPrimitives.ReadInt32BigEndian(header[..4]);
        var fileSize = BinaryPrimitives.ReadInt64BigEndian(header.Slice(4, 8));
        var nameLength = BinaryPrimitives.ReadInt32BigEndian(header.Slice(12, 4));

        if (version != Version)
            throw new InvalidDataException("The sender is using an unsupported protocol version.");
        if (fileSize is < 0 or > MaximumFileSize)
            throw new InvalidDataException("The declared file size is invalid.");
        if (nameLength is < 1 or > MaximumNameBytes)
            throw new InvalidDataException("The received file name is invalid.");

        var nameBytes = new byte[nameLength];
        stream.ReadExactly(nameBytes);
        string decodedName;
        try { decodedName = StrictUtf8.GetString(nameBytes); }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException("The received file name is not valid UTF-8.", error);
        }

        var safeName = SanitizeFileName(decodedName);
        var sha256 = new byte[Sha256Length];
        stream.ReadExactly(sha256);
        return new TransferHeader(safeName, fileSize, sha256);
    }

    internal static string SanitizeFileName(string name)
    {
        var normalized = (name ?? string.Empty).Replace('/', '\\');
        var safe = Path.GetFileName(normalized);
        safe = string.Concat(safe.Where(character => !char.IsControl(character) &&
            !Path.GetInvalidFileNameChars().Contains(character))).Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(safe)) safe = "received-file";

        var baseName = Path.GetFileNameWithoutExtension(safe).TrimEnd(' ', '.');
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };
        if (reserved.Contains(baseName)) safe = "_" + safe;

        // Enforce the protocol's UTF-8 byte limit while preserving complete Unicode scalars.
        var bounded = new StringBuilder(safe.Length);
        var byteCount = 0;
        foreach (var rune in safe.EnumerateRunes())
        {
            if (byteCount + rune.Utf8SequenceLength > MaximumNameBytes)
                break;
            bounded.Append(rune.ToString());
            byteCount += rune.Utf8SequenceLength;
        }

        return bounded.Length == 0 ? "received-file" : bounded.ToString();
    }

    internal static async Task SendFileAsync(
        Stream stream,
        string filePath,
        IProgress<double>? progress,
        CancellationToken token)
    {
        ConfigureStreamTimeouts(stream);
        await using var source = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);

        if (source.Length < 0 || source.Length > MaximumFileSize)
            throw new InvalidDataException("The file size is outside the supported range.");

        var fileName = Path.GetFileName(filePath);
        var expectedHash = await SHA256.HashDataAsync(source, token).ConfigureAwait(false);
        source.Position = 0;
        WriteHeader(stream, fileName, source.Length, expectedHash);

        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        long sent = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            await WriteWithIdleTimeoutAsync(stream, buffer.AsMemory(0, read), token).ConfigureAwait(false);
            digest.AppendData(buffer, 0, read);
            sent += read;
            progress?.Report(source.Length == 0 ? 1 : (double)sent / source.Length);
        }

        if (sent != source.Length)
            throw new EndOfStreamException("The source file changed during transfer.");
        if (!CryptographicOperations.FixedTimeEquals(expectedHash, digest.GetHashAndReset()))
            throw new InvalidDataException("The source file changed while it was being sent.");

        await FlushWithIdleTimeoutAsync(stream, token).ConfigureAwait(false);
        var ack = new byte[1];
        await ReadExactlyWithIdleTimeoutAsync(stream, ack, token).ConfigureAwait(false);
        if (ack[0] != Acknowledgement)
            throw new InvalidDataException("The receiving device did not confirm the file integrity.");
    }

    internal static async Task<string> ReceiveFileAsync(
        Stream stream,
        IProgress<double>? progress,
        CancellationToken token,
        string? destinationFolder = null)
    {
        ConfigureStreamTimeouts(stream);
        var header = ReadHeader(stream);
        var folder = string.IsNullOrWhiteSpace(destinationFolder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Swift Share")
            : Path.GetFullPath(destinationFolder);
        Directory.CreateDirectory(folder);

        var driveRoot = Path.GetPathRoot(folder);
        if (string.IsNullOrEmpty(driveRoot))
            throw new IOException("Could not determine the destination drive.");
        var freeBytes = new DriveInfo(driveRoot).AvailableFreeSpace;
        if (freeBytes < header.FileSize + MinimumFreeSpace)
            throw new IOException("There is not enough free disk space to receive this file.");

        var temporaryPath = Path.Combine(folder, ".swift-share-" + Guid.NewGuid().ToString("N") + ".part");
        string? destinationPath = null;
        try
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, true))
            {
                var buffer = new byte[64 * 1024];
                long received = 0;
                while (received < header.FileSize)
                {
                    var requested = (int)Math.Min(buffer.Length, header.FileSize - received);
                    var count = await ReadWithIdleTimeoutAsync(stream, buffer.AsMemory(0, requested), token).ConfigureAwait(false);
                    if (count == 0)
                        throw new EndOfStreamException("The network connection ended before the file was complete.");

                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                    digest.AppendData(buffer, 0, count);
                    received += count;
                    progress?.Report(header.FileSize == 0 ? 1 : (double)received / header.FileSize);
                }
                await output.FlushAsync(token).ConfigureAwait(false);
            }

            var actualHash = digest.GetHashAndReset();
            if (!CryptographicOperations.FixedTimeEquals(header.Sha256, actualHash))
                throw new InvalidDataException("SHA-256 verification failed. The incomplete or altered file was discarded.");

            destinationPath = MoveToUniquePath(temporaryPath, folder, header.FileName);
            await WriteWithIdleTimeoutAsync(stream, new byte[] { Acknowledgement }, token).ConfigureAwait(false);
            await FlushWithIdleTimeoutAsync(stream, token).ConfigureAwait(false);
            return destinationPath;
        }
        catch
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            throw;
        }
    }

    private static void ConfigureStreamTimeouts(Stream stream)
    {
        if (!stream.CanTimeout) return;
        try
        {
            stream.ReadTimeout = (int)TransferIdleTimeout.TotalMilliseconds;
            stream.WriteTimeout = (int)TransferIdleTimeout.TotalMilliseconds;
        }
        catch (InvalidOperationException)
        {
            // Async stream operations below still enforce their own idle deadlines.
        }
    }

    private static async Task<int> ReadWithIdleTimeoutAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TransferIdleTimeout);
        try
        {
            return await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"No transfer data was received for {TransferIdleTimeoutSeconds} seconds.");
        }
    }

    private static async Task ReadExactlyWithIdleTimeoutAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken token)
    {
        while (!buffer.IsEmpty)
        {
            var count = await ReadWithIdleTimeoutAsync(stream, buffer, token).ConfigureAwait(false);
            if (count == 0)
                throw new EndOfStreamException("The transfer connection closed before the acknowledgement was received.");
            buffer = buffer[count..];
        }
    }

    private static async Task WriteWithIdleTimeoutAsync(
        Stream stream,
        ReadOnlyMemory<byte> buffer,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TransferIdleTimeout);
        try
        {
            await stream.WriteAsync(buffer, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"The transfer could not send data for {TransferIdleTimeoutSeconds} seconds.");
        }
    }

    private static async Task FlushWithIdleTimeoutAsync(Stream stream, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TransferIdleTimeout);
        try
        {
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"The transfer could not flush data for {TransferIdleTimeoutSeconds} seconds.");
        }
    }

    private static string MoveToUniquePath(string sourcePath, string folder, string fileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var index = 0; index < 10_000; index++)
        {
            var candidateName = index == 0 ? fileName : $"{baseName} ({index}){extension}";
            var candidate = Path.Combine(folder, candidateName);
            try
            {
                File.Move(sourcePath, candidate);
                return candidate;
            }
            catch (IOException) when (File.Exists(candidate))
            {
                // A file with this name appeared after the candidate was checked. Try the next name.
            }
        }
        throw new IOException("Could not create a unique destination file name.");
    }
}
