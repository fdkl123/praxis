# Praxis MCP — let AI agents execute C# in your running Unity game

The MCP server is built into the CLI as `praxis mcp` (single binary — install once, get both the CLI and the MCP server). Pure stdio: no console windows, structured JSON results, hard timeouts.

## Install

```bash
cd Tools/Praxis.Cli/src/Praxis.Cli
dotnet pack -c Release
dotnet tool install --global Praxis.Cli --add-source ./nupkg
# or, during development: Tools/Praxis.Cli/src/Praxis.Cli/bin/Debug/net9.0/praxis.exe
```

## Register with Claude Code

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977
```

## Tools

| Tool | Parameters | Purpose |
|---|---|---|
| `praxis_eval` | `expressions: string[]`, `endpoint?`, `timeout_ms?` | Run C# in the live game (expressions/statements/control flow/LINQ/lambdas; variables persist) |
| `praxis_discover` | `timeout_ms?` | Find Unity Editors/devices on the LAN via UDP broadcast |
| `praxis_context_info` | `endpoint?` | App / device / Unity version / platform |
| `praxis_workspace_snapshot` | `endpoint?`, `max_objects?` | Scenes / root hierarchy / variables / memory in one call |
| `praxis_observe` | `expression`, `interval_ms?`, `duration_ms?`, `endpoint?` | Sample a value over time |

## Typical agent flow

1. `praxis_discover` → find a device (e.g. `192.168.1.5:9977`)
2. `praxis_context_info` → confirm app and version
3. `praxis_eval`:
   ```csharp
   using System.Linq
   var enemies = UnityEngine.Object.FindObjectsOfType<Enemy>().Where(e => e.hp < 10).ToList(); enemies.Count
   foreach (var e in enemies) { e.hp = 100; }
   ```
4. `praxis_observe "player.hp" interval_ms=200 duration_ms=3000` → confirm the change over time

## Why stdio + JSON matters

Older screen-scraping approaches drove a console-window process via OS APIs. Praxis's MCP is pure stdio and structured:

| Old pain point | Praxis |
|---|---|
| Popup console windows | Pure stdio, never creates a window |
| Unstructured output, parsed by screen-scraping | Every result is JSON (with error code + position) |
| No timeouts, hangs need manual intervention | Hard timeout per tool + structured isError |

## Security

Development-only. The service refuses to start outside development builds / the Editor unless explicitly forced; plaintext LAN protocol, no TLS — do not expose to untrusted networks.
