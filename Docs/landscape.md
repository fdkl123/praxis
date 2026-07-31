# Landscape — Praxis vs other Unity rapid-development tools

Where Praxis sits among the tools Unity developers reach for to iterate and debug faster.
Several categories overlap with parts of what Praxis does, but none covers the same combination.
Each section names representative tools and the trade-off that distinguishes Praxis.

> Availability and names change — verify current versions on the Asset Store / GitHub before
> choosing. This is a positioning map, not an endorsement or a benchmark.

## The one-line summary

| Category | Representative tools | What they miss vs Praxis |
|---|---|---|
| Runtime C# REPL | uREPL, UnityExplorer console, Roslyn REPLs | Mono/Roslyn compiler → **breaks under IL2CPP on device** |
| In-game command console | Quantum Console, SRDebugger, IngameDebugConsole | Register commands — **not arbitrary C#** |
| Hot reload / fast iteration | Hot Reload, Fast Script Reload, HybridCLR/ILRuntime | Change **source code**, not interactive evaluation |
| Runtime inspection | Runtime Inspector & Hierarchy, Odin, SRDebugger | Inspect/edit fields — **no expression/statement eval** |
| AI / MCP | community "Unity MCP", Unity Muse | Drive the **Editor**, not the running player / device |

Praxis = arbitrary real C# (differentially verified) + IL2CPP/HybridCLR-safe on device + four
surfaces (console, CLI, Editor, MCP) + a runtime MCP built for AI agents. That specific overlap
has no off-the-shelf equivalent today.

## 1. Runtime C# / REPL — closest in spirit

- **uREPL** (open source) — an in-Unity C# REPL.
- **UnityExplorer** (open source, popular for modding) — runtime object browser + reflection
  inspector + a C# console.
- **Roslyn-based REPLs / SharpREPL** — Editor-side C# scripting via Roslyn.

**Trade-off:** these compile C# with `Mono.CSharp` or Roslyn. Both rely on runtime code
generation, so they **do not work under IL2CPP** (AOT, no JIT) — i.e. not on shipped
iOS/Android/console builds. Praxis is a **reflection interpreter** (no Roslyn, no codegen, no
JIT), so the same C# runs in the Editor *and* on an IL2CPP device build.

## 2. In-game command consoles

- **Quantum Console** (Asset Store) — command console, method invocation, argument completion.
- **SRDebugger** (Asset Store) — debug panel + console + runtime option toggles.
- **IngameDebugConsole** / **Runtime Inspector & Hierarchy** (yasirkula, free/open source).
- **Lunar Console** — mobile-focused logging + commands.

**Trade-off:** these execute **pre-registered commands**, not arbitrary code. You can't type
`FindObjectsOfType<Enemy>().Where(e => e.hp <= 0).ToList()` and get a live result the way you
can in Praxis. They pair well with Praxis (commands for the common cases, Praxis for the
open-ended ones); Praxis also has its own command registry for that.

## 3. Hot reload / fast iteration

- **Hot Reload for Unity** (Asset Store) / **Fast Script Reload** (open source) — edit method
  bodies during Play Mode and have them apply without a full recompile.
- **HybridCLR / ILRuntime / Puerts / xLua** — hot-update solutions that load new
  assemblies/scripts at runtime.
- Unity's **Configurable Enter Play Mode** (disable Domain Reload) — faster Play Mode entry.

**Trade-off:** these make *persistent source changes* land faster. Praxis is *interactive
evaluation* — inspect and change live state, test a hypothesis, drive the game — without editing
source at all. They're complementary. In particular **Praxis and HybridCLR are a pair**:
HybridCLR hot-loads new logic/types; Praxis then drives, inspects, and verifies it at runtime
(and stays visible to Praxis via the AssemblyLoad hook).

## 4. Runtime inspection / Inspector power tools

- **Odin Inspector & Serializer** (Asset Store) — Editor Inspector/serialization enhancement.
- **Runtime Inspector & Hierarchy** (yasirkula) — visual field editing at runtime.
- Built-in **Profiler / Frame Debugger / Memory Profiler** (remote to a device).

**Trade-off:** these show and tweak *fields and hierarchy*. Praxis adds the ability to *compute*
— run LINQ, call methods, batch-mutate, evaluate any expression — and to do it from a terminal
or an AI agent, not only a UI panel.

## 5. AI / MCP — the emerging overlap

- Community **"Unity MCP"** servers — expose the **Unity Editor** to an LLM (create assets,
  edit scenes, generate scripts).
- **Unity Muse** — Unity's first-party AI features.

**Trade-off:** these mostly drive the **Editor** and author content. Praxis's MCP drives the
**running build / device** — the agent evaluates against live state, observes values over time,
and self-corrects from positioned runtime errors. Different point in the workflow (runtime
debugging vs authoring).

## Why the niche is distinct

Stack the categories and each still misses one essential piece:

- command console → **not arbitrary C#**
- Mono/Roslyn REPL → **dies under IL2CPP on device**
- hot reload → **changes source, not interactive eval**
- runtime inspector → **no expression/statement evaluation**
- Editor MCP → **not the runtime / not the device**

Praxis is the combination: **arbitrary, differentially-verified C# · IL2CPP & HybridCLR-safe on
device · one runtime behind four surfaces · a runtime MCP for AI agents.**

## When to use something else

Honest guidance — Praxis isn't the lightest choice for every job:

- You only need a few named debug commands → an in-game **command console** is lighter.
- You want persistent code edits to apply instantly → a **hot reload** tool.
- You're generating assets/scenes/scripts in the Editor with AI → an **Editor MCP** / Muse.
- You need Editor Inspector superpowers → **Odin**.

Praxis is the right tool when you need to *run real C# against a live, possibly on-device build*
— by hand, from a script/CLI, or via an AI agent.
