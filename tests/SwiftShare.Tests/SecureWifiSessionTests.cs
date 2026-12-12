using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class SecureWifiSessionTests
{
    [Fact]
    public async Task PairedDevicesAuthenticateAndCanExchangeEncryptedRecordsWithoutVerificationCodes()
    {
        var secret = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(endpoint.Address, endpoint.Port);
        using var server = await listener.AcceptTcpClientAsync();
        await connectTask;
        client.ReceiveTimeout = 5_000;
        client.SendTimeout = 5_000;
        server.ReceiveTimeout = 5_000;
        server.SendTimeout = 5_000;

        var serverHandshake = Task.Run(() =>
            SecureWifiSession.Establish(server.GetStream(), initiator: false, pairingSecret: secret));
        using var clientSession = await Task.Run(() =>
            SecureWifiSession.Establish(client.GetStream(), initiator: true, pairingSecret: secret.ToArray()));
        using var serverSession = await serverHandshake;

        Assert.Equal("", clientSession.VerificationCode);
        Assert.Equal("", serverSession.VerificationCode);
        var message = Encoding.UTF8.GetBytes("trusted encrypted transfer");
        await clientSession.Stream.WriteAsync(message);
        await clientSession.Stream.FlushAsync();
        var received = new byte[message.Length];
        await serverSession.Stream.ReadExactlyAsync(received);
        Assert.Equal(message, received);
    }

    [Fact]
    public async Task RejectsPeerWithTheWrongStoredPairingKey()
    {
        var correctKey = Enumerable.Repeat((byte)0x27, 32).ToArray();
        var wrongKey = Enumerable.Repeat((byte)0x93, 32).ToArray();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(endpoint.Address, endpoint.Port);
        using var server = await listener.AcceptTcpClientAsync();
        await connectTask;
        client.ReceiveTimeout = 5_000;
        server.ReceiveTimeout = 5_000;

        var serverHandshake = Task.Run(() =>
            Assert.Throws<CryptographicException>(() =>
                SecureWifiSession.Establish(server.GetStream(), initiator: false, pairingSecret: correctKey)));
        var clientHandshake = Task.Run(() =>
            Assert.Throws<CryptographicException>(() =>
                SecureWifiSession.Establish(client.GetStream(), initiator: true, pairingSecret: wrongKey)));
        await Task.WhenAll(serverHandshake, clientHandshake);
    }

    [Fact]
    public async Task RejectsLegacyPlaintextPeerWithoutFallback()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(endpoint.Address, endpoint.Port);
        using var server = await listener.AcceptTcpClientAsync();
        await connectTask;

        await server.GetStream().WriteAsync("SWFT"u8.ToArray());
        await server.GetStream().FlushAsync();

        Assert.Throws<System.Security.Cryptography.CryptographicException>(() =>
            SecureWifiSession.Establish(client.GetStream(), initiator: true));
    }

    [Fact]
    public async Task PeersDeriveTheSameCodeAndExchangeEncryptedRecordsInBothDirections()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(endpoint.Address, endpoint.Port);
        using var server = await listener.AcceptTcpClientAsync();
        await connectTask;
        client.ReceiveTimeout = 5_000;
        client.SendTimeout = 5_000;
        server.ReceiveTimeout = 5_000;
        server.SendTimeout = 5_000;

        var serverHandshake = Task.Run(() =>
            SecureWifiSession.Establish(server.GetStream(), initiator: false));
        using var clientSession = await Task.Run(() =>
            SecureWifiSession.Establish(client.GetStream(), initiator: true));
        using var serverSession = await serverHandshake;

        Assert.Equal(clientSession.VerificationCode, serverSession.VerificationCode);
        Assert.Equal(8, clientSession.VerificationCode.Length);

        var message = Encoding.UTF8.GetBytes("encrypted Windows to Android payload");
        await clientSession.Stream.WriteAsync(message);
        await clientSession.Stream.FlushAsync();
        var received = new byte[message.Length];
        await serverSession.Stream.ReadExactlyAsync(received);
        Assert.Equal(message, received);

        var reply = Encoding.UTF8.GetBytes("encrypted Android to Windows acknowledgement");
        await serverSession.Stream.WriteAsync(reply);
        await serverSession.Stream.FlushAsync();
        var returned = new byte[reply.Length];
        await clientSession.Stream.ReadExactlyAsync(returned);
        Assert.Equal(reply, returned);
    }
}
