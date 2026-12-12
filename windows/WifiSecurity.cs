using System.Buffers.Binary;
using System.Formats.Asn1;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

namespace SwiftShare;

internal sealed record SecureWifiPeer(
    string DeviceId,
    string Fingerprint,
    string PairingCode,
    bool WasAlreadyTrusted);

internal sealed class SecureWifiSession : IAsyncDisposable
{
    internal SecureWifiSession(SslStream stream, SecureWifiPeer peer)
    {
        Stream = stream;
        Peer = peer;
    }

    internal SslStream Stream { get; }
    internal SecureWifiPeer Peer { get; }

    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

internal static class WifiSecurity
{
    internal const int ProtocolVersion = 3;
    internal const string RequiredTlsProtocol = "TLS 1.2";
    internal const string RequiredCipherSuite = "TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256";
    internal const string ApplicationProtocolMarker = "SWIFT-SHARE-WIFI/3";
    private const byte TrustedState = 0x31;
    private const byte UntrustedState = 0x30;
    private const byte AcceptedDecision = 0x41;
    private const byte RejectedDecision = 0x40;
    private const string SubjectPrefix = "CN=Swift Share Device ";
    private const string PairingLabel = "SwiftShare-WiFi-Pair-v3";
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PairingTimeout = TimeSpan.FromSeconds(60);
    private static readonly Regex DeviceIdPattern = new(
        @"CN=Swift Share Device ([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    internal static X509Certificate2 GetOrCreateIdentity(AppPreferences preferences)
    {
        if (!Guid.TryParse(preferences.WifiDeviceId, out var deviceGuid))
        {
            deviceGuid = Guid.NewGuid();
            preferences.WifiDeviceId = deviceGuid.ToString("D");
            preferences.Save();
        }

        var subject = SubjectPrefix + deviceGuid.ToString("D");
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);

        var existing = store.Certificates
            .Find(X509FindType.FindBySubjectDistinguishedName, subject, validOnly: false)
            .OfType<X509Certificate2>()
            .FirstOrDefault(certificate =>
                certificate.HasPrivateKey &&
                certificate.NotBefore.ToUniversalTime() <= DateTime.UtcNow.AddMinutes(5) &&
                certificate.NotAfter.ToUniversalTime() > DateTime.UtcNow.AddDays(30) &&
                IsValidIdentityCertificate(certificate));

        if (existing is not null)
            return new X509Certificate2(existing);

        // A replaced/expired local key receives a new device identity. Peers must pair it again.
        foreach (var old in store.Certificates
                     .Find(X509FindType.FindBySubjectDistinguishedName, subject, validOnly: false)
                     .OfType<X509Certificate2>()
                     .ToArray())
        {
            store.Remove(old);
        }

        deviceGuid = Guid.NewGuid();
        preferences.WifiDeviceId = deviceGuid.ToString("D");
        preferences.Save();

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            SubjectPrefix + deviceGuid.ToString("D"),
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(
            certificateAuthority: false, hasPathLengthConstraint: false, pathLengthConstraint: 0,
            critical: true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature, critical: true));
        var enhancedUsage = new OidCollection
        {
            new("1.3.6.1.5.5.7.3.1"), // TLS Web Server Authentication
            new("1.3.6.1.5.5.7.3.2")  // TLS Web Client Authentication
        };
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(enhancedUsage, critical: true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, critical: false));

        using var created = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddYears(10));
        store.Add(created);

        var persisted = store.Certificates
            .Find(X509FindType.FindBySubjectDistinguishedName,
                SubjectPrefix + deviceGuid.ToString("D"), validOnly: false)
            .OfType<X509Certificate2>()
            .FirstOrDefault(certificate => certificate.HasPrivateKey && IsValidIdentityCertificate(certificate));

        return persisted is null
            ? throw new CryptographicException("The Windows device identity could not be persisted in the current-user certificate store.")
            : new X509Certificate2(persisted);
    }

    internal static bool IsValidIdentityCertificate(X509Certificate2 certificate)
    {
        try
        {
            if (certificate.SubjectName.RawData.Length == 0 ||
                !certificate.SubjectName.RawData.SequenceEqual(certificate.IssuerName.RawData))
                return false;
            if (certificate.NotBefore.ToUniversalTime() > DateTime.UtcNow.AddMinutes(5) ||
                certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
                return false;
            if (certificate.GetRSAPublicKey()?.KeySize < 2048)
                return false;
            if (!TryGetDeviceId(certificate, out _))
                return false;

            if (certificate.SignatureAlgorithm.Value != "1.2.840.113549.1.1.11")
                return false;

            var basicConstraints = certificate.Extensions
                .OfType<X509BasicConstraintsExtension>()
                .FirstOrDefault();
            if (basicConstraints?.CertificateAuthority == true)
                return false;

            var keyUsage = certificate.Extensions
                .OfType<X509KeyUsageExtension>()
                .FirstOrDefault();
            if (keyUsage is not null &&
                (keyUsage.KeyUsages & X509KeyUsageFlags.DigitalSignature) == 0)
                return false;

            // AndroidKeyStore self-signed identities may omit EKU; when present it must allow
            // both server and client authentication.
            var enhancedUsage = certificate.Extensions
                .OfType<X509EnhancedKeyUsageExtension>()
                .FirstOrDefault();
            if (enhancedUsage is not null &&
                (!enhancedUsage.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == "1.3.6.1.5.5.7.3.1") ||
                 !enhancedUsage.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == "1.3.6.1.5.5.7.3.2")))
                return false;

            var reader = new AsnReader(certificate.RawData, AsnEncodingRules.DER);
            var certificateSequence = reader.ReadSequence();
            var tbsCertificate = certificateSequence.ReadEncodedValue();
            var signatureAlgorithm = certificateSequence.ReadSequence();
            if (signatureAlgorithm.ReadObjectIdentifier() != "1.2.840.113549.1.1.11")
                return false;
            while (signatureAlgorithm.HasData)
                signatureAlgorithm.ReadEncodedValue();
            var signature = certificateSequence.ReadBitString(out var unusedBits);
            if (unusedBits != 0 || certificateSequence.HasData || reader.HasData)
                return false;

            using var rsa = certificate.GetRSAPublicKey();
            return rsa is not null &&
                rsa.VerifyData(
                    tbsCertificate.Span,
                    signature,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);
        }
        catch (Exception error) when (error is CryptographicException or AsnContentException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    internal static bool TryGetDeviceId(X509Certificate2 certificate, out string deviceId)
    {
        var match = DeviceIdPattern.Match(certificate.Subject);
        if (match.Success && Guid.TryParse(match.Groups[1].Value, out var parsed))
        {
            deviceId = parsed.ToString("D");
            return true;
        }

        deviceId = string.Empty;
        return false;
    }

    internal static string GetFingerprint(X509Certificate2 certificate) =>
        Convert.ToHexString(SHA256.HashData(certificate.RawData));

    internal static string CreatePairingCode(string firstFingerprint, string secondFingerprint)
    {
        var first = Convert.FromHexString(firstFingerprint);
        var second = Convert.FromHexString(secondFingerprint);
        if (first.Length != 32 || second.Length != 32)
            throw new CryptographicException("A Wi-Fi identity fingerprint is invalid.");

        if (StringComparer.Ordinal.Compare(firstFingerprint, secondFingerprint) > 0)
            (first, second) = (second, first);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.ASCII.GetBytes(PairingLabel));
        hash.AppendData(first);
        hash.AppendData(second);
        var digest = hash.GetHashAndReset();
        var value = BinaryPrimitives.ReadUInt64BigEndian(digest.AsSpan(0, 8)) % 100_000_000UL;
        return value.ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static async Task<SecureWifiSession> AuthenticateClientAsync(
        TcpClient client,
        AppPreferences preferences,
        Func<SecureWifiPeer, CancellationToken, Task<bool>> confirmPairing,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        var identity = GetOrCreateIdentity(preferences);
        var ssl = new SslStream(
            client.GetStream(),
            leaveInnerStreamOpen: false,
            userCertificateValidationCallback: (_, certificate, _, _) =>
                certificate is not null && ValidateRemoteCertificate(certificate));

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(HandshakeTimeout);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "Swift Share Device",
                ClientCertificates = new X509CertificateCollection { identity },
                EnabledSslProtocols = SslProtocols.Tls12,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                AllowRenegotiation = false
            }, timeout.Token).ConfigureAwait(false);

            EnsureStrongTls(ssl);
            var remote = GetRemoteCertificate(ssl);
            var peer = await EstablishMutualTrustAsync(
                ssl, identity, remote, preferences, confirmPairing, cancellationToken).ConfigureAwait(false);
            return new SecureWifiSession(ssl, peer);
        }
        catch
        {
            await ssl.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            identity.Dispose();
        }
    }

    internal static async Task<SecureWifiSession> AuthenticateServerAsync(
        TcpClient client,
        AppPreferences preferences,
        Func<SecureWifiPeer, CancellationToken, Task<bool>> confirmPairing,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        var identity = GetOrCreateIdentity(preferences);
        var ssl = new SslStream(
            client.GetStream(),
            leaveInnerStreamOpen: false,
            userCertificateValidationCallback: (_, certificate, _, _) =>
                certificate is not null && ValidateRemoteCertificate(certificate));

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(HandshakeTimeout);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = identity,
                ClientCertificateRequired = true,
                EnabledSslProtocols = SslProtocols.Tls12,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                AllowRenegotiation = false
            }, timeout.Token).ConfigureAwait(false);

            EnsureStrongTls(ssl);
            var remote = GetRemoteCertificate(ssl);
            var peer = await EstablishMutualTrustAsync(
                ssl, identity, remote, preferences, confirmPairing, cancellationToken).ConfigureAwait(false);
            return new SecureWifiSession(ssl, peer);
        }
        catch
        {
            await ssl.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            identity.Dispose();
        }
    }

    private static bool ValidateRemoteCertificate(X509Certificate certificate)
    {
        try
        {
            using var converted = new X509Certificate2(certificate);
            return IsValidIdentityCertificate(converted);
        }
        catch (Exception error) when (error is CryptographicException or AsnContentException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static X509Certificate2 GetRemoteCertificate(SslStream ssl)
    {
        if (ssl.RemoteCertificate is null)
            throw new AuthenticationException("The other device did not present a cryptographic identity certificate.");

        var certificate = new X509Certificate2(ssl.RemoteCertificate);
        if (!IsValidIdentityCertificate(certificate))
        {
            certificate.Dispose();
            throw new AuthenticationException("The Wi-Fi peer identity certificate is invalid.");
        }
        return certificate;
    }

    private static void EnsureStrongTls(SslStream ssl)
    {
        if (ssl.SslProtocol != SslProtocols.Tls12)
            throw new AuthenticationException("Swift Share requires TLS 1.2 on Windows 10.");
        if (ssl.NegotiatedCipherSuite is not (
            TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256 or
            TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384))
            throw new AuthenticationException(
                $"The negotiated Wi-Fi cipher suite is not allowed: {ssl.NegotiatedCipherSuite}.");
        if (ssl.RemoteCertificate is null || ssl.LocalCertificate is null)
            throw new AuthenticationException("Mutual TLS authentication did not provide both device certificates.");
    }

    private static async Task<SecureWifiPeer> EstablishMutualTrustAsync(
        SslStream stream,
        X509Certificate2 localCertificate,
        X509Certificate2 remoteCertificate,
        AppPreferences preferences,
        Func<SecureWifiPeer, CancellationToken, Task<bool>> confirmPairing,
        CancellationToken cancellationToken)
    {
        using (remoteCertificate)
        using (var pairingTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            pairingTimeout.CancelAfter(PairingTimeout);
            var pairingToken = pairingTimeout.Token;
            if (!TryGetDeviceId(remoteCertificate, out var peerId))
                throw new AuthenticationException("The peer device identity could not be read.");

            var fingerprint = GetFingerprint(remoteCertificate);
            var wasAlreadyTrusted = false;
            if (preferences.TrustedWifiPeers.TryGetValue(peerId, out var storedFingerprint))
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(storedFingerprint, fingerprint))
                    throw new AuthenticationException(
                        "The saved Wi-Fi device identity has changed. Revoke the old pairing before trusting this device again.");
                wasAlreadyTrusted = true;
            }

            var localState = wasAlreadyTrusted ? TrustedState : UntrustedState;
            await ExchangeByteAsync(stream, localState, pairingToken).ConfigureAwait(false);
            var remoteState = await ReadByteAsync(stream, pairingToken).ConfigureAwait(false);
            if (remoteState is not (TrustedState or UntrustedState))
                throw new AuthenticationException("The peer sent an invalid Wi-Fi trust-state message.");

            var needsPairing = !wasAlreadyTrusted || remoteState == UntrustedState;
            var pairingCode = CreatePairingCode(
                GetFingerprint(localCertificate), fingerprint);
            var peer = new SecureWifiPeer(
                peerId, fingerprint, pairingCode, wasAlreadyTrusted);

            if (needsPairing)
            {
                var accepted = await confirmPairing(peer, pairingToken).ConfigureAwait(false);
                await ExchangeByteAsync(
                    stream, accepted ? AcceptedDecision : RejectedDecision, pairingToken).ConfigureAwait(false);
                var remoteDecision = await ReadByteAsync(stream, pairingToken).ConfigureAwait(false);
                if (!accepted || remoteDecision != AcceptedDecision)
                    throw new AuthenticationException(
                        "Wi-Fi device pairing was rejected or the verification code did not match.");
            }

            await VerifyApplicationProtocolAsync(stream, pairingToken).ConfigureAwait(false);

            // Pin only after both users accepted the same code and both peers agreed on protocol v3.
            if (needsPairing)
            {
                preferences.TrustedWifiPeers[peerId] = fingerprint;
                preferences.Save();
            }

            return peer with { WasAlreadyTrusted = wasAlreadyTrusted };
        }
    }

    private static async Task VerifyApplicationProtocolAsync(
        SslStream stream,
        CancellationToken cancellationToken)
    {
        var marker = Encoding.ASCII.GetBytes(ApplicationProtocolMarker);
        await stream.WriteAsync(marker, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

        var remote = new byte[marker.Length];
        var offset = 0;
        while (offset < remote.Length)
        {
            var read = await stream.ReadAsync(remote.AsMemory(offset), cancellationToken).ConfigureAwait(false);
            if (read == 0)
                throw new EndOfStreamException("The secure Wi-Fi protocol negotiation was interrupted.");
            offset += read;
        }

        if (!CryptographicOperations.FixedTimeEquals(marker, remote))
            throw new AuthenticationException("The peer does not support secure Swift Share Wi-Fi protocol v3.");
    }

    private static async Task ExchangeByteAsync(
        Stream stream,
        byte value,
        CancellationToken cancellationToken)
    {
        var outgoing = new[] { value };
        await stream.WriteAsync(outgoing, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<byte> ReadByteAsync(Stream stream, CancellationToken cancellationToken)
    {
        var incoming = new byte[1];
        var read = await stream.ReadAsync(incoming, cancellationToken).ConfigureAwait(false);
        if (read != 1)
            throw new EndOfStreamException("The secure Wi-Fi handshake ended before peer verification completed.");
        return incoming[0];
    }
}
