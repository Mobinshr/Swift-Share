using System.Net;
using System.Net.Sockets;
using System.Text;
using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class WifiPlainSessionTests
{
    [Fact]
    public async Task SendsAndReceivesUnmodifiedPlaintextBytesInBothDirections()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient();
        var connectTask = client.ConnectAsync(endpoint.Address, endpoint.Port);
        using var server = await listener.AcceptTcpClientAsync();
        await connectTask;

        using var clientSession = WifiPlainSession.Open(client.GetStream());
        using var serverSession = WifiPlainSession.Open(server.GetStream());

        var message = Encoding.UTF8.GetBytes("plain Windows to Android payload");
        await clientSession.Stream.WriteAsync(message);
        await clientSession.Stream.FlushAsync();
        var received = new byte[message.Length];
        await serverSession.Stream.ReadExactlyAsync(received);
        Assert.Equal(message, received);

        var reply = Encoding.UTF8.GetBytes("plain Android to Windows reply");
        await serverSession.Stream.WriteAsync(reply);
        await serverSession.Stream.FlushAsync();
        var returned = new byte[reply.Length];
        await clientSession.Stream.ReadExactlyAsync(returned);
        Assert.Equal(reply, returned);
    }

    [Fact]
    public async Task AcceptsLegacyPlaintextBytesWithoutAnEncryptionHandshake()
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

        using var session = WifiPlainSession.Open(client.GetStream());
        var received = new byte[4];
        await session.Stream.ReadExactlyAsync(received);
        Assert.Equal("SWFT", Encoding.ASCII.GetString(received));
    }
}
