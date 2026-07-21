# Asset Store Listing (draft copy)

Draft marketing copy and submission checklist. Not shipped in the package.

## Title

**Praxis — AI Execution Engine for Unity**

## Short description (≤ 200 chars)

Run C# live inside your running game — from an in-game console, your terminal, the Editor, or an AI agent (MCP). Expressions, statements, LINQ, lambdas. IL2CPP & HybridCLR ready.

## Long description

Praxis embeds a C# runtime in your Unity game. It's a self-built, reflection-based interpreter (no Roslyn, no codegen — safe on IL2CPP) that evaluates C# expressions and statements against your live game state.

**Four ways in, one runtime:**
- **In-game console** — a code-built uGUI terminal (zero asset dependencies), opened by a button, key, or three-finger hold. Works on device.
- **CLI + TCP** — `praxis eval / repl / discover` from your terminal, with LAN auto-discovery.
- **Editor window** — evaluate locally (no Play Mode needed) or connect to a device.
- **MCP server** — let AI coding agents (Claude Code and others) execute, inspect, and observe your running game programmatically.

**Real C#, not a toy DSL:** expressions, `if`/`for`/`foreach`/`while`, generics, lambdas, LINQ, string interpolation, tuples, full reflection. Session variables persist across calls.

**Built for AI-assisted debugging:** a one-call workspace snapshot (scenes, hierarchy, variables, memory) and value-over-time observation give an agent the context it needs; a shared session lets a human and an agent debug the same live game together.

**Safe by default:** refuses to run outside development builds / the Editor, ships a define that strips it entirely from release builds, and is LAN-only.

## Feature bullets

- Interpreter for C# expressions + statements + control flow (IL2CPP / HybridCLR compatible)
- In-game console, CLI, Editor window, and MCP server
- LINQ, lambdas, generics, struct write-back, indexer assignment, tuples
- LAN discovery, framed protocol, optional token auth
- Positioned errors with codes and did-you-mean suggestions
- 269 automated tests; verified on Android/IL2CPP

## Submission checklist

- [ ] Replace `LICENSE` publisher/year; confirm distribution model (Asset Store EULA vs OSS)
- [ ] Set publisher name in `LICENSE`, `SUPPORT.md` email, `package.json` author
- [ ] Confirm you have the right to publish (ownership/employer clearance)
- [ ] Package the UPM folder (`Packages/com.praxis.runtime`) as the asset; ship the CLI/MCP via GitHub Release, not the Asset Store
- [ ] Provide the demo scene (`Assets/Scenes/Demo.unity`) and screenshots/video
- [ ] Verify a clean import into an empty 2022.3 project (Newtonsoft dependency resolves)
- [ ] Verify `PRAXIS_DISABLE` strips the package from a release build
- [ ] Choose a unique reverse-DNS package id / publisher prefix (currently placeholder `com.praxis.runtime`)
