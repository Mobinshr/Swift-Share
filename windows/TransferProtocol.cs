using System.IO;
using System.Buffers.Binary;
using System.Text;

namespace SwiftShare;

internal static class TransferProtocol
{
    internal static readonly Guid ServiceUuid = new("A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122");
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SWFT");
    private const int Version = 1;
    private const byte Acknowledgement = 0x06;
    private const int MaximumNameBytes = 255;
    private const long MaximumFileSize = 107_374_182_400L;

    internal static async Task SendFileAsync(Stream stream, string filePath, IProgress<double>? progress, CancellationToken token)
    {
        await using var source = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
        var nameBytes = Encoding.UTF8.GetBytes(Path.GetFileName(filePath));
        if (nameBytes.Length is < 1 or > MaximumNameBytes)
            throw new InvalidDataException("The file name is too long.");
        if (source.Length < 0 || source.Length > MaximumFileSize)
            throw new InvalidDataException("The file size is outside the supported range.");

        await stream.WriteAsync(Magic, token);
        var header = new byte[16];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), Version);
        BinaryPrimitives.WriteInt64BigEndian(header.AsSpan(4, 8), source.Length);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(12, 4), nameBytes.Length);
        await stream.WriteAsync(header, token);
        await stream.WriteAsync(nameBytes, token);

        var buffer = new byte[64 * 1024];
        long sent = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token)) > 0)
        {
            await stream.WriteAsync(buffer.AsMemory(0, read), token);
            sent += read;
            progress?.Report(source.Length == 0 ? 1 : (double)sent / source.Length);
        }
        if (sent != source.Length)
            throw new EndOfStreamException("The source file changed during transfer.");

        await stream.FlushAsync(token);
        var ack = new byte[1];
        await stream.ReadExactlyAsync(ack, token);
        if (ack[0] != Acknowledgement)
            throw new InvalidDataException("The receiving device did not confirm the file.");
    }

    internal static async Task<string> ReceiveFileAsync(Stream stream, IProgress<double>? progress, CancellationToken token)
    {
        var magic = new byte[4];
        await stream.ReadExactlyAsync(magic, token);
        if (!magic.AsSpan().SequenceEqual(Magic))
            throw new InvalidDataException("This is not a Swift Share transfer.");

        var header = new byte[16];
        await stream.ReadExactlyAsync(header, token);
        var version = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(0, 4));
        var fileSize = BinaryPrimitives.ReadInt64BigEndian(header.AsSpan(4, 8));
        var nameLength = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(12, 4));

        if (version != Version)
            throw new InvalidDataException("The sender is using an unsupported protocol version.");
        if (fileSize < 0 || fileSize > MaximumFileSize)
            throw new InvalidDataException("The declared file size is invalid.");
        if (nameLength is < 1 or > MaximumNameBytes)
            throw new InvalidDataException("The received file name is invalid.");

        var nameBytes = new byte[nameLength];
        await stream.ReadExactlyAsync(nameBytes, token);
        var fileName = SanitizeFileName(Encoding.UTF8.GetString(nameBytes));
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Swift Share");
        Directory.CreateDirectory(folder);
        var destination = GetUniquePath(folder, fileName);

        try
        {
            await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, true))
            {
                var buffer = new byte[64 * 1024];
                long received = 0;
                while (received < fileSize)
                {
                    var requested = (int)Math.Min(buffer.Length, fileSize - received);
                    var count = await stream.ReadAsync(buffer.AsMemory(0, requested), token);
                    if (count == 0)
                        throw new EndOfStreamException("The Bluetooth connection ended before the file was complete.");
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    received += count;
                    progress?.Report(fileSize == 0 ? 1 : (double)received / fileSize);
                }
                await output.FlushAsync(token);
            }
            await stream.WriteAsync(new byte[] { Acknowledgement }, token);
            await stream.FlushAsync(token);
            return destination;
        }
        catch
        {
            if (File.Exists(destination)) File.Delete(destination);
            throw;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var safe = Path.GetFileName(name);
        foreach (var invalid in Path.GetInvalidFileNameChars())
            safe = safe.Replace(invalid, '_');
        safe = safe.Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(safe)) return "received-file";
        return safe.Length > 180 ? safe[..180] : safe;
    }

    private static string GetUniquePath(string folder, string fileName)
    {
        var candidate = Path.Combine(folder, fileName);
        if (!File.Exists(candidate)) return candidate;
        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var index = 1; index < 10_000; index++)
        {
            candidate = Path.Combine(folder, name + " (" + index + ")" + extension);
            if (!File.Exists(candidate)) return candidate;
        }
        throw new IOException("Could not create a unique destination file name.");
    }
}
