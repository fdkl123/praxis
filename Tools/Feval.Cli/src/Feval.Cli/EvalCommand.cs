using System.Text;
using Ecs.Feval.Transport.Tcp;
using Newtonsoft.Json;

namespace Ecs.Feval.Cli;

/// <summary>
/// `feval2 eval <host:port> [-e expr]... [-f file | -] [--json] [--timeout ms]`
/// Pure stdio; --json emits exactly one structured object on stdout;
/// exit code = number of failed expressions.
/// </summary>
public static class EvalCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: feval2 eval <host:port> -e \"expr\" [-e ...] [-f file | -] [--json] [--timeout ms]");
            return 2;
        }

        if (!TryParseEndpoint(args[0], out var host, out var port, out var endpointError))
        {
            Console.Error.WriteLine(endpointError);
            return 2;
        }

        var expressions = new List<string>();
        var json = false;
        var timeoutMs = 10000;
        string token = null;

        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-e":
                    if (++i >= args.Length) return Missing("-e");
                    expressions.Add(args[i]);
                    break;
                case "--token":
                    if (++i >= args.Length) return Missing("--token");
                    token = args[i];
                    break;
                case "-f":
                    if (++i >= args.Length) return Missing("-f");
                    if (!File.Exists(args[i]))
                    {
                        Console.Error.WriteLine($"file not found: {args[i]}");
                        return 2;
                    }
                    expressions.AddRange(ReadScript(File.ReadAllText(args[i], Encoding.UTF8)));
                    break;
                case "-":
                    expressions.AddRange(ReadScript(await Console.In.ReadToEndAsync()));
                    break;
                case "--json":
                    json = true;
                    break;
                case "--timeout":
                    if (++i >= args.Length || !int.TryParse(args[i], out timeoutMs)) return Missing("--timeout");
                    break;
                default:
                    Console.Error.WriteLine($"unknown option '{args[i]}'");
                    return 2;
            }
        }

        if (expressions.Count == 0)
        {
            Console.Error.WriteLine("no expressions given — use -e, -f, or '-' for stdin");
            return 2;
        }

        return await ExecuteAsync(host, port, expressions, json, timeoutMs, token);
    }

    private static async Task<int> ExecuteAsync(string host, int port, List<string> expressions, bool json,
        int timeoutMs, string token)
    {
        using var client = new FevalClient();
        var results = new List<object>();
        var failed = 0;

        try
        {
            await client.ConnectAsync(host, port, token: token);
        }
        catch (Exception ex)
        {
            if (json)
            {
                Console.WriteLine(JsonConvert.SerializeObject(new
                {
                    ok = false,
                    endpoint = $"{host}:{port}",
                    error = ex.Message,
                }));
            }
            else
            {
                Console.Error.WriteLine($"cannot connect to {host}:{port}: {ex.Message}");
            }
            return expressions.Count;
        }

        foreach (var expression in expressions)
        {
            try
            {
                var result = await client.EvaluateAsync(expression, timeoutMs);
                if (!result.Ok)
                    failed++;

                if (json)
                {
                    results.Add(new
                    {
                        expr = expression,
                        ok = result.Ok,
                        hasReturn = result.HasReturn,
                        result = result.Result,
                        resultType = result.ResultType,
                        elapsedMs = result.ElapsedMs,
                        error = result.Error == null ? null : new
                        {
                            kind = result.Error.Kind,
                            message = result.Error.Message,
                            position = result.Error.Position,
                        },
                    });
                }
                else if (result.Ok)
                {
                    Console.WriteLine(result.HasReturn ? result.Result : "(no return value)");
                }
                else
                {
                    Console.Error.WriteLine($"error [{result.Error?.Kind}]: {result.Error?.Message}");
                }
            }
            catch (TimeoutException ex)
            {
                failed++;
                if (json)
                    results.Add(new { expr = expression, ok = false, error = new { kind = "Timeout", message = ex.Message } });
                else
                    Console.Error.WriteLine($"error [Timeout]: {ex.Message}");
            }
        }

        if (json)
        {
            Console.WriteLine(JsonConvert.SerializeObject(new
            {
                ok = failed == 0,
                endpoint = $"{host}:{port}",
                server = client.ServerHello == null ? null : new
                {
                    device = client.ServerHello.Device,
                    app = client.ServerHello.App,
                    unity = client.ServerHello.UnityVersion,
                    platform = client.ServerHello.Platform,
                },
                results,
            }));
        }
        return failed;
    }

    /// <summary>One expression per line; '#'-prefixed lines are comments; BOM tolerated.</summary>
    internal static IEnumerable<string> ReadScript(string content)
    {
        content = content.TrimStart('﻿');
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith("#"))
                continue;
            yield return line;
        }
    }

    internal static bool TryParseEndpoint(string text, out string host, out int port, out string error)
    {
        host = null;
        port = Ecs.Feval.Transport.Protocol.ProtocolConstants.DefaultTcpPort;
        error = null;

        var colon = text.LastIndexOf(':');
        if (colon < 0)
        {
            host = text;
            return true;
        }
        host = text.Substring(0, colon);
        if (host.Length == 0 || !int.TryParse(text.Substring(colon + 1), out port) || port <= 0 || port > 65535)
        {
            error = $"invalid endpoint '{text}' — expected host or host:port";
            return false;
        }
        return true;
    }

    private static int Missing(string option)
    {
        Console.Error.WriteLine($"option '{option}' requires a value");
        return 2;
    }
}
