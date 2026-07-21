using Praxis.Transport.Discovery;
using Praxis.Transport.Protocol;
using Praxis.Transport.Tcp;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Praxis.Cli;

/// <summary>
/// `praxis mcp [--default-endpoint host:port]` — an MCP (Model Context Protocol) stdio
/// server exposing the Unity embedded runtime to AI agents. Hand-rolled JSON-RPC over
/// newline-delimited stdio: no console windows, structured errors, hard timeouts — the
/// three pain points of the legacy PowerShell-wrapper workflow, eliminated by design.
///
/// Register with: claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
/// </summary>
public static class McpCommand
{
    private const string ProtocolVersion = "2024-11-05";

    private static string s_defaultEndpoint = "127.0.0.1:" + ProtocolConstants.DefaultTcpPort;
    private static readonly Dictionary<string, PraxisClient> s_clients = new();

    public static async Task<int> RunAsync(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--default-endpoint" && i + 1 < args.Length)
                s_defaultEndpoint = args[++i];
        }

        string line;
        while ((line = await Console.In.ReadLineAsync()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            JObject request;
            try
            {
                request = JObject.Parse(line);
            }
            catch (JsonException)
            {
                continue; // not JSON — ignore per stdio transport rules
            }

            var response = await HandleAsync(request);
            if (response != null)
                Console.WriteLine(response.ToString(Formatting.None));
        }

        foreach (var client in s_clients.Values)
            client.Dispose();
        return 0;
    }

    private static async Task<JObject> HandleAsync(JObject request)
    {
        var method = request.Value<string>("method");
        var id = request["id"];

        // notifications (no id) never get responses
        if (id == null)
            return null;

        try
        {
            var result = method switch
            {
                "initialize" => Initialize(),
                "ping" => new JObject(),
                "tools/list" => ToolsList(),
                "tools/call" => await ToolsCallAsync((JObject)request["params"]),
                _ => throw new McpMethodError(-32601, $"method '{method}' not found"),
            };
            return new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["result"] = result,
            };
        }
        catch (McpMethodError ex)
        {
            return new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["error"] = new JObject { ["code"] = ex.Code, ["message"] = ex.Message },
            };
        }
        catch (Exception ex)
        {
            return new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["error"] = new JObject { ["code"] = -32603, ["message"] = $"{ex.GetType().Name}: {ex.Message}" },
            };
        }
    }

    private sealed class McpMethodError : Exception
    {
        public int Code { get; }
        public McpMethodError(int code, string message) : base(message) => Code = code;
    }

    // ---------------------------------------------------------------- handshake & tool list

    private static JObject Initialize() => new()
    {
        ["protocolVersion"] = ProtocolVersion,
        ["capabilities"] = new JObject { ["tools"] = new JObject() },
        ["serverInfo"] = new JObject
        {
            ["name"] = "praxis",
            ["version"] = "0.1.0",
        },
        ["instructions"] =
            "Evaluate C# in a running Unity process (expressions, statements, control flow, LINQ; " +
            "variables persist across calls). Use praxis_discover to find devices, praxis_eval to run code. " +
            $"Default endpoint: {s_defaultEndpoint}.",
    };

    private static JObject ToolsList() => new()
    {
        ["tools"] = new JArray
        {
            Tool("praxis_eval",
                "Evaluate C# expressions/statements inside the running Unity process. Each string is one " +
                "submission (may contain multiple ';'-separated statements, control flow, LINQ, lambdas). " +
                "Session variables persist across calls.",
                new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["expressions"] = new JObject
                        {
                            ["type"] = "array",
                            ["items"] = new JObject { ["type"] = "string" },
                            ["description"] = "C# submissions to evaluate in order",
                        },
                        ["endpoint"] = new JObject
                        {
                            ["type"] = "string",
                            ["description"] = "host:port of the Unity praxis service (default: the --default-endpoint)",
                        },
                        ["timeout_ms"] = new JObject { ["type"] = "integer", ["description"] = "per-expression timeout, default 15000" },
                    },
                    ["required"] = new JArray("expressions"),
                }),
            Tool("praxis_discover",
                "Discover running praxis endpoints on the LAN via UDP broadcast (Unity Editors and devices).",
                new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["timeout_ms"] = new JObject { ["type"] = "integer", ["description"] = "listen window, default 2000" },
                    },
                }),
            Tool("praxis_context_info",
                "Server info for an endpoint: app, device, Unity version, platform, protocol version.",
                new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["endpoint"] = new JObject { ["type"] = "string", ["description"] = "host:port (default: the --default-endpoint)" },
                    },
                }),
            Tool("praxis_workspace_snapshot",
                "One-shot snapshot of the running Unity workspace: active/loaded scenes, root " +
                "GameObject hierarchy, session variables, frame/time, and memory. Use this first " +
                "to orient before drilling in with praxis_eval.",
                new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["endpoint"] = new JObject { ["type"] = "string", ["description"] = "host:port (default: the --default-endpoint)" },
                        ["max_objects"] = new JObject { ["type"] = "integer", ["description"] = "cap on listed root objects, default 200" },
                    },
                }),
            Tool("praxis_observe",
                "Observe an expression over time: re-evaluates it every interval_ms for duration_ms " +
                "and returns the time series of samples. Use to watch a value change (e.g. a health " +
                "bar, position, FPS) while the game runs.",
                new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["expression"] = new JObject { ["type"] = "string", ["description"] = "C# expression to sample repeatedly" },
                        ["interval_ms"] = new JObject { ["type"] = "integer", ["description"] = "sample interval, default 250" },
                        ["duration_ms"] = new JObject { ["type"] = "integer", ["description"] = "total observation window, default 5000" },
                        ["endpoint"] = new JObject { ["type"] = "string", ["description"] = "host:port (default: the --default-endpoint)" },
                    },
                    ["required"] = new JArray("expression"),
                }),
        },
    };

    private static JObject Tool(string name, string description, JObject schema) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = schema,
    };

    // ---------------------------------------------------------------- tool dispatch

    private static async Task<JObject> ToolsCallAsync(JObject parameters)
    {
        var name = parameters?.Value<string>("name");
        var arguments = parameters?["arguments"] as JObject ?? new JObject();

        return name switch
        {
            "praxis_eval" => await EvalToolAsync(arguments),
            "praxis_discover" => await DiscoverToolAsync(arguments),
            "praxis_context_info" => await ContextInfoToolAsync(arguments),
            "praxis_workspace_snapshot" => await WorkspaceSnapshotToolAsync(arguments),
            "praxis_observe" => await ObserveToolAsync(arguments),
            _ => throw new McpMethodError(-32602, $"unknown tool '{name}'"),
        };
    }

    private static async Task<JObject> ObserveToolAsync(JObject arguments)
    {
        var expression = arguments.Value<string>("expression");
        if (string.IsNullOrWhiteSpace(expression))
            return ToolError("expression is required");

        var endpoint = arguments.Value<string>("endpoint") ?? s_defaultEndpoint;
        var intervalMs = arguments.Value<int?>("interval_ms") ?? 250;
        var durationMs = arguments.Value<int?>("duration_ms") ?? 5000;

        PraxisClient client;
        try
        {
            client = await GetClientAsync(endpoint);
        }
        catch (Exception ex)
        {
            return ToolError($"cannot connect to {endpoint}: {ex.Message}");
        }

        var samples = await client.WatchAsync(expression, intervalMs, durationMs);
        var series = new JArray(samples
            .Where(s => !(s.Final && s.Result == null && s.Ok)) // drop the pure end-marker
            .Select(s => new JObject
            {
                ["seq"] = s.Seq,
                ["ok"] = s.Ok,
                ["result"] = s.Result,
                ["elapsedMs"] = s.ElapsedMs,
                ["error"] = s.Error?.Message,
            }));

        return ToolResult(new JObject
        {
            ["endpoint"] = endpoint,
            ["expression"] = expression,
            ["intervalMs"] = intervalMs,
            ["durationMs"] = durationMs,
            ["sampleCount"] = series.Count,
            ["samples"] = series,
        }, isError: false);
    }

    private static async Task<JObject> WorkspaceSnapshotToolAsync(JObject arguments)
    {
        var endpoint = arguments.Value<string>("endpoint") ?? s_defaultEndpoint;
        var maxObjects = arguments.Value<int?>("max_objects") ?? 200;

        PraxisClient client;
        try
        {
            client = await GetClientAsync(endpoint);
        }
        catch (Exception ex)
        {
            return ToolError($"cannot connect to {endpoint}: {ex.Message}");
        }

        // composed from existing eval — no special server support needed. Each probe is
        // independent so a stripped/unavailable API degrades to an error field, not a failure.
        var probes = new (string Key, string Expr)[]
        {
            ("frame", "UnityEngine.Time.frameCount"),
            ("realtime", "UnityEngine.Time.realtimeSinceStartup"),
            ("timeScale", "UnityEngine.Time.timeScale"),
            ("activeScene", "UnityEngine.SceneManagement.SceneManager.GetActiveScene().name"),
            ("sceneCount", "UnityEngine.SceneManagement.SceneManager.sceneCount"),
            ("totalMemoryMB", "UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576"),
            ("_usings", "using System.Linq"),
            ("rootObjects",
                "System.Linq.Enumerable.ToList(System.Linq.Enumerable.Take(" +
                "System.Linq.Enumerable.Select(UnityEngine.Object.FindObjectsOfType<UnityEngine.GameObject>()," +
                $" g => g.name), {maxObjects}))"),
            ("variables", "vars"),
            ("usings", "usings"),
        };

        var snapshot = new JObject { ["endpoint"] = endpoint };
        foreach (var (key, expr) in probes)
        {
            if (key.StartsWith("_")) // setup expression, result not recorded
            {
                await SafeEval(client, expr);
                continue;
            }
            var (ok, value, error) = await SafeEval(client, expr);
            snapshot[key] = ok ? value : $"<unavailable: {error}>";
        }

        return ToolResult(snapshot, isError: false);
    }

    private static async Task<(bool Ok, string Value, string Error)> SafeEval(PraxisClient client, string expr)
    {
        try
        {
            var r = await client.EvaluateAsync(expr, 8000);
            return r.Ok ? (true, r.Result, null) : (false, null, r.Error?.Message);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }

    private static async Task<JObject> EvalToolAsync(JObject arguments)
    {
        var expressions = arguments["expressions"]?.ToObject<List<string>>();
        if (expressions == null || expressions.Count == 0)
            return ToolError("no expressions given");

        var endpoint = arguments.Value<string>("endpoint") ?? s_defaultEndpoint;
        var timeoutMs = arguments.Value<int?>("timeout_ms") ?? 15000;

        PraxisClient client;
        try
        {
            client = await GetClientAsync(endpoint);
        }
        catch (Exception ex)
        {
            return ToolError($"cannot connect to {endpoint}: {ex.Message} — is Unity running with PraxisService.Start()? Try praxis_discover.");
        }

        var results = new JArray();
        var anyFailed = false;
        foreach (var expression in expressions)
        {
            try
            {
                var result = await client.EvaluateAsync(expression, timeoutMs);
                anyFailed |= !result.Ok;
                results.Add(new JObject
                {
                    ["expr"] = expression,
                    ["ok"] = result.Ok,
                    ["hasReturn"] = result.HasReturn,
                    ["result"] = result.Result,
                    ["resultType"] = result.ResultType,
                    ["elapsedMs"] = result.ElapsedMs,
                    ["error"] = result.Error == null
                        ? null
                        : new JObject
                        {
                            ["kind"] = result.Error.Kind,
                            ["message"] = result.Error.Message,
                            ["position"] = result.Error.Position,
                        },
                });
            }
            catch (Exception ex)
            {
                anyFailed = true;
                s_clients.Remove(endpoint); // stale connection — reconnect next call
                results.Add(new JObject
                {
                    ["expr"] = expression,
                    ["ok"] = false,
                    ["error"] = new JObject { ["kind"] = "Transport", ["message"] = ex.Message },
                });
            }
        }

        return ToolResult(new JObject
        {
            ["ok"] = !anyFailed,
            ["endpoint"] = endpoint,
            ["results"] = results,
        }, isError: false);
    }

    private static async Task<JObject> DiscoverToolAsync(JObject arguments)
    {
        var timeoutMs = arguments.Value<int?>("timeout_ms") ?? 2000;
        var found = await PraxisDiscovery.DiscoverAsync(timeoutMs);
        return ToolResult(new JObject
        {
            ["devices"] = new JArray(found.Select(a => new JObject
            {
                ["endpoint"] = $"{a.Ip}:{a.Port}",
                ["device"] = a.Device,
                ["app"] = a.App,
                ["platform"] = a.Platform,
            })),
            ["hint"] = found.Count == 0
                ? "nothing found — UDP may be blocked; enter the endpoint manually or run `praxis discover --scan CIDR`"
                : null,
        }, isError: false);
    }

    private static async Task<JObject> ContextInfoToolAsync(JObject arguments)
    {
        var endpoint = arguments.Value<string>("endpoint") ?? s_defaultEndpoint;
        PraxisClient client;
        try
        {
            client = await GetClientAsync(endpoint);
        }
        catch (Exception ex)
        {
            return ToolError($"cannot connect to {endpoint}: {ex.Message}");
        }

        var hello = client.ServerHello;
        return ToolResult(new JObject
        {
            ["endpoint"] = endpoint,
            ["app"] = hello.App,
            ["appVersion"] = hello.AppVersion,
            ["device"] = hello.Device,
            ["unity"] = hello.UnityVersion,
            ["platform"] = hello.Platform,
            ["pid"] = hello.Pid,
            ["protocolVersion"] = hello.Version,
            ["tokenRequired"] = hello.TokenRequired,
        }, isError: false);
    }

    // ---------------------------------------------------------------- helpers

    private static async Task<PraxisClient> GetClientAsync(string endpoint)
    {
        if (s_clients.TryGetValue(endpoint, out var cached))
        {
            if (cached.IsConnected && await cached.PingAsync(2000))
                return cached;
            cached.Dispose();
            s_clients.Remove(endpoint);
        }

        if (!EvalCommand.TryParseEndpoint(endpoint, out var host, out var port, out var error))
            throw new ArgumentException(error);

        var client = new PraxisClient();
        await client.ConnectAsync(host, port);
        s_clients[endpoint] = client;
        return client;
    }

    private static JObject ToolResult(JObject payload, bool isError) => new()
    {
        ["content"] = new JArray
        {
            new JObject
            {
                ["type"] = "text",
                ["text"] = payload.ToString(Formatting.Indented),
            },
        },
        ["isError"] = isError,
    };

    private static JObject ToolError(string message) => ToolResult(new JObject
    {
        ["ok"] = false,
        ["error"] = message,
    }, isError: true);
}
