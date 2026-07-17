namespace Ecs.Feval.Cli;

/// <summary>`feval2 mcp` — M0 stub; the MCP stdio server arrives with milestone M4.</summary>
public static class McpCommand
{
    public static Task<int> RunAsync(string[] args)
    {
        Console.Error.WriteLine("mcp: not implemented yet (arrives with milestone M4).");
        return Task.FromResult(1);
    }
}
