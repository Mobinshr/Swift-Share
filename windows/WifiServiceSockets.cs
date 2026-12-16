using System.Net;
using System.Net.Sockets;

namespace SwiftShare;

internal static class WifiServiceSockets
{
    internal static (TcpListener Listener, UdpClient Discovery) Start(
        int tcpPort,
        int discoveryPort,
        IPAddress? bindAddress = null)
    {
        var address = bindAddress ?? IPAddress.Any;
        var listener = new TcpListener(address, tcpPort);
        UdpClient? discovery = null;

        try
        {
            listener.Start();
            discovery = new UdpClient(new IPEndPoint(address, discoveryPort));
            return (listener, discovery);
        }
        catch
        {
            // If either service cannot bind, release the other one before
            // propagating the error. A half-started group must never look ready.
            try { discovery?.Dispose(); } catch { }
            try { listener.Stop(); } catch { }
            throw;
        }
    }
}
