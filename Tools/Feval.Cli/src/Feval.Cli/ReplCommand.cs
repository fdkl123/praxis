namespace Ecs.Feval.Cli;

/// <summary>`feval2 repl` — M0 stub.</summary>
public static class ReplCommand
{
    public static Task<int> RunAsync(string[] args)
    {
        Console.Error.WriteLine("repl: not implemented yet (arrives with milestone M2).");
        return Task.FromResult(1);
    }
}
