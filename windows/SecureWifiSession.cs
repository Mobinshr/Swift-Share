using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SwiftShare;

/// <summary>
/// Ephemeral P-256 ECDH plus AES-256-GCM record protection for Wi-Fi.
/// First-time unpaired sessions expose a verification code; stored pairing keys
/// authenticate subsequent sessions without repeating the code prompt.
/// </summary>
internal sealed class SecureWifiSession : IDisposable
{
    private static readonly byte[] Magic = "SWFS"u8.ToArray();
    private static readonly byte[] Info = Encoding.ASCII.GetBytes("SwiftShare-WiFi-v1");
    private static readonly byte[] VerifyLabel = Encoding.ASCII.GetBytes("SwiftShare-Verify-v1");

    internal Stream Stream { get; }
    internal string VerificationCode { get; }

    private SecureWifiSession(Stream networkStream, byte[] outgoingKey, byte[] incomingKey,
        byte[] outgoingPrefix, byte[] incomingPrefix, string verificationCode)
    {
        Stream = new AesGcmRecordStream(
            networkStream, outgoingKey, incomingKey, outgoingPrefix, incomingPrefix);
        VerificationCode = verificationCode;
    }

    internal static SecureWifiSession Establish(
        Stream networkStream, bool initiator, byte[]? pairingSecret = null)
    {
        ArgumentNullException.ThrowIfNull(networkStream);
        if (pairingSecret is not null && pairingSecret.Length != 32)
            throw new CryptographicException("A paired Wi-Fi key must contain exactly 256 bits.");
        using var localKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var localNonce = RandomNumberGenerator.GetBytes(32);
        var localPublicKey = localKey.ExportSubjectPublicKeyInfo();

        byte[] clientNonce;
        byte[] serverNonce;
        byte[] peerPublicKey;

        if (initiator)
        {
            WriteHello(networkStream, localNonce, localPublicKey);
            var peer = ReadHello(networkStream);
            clientNonce = localNonce;
            serverNonce = peer.Nonce;
            peerPublicKey = peer.PublicKey;
        }
        else
        {
            var peer = ReadHello(networkStream);
            WriteHello(networkStream, localNonce, localPublicKey);
            clientNonce = peer.Nonce;
            serverNonce = localNonce;
            peerPublicKey = peer.PublicKey;
        }

        using var remoteKey = ECDiffieHellman.Create();
        remoteKey.ImportSubjectPublicKeyInfo(peerPublicKey, out var bytesRead);
        var remoteParameters = remoteKey.ExportParameters(false);
        if (bytesRead != peerPublicKey.Length || remoteKey.KeySize != 256 ||
            remoteParameters.Curve.Oid.Value != "1.2.840.10045.3.1.7")
            throw new CryptographicException("The peer public key is not a valid NIST P-256 key.");

        if (pairingSecret is not null)
        {
            var clientPublicKey = initiator ? localPublicKey : peerPublicKey;
            var serverPublicKey = initiator ? peerPublicKey : localPublicKey;
            var transcript = Encoding.ASCII.GetBytes("SwiftShare-PairAuth-v1|")
                .Concat(clientNonce).Concat(serverNonce)
                .Concat(clientPublicKey).Concat(serverPublicKey).ToArray();
            var localRole = initiator ? "client" : "server";
            var remoteRole = initiator ? "server" : "client";
            var localProof = CreatePairAuthenticationProof(pairingSecret, transcript, localRole);
            networkStream.Write(localProof);
            networkStream.Flush();
            var remoteProof = ReadExactly(networkStream, 32);
            var expectedProof = CreatePairAuthenticationProof(pairingSecret, transcript, remoteRole);
            if (!CryptographicOperations.FixedTimeEquals(remoteProof, expectedProof))
                throw new CryptographicException("The paired device could not be authenticated.");
        }

        var sharedSecret = localKey.DeriveRawSecretAgreement(remoteKey.PublicKey);
        var salt = clientNonce.Concat(serverNonce).ToArray();
        var inputKeyMaterial = pairingSecret is null
            ? sharedSecret
            : sharedSecret.Concat(pairingSecret).ToArray();
        var pseudoRandomKey = Hmac(salt, inputKeyMaterial);
        if (!ReferenceEquals(inputKeyMaterial, sharedSecret))
            CryptographicOperations.ZeroMemory(inputKeyMaterial);
        var material = HkdfExpand(pseudoRandomKey, Info, 72);

        var clientToServerKey = material[..32];
        var serverToClientKey = material[32..64];
        var clientNoncePrefix = material[64..68];
        var serverNoncePrefix = material[68..72];

        var verificationInput = VerifyLabel.Concat(clientNonce).Concat(serverNonce).ToArray();
        var verificationHash = Hmac(pseudoRandomKey, verificationInput);
        var number = BinaryPrimitives.ReadUInt32BigEndian(verificationHash.AsSpan(0, 4)) % 100_000_000U;
        var code = pairingSecret is null ? number.ToString("D8", CultureInfo.InvariantCulture) : "";

        var outgoingKey = initiator ? clientToServerKey : serverToClientKey;
        var incomingKey = initiator ? serverToClientKey : clientToServerKey;
        var outgoingPrefix = initiator ? clientNoncePrefix : serverNoncePrefix;
        var incomingPrefix = initiator ? serverNoncePrefix : clientNoncePrefix;

        CryptographicOperations.ZeroMemory(sharedSecret);
        CryptographicOperations.ZeroMemory(pseudoRandomKey);
        CryptographicOperations.ZeroMemory(material);

        return new SecureWifiSession(
            networkStream, outgoingKey, incomingKey, outgoingPrefix, incomingPrefix, code);
    }

    private static void WriteHello(Stream stream, byte[] nonce, byte[] publicKey)
    {
        if (publicKey.Length is < 1 or > 512)
            throw new CryptographicException("The local public key length is invalid.");
        stream.Write(Magic);
        Span<byte> integer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(integer, 1);
        stream.Write(integer);
        stream.Write(nonce);
        BinaryPrimitives.WriteInt32BigEndian(integer, publicKey.Length);
        stream.Write(integer);
        stream.Write(publicKey);
        stream.Flush();
    }

    private static (byte[] Nonce, byte[] PublicKey) ReadHello(Stream stream)
    {
        var magic = ReadExactly(stream, 4);
        if (!magic.AsSpan().SequenceEqual(Magic))
            throw new CryptographicException(
                "The peer does not support secure Wi-Fi. An unencrypted connection is not accepted.");

        var version = ReadExactly(stream, 4);
        if (BinaryPrimitives.ReadInt32BigEndian(version) != 1)
            throw new CryptographicException("The secure Wi-Fi handshake version is not supported.");

        var nonce = ReadExactly(stream, 32);
        var publicKeyLength = BinaryPrimitives.ReadInt32BigEndian(ReadExactly(stream, 4));
        if (publicKeyLength is < 1 or > 512)
            throw new CryptographicException("The peer public key length is invalid.");
        return (nonce, ReadExactly(stream, publicKeyLength));
    }

    private static byte[] ReadExactly(Stream stream, int length)
    {
        var bytes = new byte[length];
        var offset = 0;
        while (offset < bytes.Length)
        {
            var count = stream.Read(bytes, offset, bytes.Length - offset);
            if (count <= 0) throw new EndOfStreamException("The secure Wi-Fi handshake was interrupted.");
            offset += count;
        }
        return bytes;
    }

    internal static byte[] CreatePairAuthenticationProof(
        byte[] pairingSecret,
        byte[] transcript,
        string role)
    {
        ArgumentNullException.ThrowIfNull(pairingSecret);
        ArgumentNullException.ThrowIfNull(transcript);
        if (pairingSecret.Length != 32)
            throw new CryptographicException("A paired Wi-Fi key must contain exactly 256 bits.");
        if (role is not ("client" or "server"))
            throw new ArgumentException("The secure-session role must be client or server.", nameof(role));

        return Hmac(pairingSecret,
            transcript.Concat(Encoding.ASCII.GetBytes("|" + role)).ToArray());
    }

    private static byte[] Hmac(byte[] key, byte[] data) => HMACSHA256.HashData(key, data);

    private static byte[] HkdfExpand(byte[] pseudoRandomKey, byte[] info, int length)
    {
        using var output = new MemoryStream(length);
        var previous = Array.Empty<byte>();
        for (byte counter = 1; output.Length < length; counter++)
        {
            var input = previous.Concat(info).Append(counter).ToArray();
            previous = Hmac(pseudoRandomKey, input);
            output.Write(previous);
        }
        return output.ToArray()[..length];
    }

    public void Dispose() => Stream.Dispose();

    private sealed class AesGcmRecordStream : Stream
    {
        private const int MaximumRecordBytes = 64 * 1024;
        private const int TagBytes = 16;
        private readonly Stream _inner;
        private readonly byte[] _outgoingKey;
        private readonly byte[] _incomingKey;
        private readonly byte[] _outgoingPrefix;
        private readonly byte[] _incomingPrefix;
        private byte[] _readBuffer = Array.Empty<byte>();
        private int _readOffset;
        private ulong _readSequence;
        private ulong _writeSequence;
        private bool _disposed;

        internal AesGcmRecordStream(Stream inner, byte[] outgoingKey, byte[] incomingKey,
            byte[] outgoingPrefix, byte[] incomingPrefix)
        {
            _inner = inner;
            _outgoingKey = outgoingKey;
            _incomingKey = incomingKey;
            _outgoingPrefix = outgoingPrefix;
            _incomingPrefix = incomingPrefix;
        }

        public override bool CanRead => !_disposed && _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => !_disposed && _inner.CanWrite;
        public override bool CanTimeout => _inner.CanTimeout;
        public override int ReadTimeout
        {
            get => _inner.ReadTimeout;
            set => _inner.ReadTimeout = value;
        }
        public override int WriteTimeout
        {
            get => _inner.WriteTimeout;
            set => _inner.WriteTimeout = value;
        }
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            if (buffer.Length == 0) return 0;
            if (_readOffset >= _readBuffer.Length &&
                !await LoadRecordAsync(cancellationToken).ConfigureAwait(false))
                return 0;

            var count = Math.Min(buffer.Length, _readBuffer.Length - _readOffset);
            _readBuffer.AsMemory(_readOffset, count).CopyTo(buffer);
            _readOffset += count;
            return count;
        }

        public override int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (buffer.Length == 0) return 0;
            if (_readOffset >= _readBuffer.Length && !LoadRecord()) return 0;
            var count = Math.Min(buffer.Length, _readBuffer.Length - _readOffset);
            _readBuffer.AsSpan(_readOffset, count).CopyTo(buffer);
            _readOffset += count;
            return count;
        }

        private bool LoadRecord()
        {
            var first = _inner.ReadByte();
            if (first < 0) return false;
            Span<byte> rest = stackalloc byte[3];
            ReadExactly(_inner, rest);
            var length = (first << 24) | (rest[0] << 16) | (rest[1] << 8) | rest[2];
            ValidateRecordLength(length);
            if (_readSequence == ulong.MaxValue)
                throw new CryptographicException("The encrypted Wi-Fi record counter was exhausted.");

            var encrypted = new byte[length];
            ReadExactly(_inner, encrypted);
            DecryptRecord(encrypted);
            return true;
        }

        private async Task<bool> LoadRecordAsync(CancellationToken cancellationToken)
        {
            var first = new byte[1];
            var firstRead = await _inner.ReadAsync(first.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (firstRead == 0) return false;

            var rest = new byte[3];
            await ReadExactlyAsync(_inner, rest, cancellationToken).ConfigureAwait(false);
            var length = (first[0] << 24) | (rest[0] << 16) | (rest[1] << 8) | rest[2];
            ValidateRecordLength(length);
            if (_readSequence == ulong.MaxValue)
                throw new CryptographicException("The encrypted Wi-Fi record counter was exhausted.");

            var encrypted = new byte[length];
            await ReadExactlyAsync(_inner, encrypted, cancellationToken).ConfigureAwait(false);
            DecryptRecord(encrypted);
            return true;
        }

        private static void ValidateRecordLength(int length)
        {
            if (length is <= TagBytes or > MaximumRecordBytes + TagBytes)
                throw new CryptographicException("An encrypted Wi-Fi record has an invalid length.");
        }

        private void DecryptRecord(byte[] encrypted)
        {
            var clearLength = encrypted.Length - TagBytes;
            var clear = new byte[clearLength];
            using var aes = new AesGcm(_incomingKey, TagBytes);
            var nonce = CreateNonce(_incomingPrefix, _readSequence);
            var aad = CreateAad(_readSequence);
            aes.Decrypt(nonce, encrypted.AsSpan(0, clearLength),
                encrypted.AsSpan(clearLength, TagBytes), clear, aad);
            _readBuffer = clear;
            _readOffset = 0;
            _readSequence++;
        }

        private static async Task ReadExactlyAsync(
            Stream stream, Memory<byte> buffer, CancellationToken cancellationToken)
        {
            var offset = 0;
            while (offset < buffer.Length)
            {
                var count = await stream.ReadAsync(buffer[offset..], cancellationToken)
                    .ConfigureAwait(false);
                if (count <= 0)
                    throw new EndOfStreamException("An encrypted Wi-Fi record was truncated.");
                offset += count;
            }
        }

        public override void Write(byte[] buffer, int offset, int count) =>
            Write(buffer.AsSpan(offset, count));

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            while (!buffer.IsEmpty)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_writeSequence == ulong.MaxValue)
                    throw new CryptographicException("The encrypted Wi-Fi record counter was exhausted.");

                var count = Math.Min(MaximumRecordBytes, buffer.Length);
                var clear = buffer[..count].ToArray();
                var encrypted = new byte[count + TagBytes];
                using (var aes = new AesGcm(_outgoingKey, TagBytes))
                {
                    aes.Encrypt(CreateNonce(_outgoingPrefix, _writeSequence),
                        clear, encrypted.AsSpan(0, count),
                        encrypted.AsSpan(count, TagBytes), CreateAad(_writeSequence));
                }

                var length = new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(length, encrypted.Length);
                await _inner.WriteAsync(length.AsMemory(), cancellationToken).ConfigureAwait(false);
                await _inner.WriteAsync(encrypted.AsMemory(), cancellationToken).ConfigureAwait(false);
                _writeSequence++;
                buffer = buffer[count..];
            }
        }

        public override Task FlushAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _inner.FlushAsync(cancellationToken);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            while (!buffer.IsEmpty)
            {
                if (_writeSequence == ulong.MaxValue)
                    throw new CryptographicException("The encrypted Wi-Fi record counter was exhausted.");
                var count = Math.Min(MaximumRecordBytes, buffer.Length);
                var encrypted = new byte[count + TagBytes];
                using var aes = new AesGcm(_outgoingKey, TagBytes);
                aes.Encrypt(CreateNonce(_outgoingPrefix, _writeSequence),
                    buffer[..count], encrypted.AsSpan(0, count),
                    encrypted.AsSpan(count, TagBytes), CreateAad(_writeSequence));
                Span<byte> length = stackalloc byte[4];
                BinaryPrimitives.WriteInt32BigEndian(length, encrypted.Length);
                _inner.Write(length);
                _inner.Write(encrypted);
                _writeSequence++;
                buffer = buffer[count..];
            }
        }

        public override void Flush()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _inner.Flush();
        }

        private static byte[] CreateNonce(byte[] prefix, ulong sequence)
        {
            var nonce = new byte[12];
            prefix.CopyTo(nonce, 0);
            BinaryPrimitives.WriteUInt64BigEndian(nonce.AsSpan(4), sequence);
            return nonce;
        }

        private static byte[] CreateAad(ulong sequence)
        {
            var aad = new byte[8];
            BinaryPrimitives.WriteUInt64BigEndian(aad, sequence);
            return aad;
        }

        private static void ReadExactly(Stream stream, Span<byte> buffer)
        {
            var offset = 0;
            while (offset < buffer.Length)
            {
                var count = stream.Read(buffer[offset..]);
                if (count <= 0) throw new EndOfStreamException("An encrypted Wi-Fi record was truncated.");
                offset += count;
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                CryptographicOperations.ZeroMemory(_outgoingKey);
                CryptographicOperations.ZeroMemory(_incomingKey);
                _inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
