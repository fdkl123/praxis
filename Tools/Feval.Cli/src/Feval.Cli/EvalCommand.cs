namespace Ecs.Feval.Cli;

/// <summary>`feval2 eval` — M0 stub; the framed TCP client arrives with the M1 slice.</summary>
public static class EvalCommand
{
    public static Task<int> RunAsync(string[] args)
    {
        Console.Error.WriteLine("eval: not implemented yet (arrives with milestone M1).");
        return Task.FromResult(1);
    }
}
