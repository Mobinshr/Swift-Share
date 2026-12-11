using Xunit;
using System.Security.Cryptography;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class TransferProtocolTests
{
    [Fact]
    public void UpdateDownloadsUseSharedFifteenMinuteAndThreeMinuteTimeouts()
    {
        Assert.Equal(15, UpdateManager.DownloadTotalTimeoutMinutes);
        Assert.Equal(3, UpdateManager.DownloadIdleTimeoutMinutes);
    }

    [Fact]
    public void DownloadProgressDoesNotReachOneBeforeIntegrityVerification()
    {
        Assert.Equal(0.5, UpdateManager.GetDownloadProgress(50, 100));
        Assert.Equal(0.99, UpdateManager.GetDownloadProgress(100, 100));
        Assert.Equal(0.99, UpdateManager.GetDownloadProgress(150, 100));
        Assert.Equal(0, UpdateManager.GetDownloadProgress(100, 0));
    }

    [Fact]
    public void WindowsUpdaterStagesBesideTargetAndContainsRollbackAndDiagnostics()
    {
        var script = UpdateManager.BuildWindowsUpdaterScript(
            123,
            @"C:\Users\O'Brien\AppData\Local\Swift Share\Updates\SwiftShare-update.exe",
            @"C:\Apps\Swift Share\SwiftShare.exe",
            @"C:\Apps\Swift Share\.SwiftShare-update-stage.exe",
            @"C:\Apps\Swift Share\SwiftShare.exe.previous",
            @"C:\Users\O'Brien\AppData\Local\Swift Share\update.log");

        Assert.Contains("[System.IO.File]::Move($staged, $target)", script);
        Assert.Contains("Rollback failed", script);
        Assert.Contains("update.log", script);
        Assert.Contains("O''Brien", script);
    }

    [Fact]
    public void WindowsInstallerUpdaterRunsSetupSilentlyAndChecksInstallMarker()
    {
        var script = UpdateManager.BuildWindowsInstallerUpdaterScript(
            321,
            @"C:\Users\O'Brien\AppData\Local\Swift Share\Updates\SwiftShare-Setup.exe",
            @"C:\Users\O'Brien\AppData\Local\Programs\Swift Share\SwiftShare.exe",
            @"D:\Portable\SwiftShare.exe",
            @"C:\Users\O'Brien\AppData\Local\Swift Share\update.log");

        Assert.Contains("/VERYSILENT", script);
        Assert.Contains("/SUPPRESSMSGBOXES", script);
        Assert.Contains(".swiftshare-installed", script);
        Assert.Contains("Start-Sleep -Seconds 5", script);
        Assert.Contains("Rollback or restart failed", script);
        Assert.Contains("O''Brien", script);
    }

    [Fact]
    public void TransferProgressIsThrottledButAlwaysReportsCompletion()
    {
        var received = new List<double>();
        var sink = new RecordingProgress(received);
        var throttle = new ProgressUpdateThrottle(sink, TimeSpan.FromHours(1));

        throttle.Report(0.1);
        throttle.Report(0.2);
        throttle.Report(0.7);
        throttle.Report(1.0);

        Assert.Equal(new[] { 0.1, 1.0 }, received);
    }

    private sealed class RecordingProgress(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }

    [Fact]
    public void HeaderRoundTripsNameSizeAndSha256()
    {
        var digest = SHA256.HashData("sample payload"u8.ToArray());
        using var stream = new MemoryStream();

        TransferProtocol.WriteHeader(stream, "report.pdf", 123456, digest);
        stream.Position = 0;

        var decoded = TransferProtocol.ReadHeader(stream);
        Assert.Equal("report.pdf", decoded.FileName);
        Assert.Equal(123456, decoded.FileSize);
        Assert.Equal(digest, decoded.Sha256);
    }

    [Fact]
    public void HeaderStripsSenderSuppliedPath()
    {
        using var stream = new MemoryStream();
        TransferProtocol.WriteHeader(stream, @"..\private\document.txt", 0, new byte[32]);
        stream.Position = 0;

        var decoded = TransferProtocol.ReadHeader(stream);
        Assert.Equal("document.txt", decoded.FileName);
    }

    [Fact]
    public void HeaderRejectsThePreviousProtocolVersion()
    {
        using var stream = new MemoryStream();
        stream.Write("SWFT"u8);
        Span<byte> header = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header[..4], 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(header.Slice(4, 8), 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.Slice(12, 4), 1);
        stream.Write(header);
        stream.WriteByte((byte)'a');
        stream.Write(new byte[32]);
        stream.Position = 0;

        Assert.Throws<InvalidDataException>(() => TransferProtocol.ReadHeader(stream));
    }

    [Fact]
    public void HeaderRejectsOutOfRangeFileSize()
    {
        using var stream = new MemoryStream();
        TransferProtocol.WriteHeader(stream, "file.bin", 0, new byte[32]);
        var bytes = stream.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(8, 8), long.MaxValue);
        using var invalid = new MemoryStream(bytes);

        Assert.Throws<InvalidDataException>(() => TransferProtocol.ReadHeader(invalid));
    }

    [Theory]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("../folder/payload.bin", "payload.bin")]
    [InlineData("", "received-file")]
    public void FileNamesAreMadeSafe(string input, string expected)
    {
        Assert.Equal(expected, TransferProtocol.SanitizeFileName(input));
    }
}
