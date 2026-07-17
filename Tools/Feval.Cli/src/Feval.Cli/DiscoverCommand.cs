using Ecs.Feval.Transport.Discovery;
using Ecs.Feval.Transport.Protocol;
using Newtonsoft.Json;

namespace Ecs.Feval.Cli;

/// <summary>`feval2 discover [--json] [--timeout ms] [--scan CIDR]`</summary>
public static class DiscoverCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        var json = false;
        var timeoutMs = 2000;
        string scanCidr = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--json": json = true; break;
                case "--timeout":
                    if (++i >= args.Length || !int.TryParse(args[i], out timeoutMs))
                    {
                        Console.Error.WriteLine("--timeout requires milliseconds");
                        return 2;
                    }
                    break;
                case "--scan":
                    if (++i >= args.Length)
                    {
                        Console.Error.WriteLine("--scan requires a CIDR, e.g. 192.168.1.0/24");
                        return 2;
                    }
                    scanCidr = args[i];
                    break;
                default:
                    Console.Error.WriteLine($"unknown option '{args[i]}'");
                    return 2;
            }
        }

        var announces = await FevalDiscovery.DiscoverAsync(timeoutMs,
            onFound: json ? null : a =>
                Console.WriteLine($"{a.Ip}:{a.Port}  {a.Device}  {a.App} ({a.Platform})"));

        var scanned = new List<string>();
        if (scanCidr != null)
        {
            if (!json)
                Console.WriteLine($"scanning {scanCidr} on port {ProtocolConstants.DefaultTcpPort}…");
            scanned = await FevalDiscovery.ScanAsync(scanCidr, ProtocolConstants.DefaultTcpPort);
            if (!json)
                foreach (var endpoint in scanned)
                    Console.WriteLine($"{endpoint}  (tcp probe)");
        }

        if (json)
        {
            Console.WriteLine(JsonConvert.SerializeObject(new
            {
                ok = true,
                devices = announces.Select(a => new { device = a.Device, ip = a.Ip, port = a.Port, app = a.App, platform = a.Platform }),
                scanned,
            }));
        }
        else if (announces.Count == 0 && scanned.Count == 0)
        {
            Console.Error.WriteLine("no feval2 endpoints found — is the service running? UDP may be blocked (try --scan CIDR)");
            return 1;
        }
        return 0;
    }
}
