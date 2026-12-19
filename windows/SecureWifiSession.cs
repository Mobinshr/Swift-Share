using System.IO;

namespace SwiftShare;

/// <summary>
/// Direct, unencrypted TCP stream used by the plaintext compatibility release.
/// No ECDH, key derivation, pairing-key authentication, or AEAD records are used.
/// </summary>
internal sealed class WifiPlainSession : IDisposable
{
    internal Stream Stream { get; }

    private WifiPlainSession(Stream networkStream)
    {
        Stream = networkStream;
    }

    internal static WifiPlainSession Open(Stream networkStream)
    {
        ArgumentNullException.ThrowIfNull(networkStream);
        if (!networkStream.CanRead || !networkStream.CanWrite)
            throw new IOException("The Wi-Fi network stream is not readable and writable.");
        return new WifiPlainSession(networkStream);
    }

    public void Dispose() => Stream.Dispose();
}
