using System.Collections.Concurrent;
using System.Net.Http;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SwiftShare;

internal sealed record LocalSendDiscoveredDevice(
    string Name, IPAddress Address, int Port, string Protocol, string Fingerprint,
    string Version, string? DeviceModel, string? DeviceType, bool Download);

/// <summary>LocalSend v2.2 multicast discovery with TLS certificate pinning.</summary>
internal sealed class LocalSendDiscoveryService : IAsyncDisposable
{
    private readonly LocalSendDeviceInfo _localInfo;
    private readonly Action<LocalSendDiscoveredDevice> _onDeviceDiscovered;
    private readonly Action<string>? _onDiagnostic;
    private readonly UdpClient _receiver;
    private readonly List<UdpClient> _senders = new();
    private readonly ConcurrentDictionary<string, byte> _probing = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, LocalSendDiscoveredDevice> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _receiveTask;
    private readonly Task _announceTask;

    internal LocalSendDiscoveryService(
        LocalSendDeviceInfo localInfo,
        Action<LocalSendDiscoveredDevice> onDeviceDiscovered,
        Action<string>? onDiagnostic = null)
    {
        _localInfo = localInfo;
        _onDeviceDiscovered = onDeviceDiscovered;
        _onDiagnostic = onDiagnostic;
        _receiver = new UdpClient(AddressFamily.InterNetwork);
        _receiver.Client.ExclusiveAddressUse = false;
        _receiver.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _receiver.Client.Bind(new IPEndPoint(IPAddress.Any, LocalSendProtocol.MulticastPort));

        foreach (var address in GetUsableIpv4Addresses())
        {
            try
            {
                _receiver.JoinMulticastGroup(IPAddress.Parse(LocalSendProtocol.MulticastAddress), address);
                _senders.Add(new UdpClient(new IPEndPoint(address, 0))
                {
                    Ttl = 1,
                    MulticastLoopback = true
                });
            }
            catch (Exception error)
            {
                _onDiagnostic?.Invoke("Could not join LocalSend multicast on " + address + ": " + error.Message);
            }
        }

        if (_senders.Count == 0)
        {
            _receiver.Dispose();
            throw new SocketException((int)SocketError.AddressNotAvailable);
        }
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_stop.Token));
        _announceTask = Task.Run(() => AnnounceLoopAsync(_stop.Token));
    }

    internal IReadOnlyList<LocalSendDiscoveredDevice> Devices =>
        _devices.Values.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    internal Task AnnounceNowAsync(CancellationToken token = default) => AnnounceBurstAsync(token);

    private async Task AnnounceLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await AnnounceBurstAsync(token).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                _onDiagnostic?.Invoke("LocalSend announcement failed: " + error.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
            }
        }
    }

    private async Task AnnounceBurstAsync(CancellationToken token)
    {
        var payload = Encoding.UTF8.GetBytes(LocalSendProtocol.SerializeAnnouncement(_localInfo));
        var target = new IPEndPoint(IPAddress.Parse(LocalSendProtocol.MulticastAddress), LocalSendProtocol.MulticastPort);
        foreach (var pause in new[] { 100, 500, 2_000 })
        {
            await Task.Delay(pause, token).ConfigureAwait(false);
            foreach (var sender in _senders)
            {
                token.ThrowIfCancellationRequested();
                try { await sender.SendAsync(payload, target).ConfigureAwait(false); }
                catch (SocketException error) { _onDiagnostic?.Invoke("Multicast send failed: " + error.Message); }
            }
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            UdpReceiveResult packet;
            try { packet = await _receiver.ReceiveAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (token.IsCancellationRequested) { break; }
            catch (SocketException error)
            {
                _onDiagnostic?.Invoke("LocalSend multicast receive failed: " + error.Message);
                await Task.Delay(300, token).ConfigureAwait(false);
                continue;
            }

            var announcement = LocalSendProtocol.ParseAnnouncement(Encoding.UTF8.GetString(packet.Buffer));
            if (announcement is null ||
                announcement.Fingerprint.Equals(LocalSendTlsIdentity.Fingerprint, StringComparison.OrdinalIgnoreCase))
                continue;

            var key = announcement.Fingerprint + "@" + packet.RemoteEndPoint.Address + ":" + announcement.Port;
            if (!_probing.TryAdd(key, 0)) continue;
            _ = ProbeAndPublishAsync(key, packet.RemoteEndPoint.Address, announcement, token);
        }
    }

    private async Task ProbeAndPublishAsync(
        string key, IPAddress host, LocalSendDeviceInfo announcement, CancellationToken token)
    {
        try
        {
            var device = await RegisterWithPeerAsync(host, announcement, token).ConfigureAwait(false);
            if (device is null) return;
            if (_devices.TryAdd(device.Fingerprint.ToUpperInvariant(), device))
            {
                _onDeviceDiscovered(device);
                _onDiagnostic?.Invoke("Verified LocalSend device " + device.Name + " at " + host + ":" + device.Port);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            _onDiagnostic?.Invoke("LocalSend register probe failed: " + error.Message);
        }
        finally { _probing.TryRemove(key, out _); }
    }

    private async Task<LocalSendDiscoveredDevice?> RegisterWithPeerAsync(
        IPAddress host, LocalSendDeviceInfo announcement, CancellationToken token)
    {
        if (!LocalSendProtocol.IsSupportedProtocol(announcement.Protocol) || announcement.Port is not int port)
            return null;

        using var handler = new HttpClientHandler();
        if (announcement.Protocol == "https")
        {
            handler.ClientCertificates.Add(LocalSendTlsIdentity.Certificate);
            handler.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
            handler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
            {
                var cert = certificate as X509Certificate2 ??
                    (certificate is null ? null : new X509Certificate2(certificate));
                return LocalSendTlsIdentity.ValidatePeerCertificate(cert, announcement.Fingerprint);
            };
        }
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };
        var address = new UriBuilder(announcement.Protocol!, host.ToString(), port, LocalSendProtocol.Register).Uri;
        using var body = new StringContent(LocalSendProtocol.SerializeRegister(_localInfo), Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(address, body, token).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK) return null;
        var json = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        var remote = LocalSendProtocol.ParseRegisterResponse(json);
        if (remote is null ||
            !remote.Fingerprint.Equals(announcement.Fingerprint, StringComparison.OrdinalIgnoreCase))
            return null;

        return new LocalSendDiscoveredDevice(
            remote.Alias, host, port, announcement.Protocol!, remote.Fingerprint,
            remote.Version, remote.DeviceModel ?? announcement.DeviceModel,
            remote.DeviceType ?? announcement.DeviceType, remote.Download);
    }

    private static IReadOnlyList<IPAddress> GetUsableIpv4Addresses()
    {
        var result = new List<IPAddress>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;
            try
            {
                foreach (var item in network.GetIPProperties().UnicastAddresses)
                {
                    var address = item.Address;
                    if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
                        continue;
                    var bytes = address.GetAddressBytes();
                    if (bytes[0] == 0 || bytes[0] >= 224 || (bytes[0] == 169 && bytes[1] == 254))
                        continue;
                    if (!result.Contains(address)) result.Add(address);
                }
            }
            catch (NetworkInformationException) { }
        }
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        try { _receiver.Dispose(); } catch { }
        foreach (var sender in _senders) try { sender.Dispose(); } catch { }
        try { await Task.WhenAll(_receiveTask, _announceTask).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        _stop.Dispose();
    }
}
