# Praxis Documentation

| Document | Contents |
|---|---|
| [language-reference.md](language-reference.md) | Supported C# syntax, semantics, error model |
| [architecture.md](architecture.md) | Layered design, assembly boundaries, execution pipeline, contexts, IL2CPP |
| [protocol.md](protocol.md) | Wire protocol v2: framing, handshake, messages, discovery, auth, observe |
| [cli-and-mcp.md](cli-and-mcp.md) | The `praxis` CLI and the MCP server tools + AI agent workflow |
| [integration-guide.md](integration-guide.md) | Adding Praxis to a Unity project + IL2CPP/Android deployment checklist |
| [agent-praxis-guide.md](agent-praxis-guide.md) | Playbook for driving a running game from an AI agent |
| [landscape.md](landscape.md) | How Praxis compares to other Unity rapid-dev / debug tools |

Top-level [README](../README.md) is the quick start; [CHANGELOG](../CHANGELOG.md) tracks releases.

## What Praxis is

An embedded C# runtime for Unity: a reflection-based interpreter that evaluates C# expressions and statements against your live game. Four entry points (in-game console, CLI + TCP, Editor window, MCP server), built for daily debugging, runtime automation, and as an execution backend for AI coding agents.
