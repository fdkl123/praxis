# Praxis — agent playbook for driving a running Unity game

> **Tool-agnostic canonical guide.** The per-tool entry points (Claude Code skill,
> Cursor rule, Codex/`AGENTS.md`, Trae rule) all point here. Edit this file; keep the
> short "essentials" blocks in the entry points in sync when the core loop changes.

Praxis lets you execute C# **inside a live Unity process**. Reach for it whenever the
question is about *what the game is doing right now*, not about source code on disk.
Prefer the MCP tools if available; otherwise use the `praxis` CLI (`praxis eval --json`,
`praxis discover`). Default endpoint `127.0.0.1:9977`; on a device use the discovered IP.

## 0. Connect first — don't spin

Before any eval, confirm you can reach a running instance:

1. `praxis_discover` (UDP broadcast). If it finds an endpoint, use it.
2. `praxis_context_info` to confirm app / device / platform / Unity version.

If discover returns **nothing** or connect is refused, **stop and surface the precondition
to the user** — do not retry blindly more than once. The cause is almost always one of:

- The game **isn't running** (not in Play Mode, or the built app is closed). Ask the user
  to enter Play Mode / launch the build.
- It's a **release build** — Praxis refuses to start outside development builds / the Editor.
  Ask for a development build (or `ForceEnable`).
- **Not on the same LAN**, or UDP is blocked. Ask for an explicit `host:port`, or use the
  CLI's `praxis discover --scan 192.168.x.0/24` TCP fallback.
- **Loopback-only bind** (the secure default): the service is only reachable from the same
  machine. From another host, tunnel it (`adb forward tcp:9977 tcp:9977` on Android) or ask
  the user to enable LAN access with a token.
- Wrong endpoint. Ask which IP/port the service logged on startup.

State which of these it likely is; don't loop on discover.

## 1. The debugging loop (orient → hypothesize → observe → verify → self-correct)

**Orient with a snapshot, don't guess.** Call `praxis_workspace_snapshot` first — one cheap
call gives you scenes, the root GameObject hierarchy, session variables, frame/time, and
memory. Read object names from it instead of guessing `GameObject.Find("...")` strings.

**Form a hypothesis** from the snapshot ("the 3 enemies are all at hp 0 but still active →
death handler isn't firing").

**Observe values that change over time** with `praxis_observe` (expression, interval_ms,
duration_ms) — e.g. `player.hp`, `transform.position`, `Time.frameCount`. Do **not** poll by
spamming `praxis_eval` in a loop; that's what observe is for.

**Verify and act** with `praxis_eval`. Read before you mutate. Inspect state, then, if the
task calls for it, change it or call methods. Batch with LINQ:

```csharp
using System.Linq
var weak = UnityEngine.Object.FindObjectsOfType<Enemy>().Where(e => e.hp <= 0).ToList(); weak.Count
foreach (var e in weak) { e.gameObject.SetActive(false); }
```

**Self-correct from the error, don't thrash.** Every Praxis error has a code and `(line,col)`:

- `FE0304` member not found — often a typo; the message includes a **did-you-mean**
  suggestion, use it. If the member clearly exists in source but is reported missing on an
  IL2CPP build, it was **stripped** — tell the user to add it to a `link.xml` / `[Preserve]`;
  don't keep retrying.
- `FE0301` unknown identifier — usually a missing `using`. Add `using Some.Namespace` (it
  persists for the session) or fully-qualify. The error lists the current usings.
- `FE0302` unknown type — fully-qualify (`UnityEngine.SceneManagement.SceneManager`) or add the using.
- `FE0403` invalid cast / `FE0402` null reference — inspect the actual runtime type first
  (`obj.GetType().FullName`) before casting; use `?.` to probe nullable chains.
- `FE0404` iteration limit — you wrote an unbounded loop; bound it.

## 2. Language quirks — save yourself the wasted turns

Praxis is an **interpreter**, following real C# semantics, with these boundaries:

- **`await` is not interpreted.** For a Task, use `.Result`, `.GetAwaiter().GetResult()`, or
  read `.Status` — never `await`.
- **You cannot declare new types/methods/classes.** Praxis modifies and *composes* existing
  code. To add genuinely new behavior/types at runtime, that's HybridCLR's job (hot-load a
  new assembly); Praxis then drives it. Don't try `class Foo {...}`. Unsupported constructs
  (`try/catch`, `switch`, `do/while`, `return`, `checked`, …) fail with a targeted error that
  names the workaround — read it rather than retrying variants.
- **`var x = expr;` is a declaration → returns "(no return value)".** To see a value, write
  the bare expression, or end with a value-producing statement. `var n = list.Count` shows
  nothing; `var n = list.Count; n` shows the count.
- **The session persists.** Variables, `using` directives, and `ans` (last result) carry
  across calls in the same session. Declare `using System.Linq` once. The in-game console and
  a remote connection share the same session (collaborative debugging).
- **Multi-statement submissions** use `;`; the result is the last value-producing statement.
- **These work (don't avoid them):** struct write-back (`transform.position.x = 5` really
  moves it), indexer assignment (`dict["k"] = v`, `arr[0] = v`), static members through an
  instance, generics `GetComponent<Rigidbody>()`, lambdas/LINQ, string interpolation, tuples,
  params methods (`string.Format("{0}{1}", a, b)`), nullable lifting.
- **Fully-qualify or `using`.** Bare `Time.frameCount` fails unless `UnityEngine` is imported;
  `UnityEngine.Time.frameCount` always works. `1.5` is a `double`.
- **Runs on the Unity main thread**, frame-budgeted. Keep evals quick; loops have an iteration
  cap. Mutations are **real and immediate** — the running game changes. For a game the user
  cares about, read/observe before mutating, and say what you changed.

## 3. Quick reference

| Goal | MCP tool | CLI |
|---|---|---|
| Find running instances | `praxis_discover` | `praxis discover [--scan CIDR]` |
| Confirm what's connected | `praxis_context_info` | (in `--json` server field) |
| Orient (scene/hierarchy/vars) | `praxis_workspace_snapshot` | — |
| Inspect / mutate / call | `praxis_eval` | `praxis eval <host:port> -e "…" --json` |
| Watch a value over time | `praxis_observe` | — |
| Interactive session | — | `praxis repl <host:port>` |

## 4. Typical session

1. `praxis_discover` → `192.168.1.5:9977` (Android, "MyGame")
2. `praxis_workspace_snapshot` → 3 `Enemy` objects, a `GameManager`, `player` in vars
3. hypothesis: enemies at hp≤0 aren't despawning
4. `praxis_eval`: `using System.Linq` then
   `UnityEngine.Object.FindObjectsOfType<Enemy>().Count(e => e.hp <= 0)` → `3`
5. `praxis_observe "UnityEngine.Object.FindObjectsOfType<Enemy>().Length" interval_ms=250 duration_ms=3000`
   → stays 3 (confirms they never despawn)
6. report the finding; if asked to fix live, mutate or call the despawn path via `praxis_eval`

## Connecting the tools

Register the MCP server once so the `praxis_*` tools exist:

```bash
claude mcp add praxis -- praxis mcp --default-endpoint 127.0.0.1:9977   # Claude Code
```

Other agents that speak MCP (Cursor, Codex, Trae, …) point their MCP config at the same
command: `praxis mcp --default-endpoint 127.0.0.1:9977` (stdio). If a tool has no MCP support,
use the `praxis` CLI directly — every MCP tool has a CLI equivalent in the table above.
