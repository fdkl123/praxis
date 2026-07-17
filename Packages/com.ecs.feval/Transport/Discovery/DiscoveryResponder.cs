using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ecs.Feval.Transport.Protocol;

namespace Ecs.Feval.Transport.Discovery
{
    /// <summary>
    /// Server-side LAN discovery: listens for discover pings on one UDP port and replies
    /// unicast to each ping's source endpoint (no second fixed port, unlike the old tool —
    /// multiple clients can discover concurrently).
    /// </summary>
    public sealed class DiscoveryResponder : IDisposable
    {
        private readonly UdpClient _udp;
        private readonly Func<AnnouncePong> _announceFactory;
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();

        public event Action<Exception> OnError;

        public DiscoveryResponder(int listenPort, Func<AnnouncePong> announceFactory)
        {
            _announceFactory = announceFactory ?? throw new ArgumentNullException(nameof(announceFactory));
            _udp = new UdpClient();
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, listenPort));
            try
            {
                _udp.JoinMulticastGroup(IPAddress.Parse(ProtocolConstants.DiscoveryMulticastAddress));
            }
            catch (Exception)
            {
                // multicast may be blocked on corporate networks; broadcast still works
            }
            _ = ListenLoopAsync();
        }

        private async Task ListenLoopAsync()
        {
            while (!_shutdown.IsCancellationRequested)
            {
                try
                {
                    var result = await _udp.ReceiveAsync().ConfigureAwait(false);
                    var text = Encoding.UTF8.GetString(result.Buffer);
                    if (MessageSerializer.PeekType(text) != DiscoverPing.Type)
                        continue;

                    var announce = _announceFactory();
                    // best local IP for this peer: the socket knows which interface received it
                    announce.Ip ??= GuessLocalAddress(result.RemoteEndPoint);
                    var payload = Encoding.UTF8.GetBytes(MessageSerializer.Serialize(announce));
                    await _udp.SendAsync(payload, payload.Length, result.RemoteEndPoint).ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (Exception ex) when (!_shutdown.IsCancellationRequested)
                {
                    OnError?.Invoke(ex);
                }
            }
        }

        private static string GuessLocalAddress(IPEndPoint peer)
        {
            try
            {
                using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                probe.Connect(peer.Address, peer.Port);
                return (probe.LocalEndPoint as IPEndPoint)?.Address.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Dispose()
        {
            _shutdown.Cancel();
            _udp.Dispose();
        }
    }
}
