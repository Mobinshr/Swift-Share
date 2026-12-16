using System.Security.Cryptography;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class LocalSendTlsIdentityTests
{
    [Fact]
    public void IdentityIsStableAcrossReadsAndUsesUppercaseSha256Fingerprint()
    {
        var certificate = LocalSendTlsIdentity.Certificate;
        var firstFingerprint = LocalSendTlsIdentity.Fingerprint;
        var secondFingerprint = LocalSendTlsIdentity.Fingerprint;

        Assert.Equal(firstFingerprint, secondFingerprint);
        Assert.Equal(64, firstFingerprint.Length);
        Assert.Equal(firstFingerprint, firstFingerprint.ToUpperInvariant());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(certificate.RawData)), firstFingerprint);
    }

    [Fact]
    public void OwnCertificatePassesSelfSignedValidationAndFingerprintPinning()
    {
        var certificate = LocalSendTlsIdentity.Certificate;

        Assert.True(LocalSendTlsIdentity.ValidatePeerCertificate(certificate));
        Assert.True(LocalSendTlsIdentity.ValidatePeerCertificate(
            certificate, LocalSendTlsIdentity.Fingerprint));
        Assert.False(LocalSendTlsIdentity.ValidatePeerCertificate(
            certificate, new string('0', 64)));
    }

    [Fact]
    public void FingerprintComparisonIsCaseInsensitiveAndIgnoresSeparators()
    {
        var certificate = LocalSendTlsIdentity.Certificate;
        var expected = string.Join(":", Enumerable.Range(0, 32)
            .Select(index => LocalSendTlsIdentity.Fingerprint.Substring(index * 2, 2).ToLowerInvariant()));

        Assert.True(LocalSendTlsIdentity.ValidatePeerCertificate(certificate, expected));
    }
}
