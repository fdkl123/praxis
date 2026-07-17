using Ecs.Feval.Transport.Protocol;
using Ecs.Feval.Transport.Tcp;

namespace Ecs.Feval.Cli;

/// <summary>`feval2 repl [host:port]` — interactive session, default 127.0.0.1:9977.</summary>
public static class ReplCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        var host = "127.0.0.1";
        var port = ProtocolConstants.DefaultTcpPort;
        if (args.Length > 0 && !EvalCommand.TryParseEndpoint(args[0], out host, out port, out var error))
        {
            Console.Error.WriteLine(error);
            return 2;
        }

        using var client = new FevalClient();
        try
        {
            await client.ConnectAsync(host, port);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"cannot connect to {host}:{port}: {ex.Message}");
            return 1;
        }

        var hello = client.ServerHello;
        Console.WriteLine($"connected to {hello.App} on {hello.Device} ({hello.Platform}, Unity {hello.UnityVersion})");
        Console.WriteLine("type C# expressions; :quit to exit");

        while (true)
        {
            Console.Write("feval> ");
            var line = Console.ReadLine();
            if (line == null || line.Trim() is ":quit" or ":q" or "exit")
                return 0;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            try
            {
                var result = await client.EvaluateAsync(line, timeoutMs: 30000);
                if (result.Ok)
                    Console.WriteLine(result.HasReturn ? result.Result : "(no return value)");
                else
                    Console.Error.WriteLine($"error [{result.Error?.Kind}]: {result.Error?.Message}");
            }
            catch (TimeoutException ex)
            {
                Console.Error.WriteLine($"error [Timeout]: {ex.Message}");
            }
            catch (IOException ex)
            {
                Console.Error.WriteLine($"connection lost: {ex.Message}");
                return 1;
            }
        }
    }
}
