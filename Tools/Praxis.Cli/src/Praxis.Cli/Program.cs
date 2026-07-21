using System.Text;

namespace Praxis.Cli;

/// <summary>Verb router: eval | repl | discover | mcp.</summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            PrintUsage();
            return 0;
        }

        var verb = args[0];
        var rest = args.Skip(1).ToArray();

        return verb switch
        {
            "eval" => await EvalCommand.RunAsync(rest),
            "repl" => await ReplCommand.RunAsync(rest),
            "discover" => await DiscoverCommand.RunAsync(rest),
            "mcp" => await McpCommand.RunAsync(rest),
            "--version" or "version" => PrintVersion(),
            _ => UnknownVerb(verb),
        };
    }

    private static int PrintVersion()
    {
        Console.WriteLine("praxis 0.1.0 (protocol v1)");
        return 0;
    }

    private static int UnknownVerb(string verb)
    {
        Console.Error.WriteLine($"Unknown command '{verb}'.");
        PrintUsage();
        return 2;
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            """
            praxis - Unity embedded C# runtime client

            Usage:
              praxis eval <host:port> -e "expr" [-e ...] [--json] [--timeout ms] [--token X]
              praxis eval <host:port> -f script.fx | -
              praxis repl [<host:port>]
              praxis discover [--json] [--timeout ms] [--scan CIDR]
              praxis mcp [--default-endpoint host:port]
            """);
    }
}
