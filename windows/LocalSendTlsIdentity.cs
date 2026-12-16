using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SwiftShare;

/// <summary>
/// Persistent, per-user LocalSend identity. The self-signed RSA certificate is
/// protected at rest with Windows DPAPI and reused for announcements, TLS
/// client authentication and the inbound TLS server.
/// </summary>
internal static class LocalSendTlsIdentity
{
    private static readonly object Gate = new();
    private static X509Certificate2? _certificate;

    private static string IdentityPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Swift Share",
        "localsend-identity.pfx");

    private static byte[] Entropy => SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes("Mobinshr.SwiftShare.LocalSend.Identity.v1"));

    internal static X509Certificate2 Certificate
    {
        get
        {
            lock (Gate)
            {
                if (_certificate is not null) return _certificate;
                _certificate = LoadOrCreate();
                ValidateSelfSignedCertificate(_certificate);
                return _certificate;
            }
        }
    }

    internal static string Fingerprint =>
        Convert.ToHexString(SHA256.HashData(Certificate.RawData));

    internal static bool ValidatePeerCertificate(
        X509Certificate2? certificate,
        string? expectedFingerprint = null)
    {
        if (certificate is null) return false;

        try
        {
            ValidateSelfSignedCertificate(certificate);
            if (expectedFingerprint is not null)
            {
                var actual = Convert.ToHexString(SHA256.HashData(certificate.RawData));
                if (!actual.Equals(
                        expectedFingerprint.Replace(":", "", StringComparison.Ordinal),
                        StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }
        catch (CryptographicException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (ArgumentException) { return false; }
    }

    internal static void ValidateSelfSignedCertificate(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);

        var now = DateTime.UtcNow;
        if (now < certificate.NotBefore.ToUniversalTime() ||
            now > certificate.NotAfter.ToUniversalTime())
            throw new CryptographicException("The LocalSend certificate is outside its validity period.");

        if (!certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData))
            throw new CryptographicException("The LocalSend certificate is not self-signed.");

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(certificate);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.VerificationTime = now;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        if (!chain.Build(certificate))
            throw new CryptographicException(
                "The LocalSend certificate signature or validity could not be verified: " +
                string.Join("; ", chain.ChainStatus.Select(status => status.StatusInformation.Trim())));
    }

    private static X509Certificate2 LoadOrCreate()
    {
        if (File.Exists(IdentityPath))
        {
            try
            {
                var protectedBytes = File.ReadAllBytes(IdentityPath);
                var pfx = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                try
                {
                    return new X509Certificate2(
                        pfx,
                        (string?)null,
                        X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(pfx);
                }
            }
            catch (Exception error) when (
                error is CryptographicException or IOException or ArgumentException)
            {
                // A damaged or inaccessible identity is recreated below. Peers
                // will see the new fingerprint and safely rediscover this device.
                try { File.Delete(IdentityPath); } catch { }
            }
        }

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=LocalSend User",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        var certificate = request.CreateSelfSigned(
            new DateTimeOffset(1975, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(4096, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var pfxBytes = certificate.Export(X509ContentType.Pfx);
        try
        {
            var protectedBytes = ProtectedData.Protect(pfxBytes, Entropy, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(IdentityPath)!);
            var temporary = IdentityPath + ".tmp";
            File.WriteAllBytes(temporary, protectedBytes);
            File.Move(temporary, IdentityPath, overwrite: true);
            return new X509Certificate2(
                pfxBytes,
                (string?)null,
                X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pfxBytes);
            certificate.Dispose();
        }
    }
}
