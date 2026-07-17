using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ecs.Feval.Transport.Protocol;

namespace Ecs.Feval.Transport.Discovery
{
    /// <summary>
    /// Client-side LAN discovery: sends a ping via broadcast AND multicast (corporate
    /// networks often block one of the two), then collects announces for a time window.
    /// </summary>
    public static class FevalDiscovery
    {
        public static async Task<List<AnnouncePong>> DiscoverAsync(
            int timeoutMs = 2000, int port = ProtocolConstants.DefaultDiscoveryPort,
            Action<AnnouncePong> onFound = null)
        {
            var results = new List<AnnouncePong>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            using var udp = new UdpClient { EnableBroadcast = true };
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));

            var ping = Encoding.UTF8.GetBytes(MessageSerializer.Serialize(new DiscoverPing()));
            try { await udp.SendAsync(ping, ping.Length, new IPEndPoint(IPAddress.Broadcast, port)); }
            catch (Exception) { /* broadcast may be blocked */ }
            try
            {
                await udp.SendAsync(ping, ping.Length,
                    new IPEndPoint(IPAddress.Parse(ProtocolConstants.DiscoveryMulticastAddress), port));
            }
            catch (Exception) { /* multicast may be blocked */ }

            var deadline = Environment.TickCount + timeoutMs;
            while (true)
            {
                var remaining = deadline - Environment.TickCount;
                if (remaining <= 0)
                    break;

                var receiveTask = udp.ReceiveAsync();
                var completed = await Task.WhenAny(receiveTask, Task.Delay(remaining));
                if (completed != receiveTask)
                    break;

                try
                {
                    var datagram = await receiveTask;
                    var text = Encoding.UTF8.GetString(datagram.Buffer);
                    if (MessageSerializer.PeekType(text) != AnnouncePong.Type)
                        continue;
                    var announce = MessageSerializer.Deserialize<AnnouncePong>(text);
                    announce.Ip ??= datagram.RemoteEndPoint.Address.ToString();
                    var key = $"{announce.Ip}:{announce.Port}";
                    if (seen.Add(key))
                    {
                        results.Add(announce);
                        onFound?.Invoke(announce);
                    }
                }
                catch (Exception)
                {
                    // malformed datagram from something else on the port — ignore
                }
            }
            return results;
        }

        /// <summary>
        /// Explicit CIDR TCP-connect sweep for networks where UDP is blocked entirely.
        /// Opt-in only (feval2 discover --scan 172.20.0.0/24).
        /// </summary>
        public static async Task<List<string>> ScanAsync(string cidr, int port, int connectTimeoutMs = 200,
            int parallelism = 64, CancellationToken cancellation = default)
        {
            var (network, maskBits) = ParseCidr(cidr);
            if (maskBits < 16)
                throw new ArgumentException("refusing to scan more than a /16 — narrow the CIDR");

            var found = new List<string>();
            var gate = new SemaphoreSlim(parallelism);
            var tasks = new List<Task>();
            var hostCount = 1 << (32 - maskBits);

            for (var i = 1; i < hostCount - 1; i++)
            {
                var address = new IPAddress(HostOrderToBytes(network + (uint)i));
                tasks.Add(ProbeAsync(address));
            }
            await Task.WhenAll(tasks);
            return found;

            async Task ProbeAsync(IPAddress address)
            {
                await gate.WaitAsync(cancellation);
                try
                {
                    using var client = new TcpClient();
                    var connect = client.ConnectAsync(address, port);
                    var done = await Task.WhenAny(connect, Task.Delay(connectTimeoutMs, cancellation));
                    if (done == connect && client.Connected)
                        lock (found)
                            found.Add($"{address}:{port}");
                }
                catch (Exception)
                {
                    // closed / unreachable
                }
                finally
                {
                    gate.Release();
                }
            }
        }

        private static (uint Network, int MaskBits) ParseCidr(string cidr)
        {
            var slash = cidr.IndexOf('/');
            if (slash < 0)
                throw new ArgumentException($"invalid CIDR '{cidr}' — expected e.g. 192.168.1.0/24");
            var address = IPAddress.Parse(cidr.Substring(0, slash));
            var maskBits = int.Parse(cidr.Substring(slash + 1));
            var bytes = address.GetAddressBytes();
            var value = (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
            var mask = maskBits == 0 ? 0u : uint.MaxValue << (32 - maskBits);
            return (value & mask, maskBits);
        }

        private static byte[] HostOrderToBytes(uint value) => new[]
        {
            (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value,
        };
    }
}
