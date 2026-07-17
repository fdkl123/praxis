namespace Ecs.Feval.Cli;

/// <summary>`feval2 discover` — M0 stub; UDP discovery arrives with milestone M2.</summary>
public static class DiscoverCommand
{
    public static Task<int> RunAsync(string[] args)
    {
        Console.Error.WriteLine("discover: not implemented yet (arrives with milestone M2).");
        return Task.FromResult(1);
    }
}
