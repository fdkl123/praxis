# Project rules — Praxis (Unity Embedded C# Runtime)

## Debugging a running Unity game → use Praxis

When the task is about a **running** Unity game or app — "why is X happening in-game", "the
enemy won't die / nothing spawns", "check or change a value in the running build", "what's in
the scene right now", "watch this value while it runs", runtime / Play Mode / on-device
debugging — use **Praxis** to evaluate live C# *inside the running Unity process*, instead of
guessing from source on disk. (Do NOT use it for editing source files, compiling, or static
code reading.)

Prefer the MCP tools (`praxis_eval` / `praxis_discover` / `praxis_context_info` /
`praxis_workspace_snapshot` / `praxis_observe`); otherwise the `praxis` CLI (`praxis eval
--json`, `praxis discover`). Default endpoint `127.0.0.1:9977`.

**Full playbook:** `Docs/agent-praxis-guide.md`. Essentials:

1. **Connect first.** `praxis_discover` → `praxis_context_info`. If nothing / refused, **stop
   and tell the user the likely precondition** (game not running / release build / not same LAN /
   loopback-only / wrong endpoint) — don't loop.
2. **Orient** with `praxis_workspace_snapshot` (scenes, hierarchy, vars, frame, memory). Read
   object names from it; don't guess `GameObject.Find("...")` strings.
3. **Observe** values over time with `praxis_observe` — not an `eval` poll loop.
4. **Read before you mutate** with `praxis_eval`; batch with LINQ. Mutations are real and
   immediate — say what you changed.
5. **Self-correct from the positioned error** (`FE0301` missing using, `FE0304`
   member-not-found/stripped, `FE0402/0403` null/cast, `FE0404` loop cap) — don't thrash.

**Quirks:** no `await` (use `.Result` / `.GetAwaiter().GetResult()`); can't declare types
(that's HybridCLR's job); `var x = e;` returns nothing — write the bare expression; the session
persists (`using`s, vars, `ans`); fully-qualify or add a `using`. Runs on the Unity main
thread, frame-budgeted, iteration-capped.

To get the `praxis_*` tools, point Trae's MCP config at `praxis mcp --default-endpoint
127.0.0.1:9977` (stdio). No MCP? Use the `praxis` CLI — every tool has a CLI equivalent.
