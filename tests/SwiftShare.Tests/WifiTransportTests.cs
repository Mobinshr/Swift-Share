using Xunit;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Text;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class WifiTransportTests
{
    [Fact]
    public void DiscoveryResponsesRoundTripDeviceNameAndPort()
    {
        var response = WifiTransport.CreateDiscoveryResponse("My Android Phone");

        var parsed = WifiTransport.TryParseResponse(
            response, response.Length, IPAddress.Parse("192.168.1.25"), out var peer);

        Assert.True(parsed);
        Assert.NotNull(peer);
        Assert.Equal("My Android Phone", peer!.Name);
        Assert.Equal(IPAddress.Parse("192.168.1.25"), peer.Address);
        Assert.Equal(WifiTransport.TcpPort, peer.Port);
    }

    [Fact]
    public void DiscoveryResponseUsesTheSharedBase64UrlWireFormat()
    {
        var response = WifiTransport.CreateDiscoveryResponse("PC");
        Assert.Equal("SWIFT-SHARE-DEVICE/3|43821|UEM", Encoding.UTF8.GetString(response));
    }

    [Fact]
    public void DiscoveryRequestMustMatchExactly()
    {
        var request = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/3");
        Assert.True(WifiTransport.IsDiscoveryRequest(request, request.Length));

        var extended = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/1-extra");
        Assert.False(WifiTransport.IsDiscoveryRequest(extended, extended.Length));
    }

    [Fact]
    public void MalformedDiscoveryResponsesAreIgnored()
    {
        var malformed = Encoding.UTF8.GetBytes("SWIFT-SHARE-DEVICE/1|not-a-port|???");
        Assert.False(WifiTransport.TryParseResponse(
            malformed, malformed.Length, IPAddress.Loopback, out _));
    }
    [Fact]
    public void PairingCodeIsStableAndIndependentOfCertificateOrder()
    {
        var first = new string('0', 64);
        var second = new string('1', 64);

        Assert.Equal("48898489", WifiSecurity.CreatePairingCode(first, second));
        Assert.Equal(
            WifiSecurity.CreatePairingCode(first, second),
            WifiSecurity.CreatePairingCode(second, first));
    }

    [Fact]
    public void SelfSignedRsaDeviceIdentityIsValidatedWithoutAThirdPartyCertificateAuthority()
    {
        var deviceId = Guid.NewGuid();
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            $"CN=Swift Share Device {deviceId:D}",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(2));

        Assert.True(WifiSecurity.IsValidIdentityCertificate(certificate));
        Assert.True(WifiSecurity.TryGetDeviceId(certificate, out var parsedId));
        Assert.Equal(deviceId.ToString("D"), parsedId);
    }

    [Fact]
    public void WeakRsaDeviceIdentityIsRejected()
    {
        using var rsa = RSA.Create(1024);
        var request = new CertificateRequest(
            $"CN=Swift Share Device {Guid.NewGuid():D}",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(2));

        Assert.False(WifiSecurity.IsValidIdentityCertificate(certificate));
    }


    [Fact]
    public void ProtocolTwoDiscoveryRequestIsNotAcceptedByVersionThree()
    {
        var oldRequest = Encoding.UTF8.GetBytes("SWIFT-SHARE-DISCOVER/2");
        Assert.False(WifiTransport.IsDiscoveryRequest(oldRequest, oldRequest.Length));
    }


}
