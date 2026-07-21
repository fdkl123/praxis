# Praxis CLI & MCP Reference

`praxis` is a net9.0 dotnet global tool (package `Praxis.Cli`) with the MCP server built in as `praxis mcp` — a single binary providing both a command line and AI-agent access. Pure stdio; never spawns a window.

## Install

```bash
cd Tools/Praxis.Cli/src/Praxis.Cli
dotnet pack -c Release
dotnet tool install --global Praxis.Cli --add-source ./nupkg
# during development you can also run bin/Debug/net9.0/praxis.exe directly
```

## CLI commands

```
praxis eval <host:port> -e "expr" [-e ...] [--json] [--timeout ms] [--token X]
praxis eval <host:port> -f script.txt        # one expr per line; # comments; BOM tolerated
praxis eval <host:port> -                     # read from stdin
praxis repl [<host:port>]                     # interactive, default 127.0.0.1:9977
praxis discover [--json] [--timeout ms] [--scan CIDR]
praxis mcp [--default-endpoint host:port]
```

- `eval` without `--json`: one result line per expression to stdout, errors to stderr, **exit code = number of failed expressions** (0 = all succeeded).
- `--json`: stdout emits exactly one structured object `{ok, endpoint, server, results:[{expr, ok, hasReturn, result, resultType, elapsedMs, error}]}`.
- Sets `Console.OutputEncoding = UTF8` on startup.

### Examples

```bash
praxis discover                                    # find Unity instances on the LAN
praxis eval 127.0.0.1:9977 -e "UnityEngine.Time.frameCount"
praxis eval 192.168.1.5:9977 -e "using System.Linq" \
  -e "UnityEngine.Object.FindObjectsOfType<Enemy>().Count(e => e.hp < 10)" --json
```

## MCP server

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

Hand-rolled JSON-RPC over stdio (no third-party SDK), supporting `initialize` / `tools/list` / `tools/call` / `ping`. Connections are cached per endpoint with keep-alive and transparent reconnect; every tool has a hard timeout and returns structured `isError`.

### Tools

| Tool | Parameters | Returns |
|---|---|---|
| `praxis_eval` | `expressions: string[]`, `endpoint?`, `timeout_ms?` | per-expression `{expr, ok, hasReturn, result, resultType, elapsedMs, error}` |
| `praxis_discover` | `timeout_ms?` | device list `{endpoint, device, app, platform}` |
| `praxis_context_info` | `endpoint?` | app / device / Unity version / platform / protocol version |
| `praxis_workspace_snapshot` | `endpoint?`, `max_objects?` | one call: frame/time/scenes/root hierarchy/variables/memory |
| `praxis_observe` | `expression`, `interval_ms?`, `duration_ms?`, `endpoint?` | time series `samples[]{seq, ok, result, elapsedMs}` |

### Typical AI agent workflow

1. `praxis_discover` → find the device
2. `praxis_workspace_snapshot` → grasp the scene/hierarchy/variables in one look
3. `praxis_eval` → inspect / mutate:
   ```csharp
   using System.Linq
   var enemies = UnityEngine.Object.FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList();
   foreach (var e in enemies) { e.hp = 100; }
   ```
4. `praxis_observe "player.hp" interval_ms=200 duration_ms=3000` → watch a value change over time
