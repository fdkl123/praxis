# Support

Thanks for using **Praxis — AI Execution Engine for Unity**.

## Getting help

- **Documentation**: start with [`Docs/`](Docs/README.md) — language reference, integration guide, protocol, CLI/MCP.
- **Issues / bugs**: open a GitHub issue using the templates (bug report / feature request).
- **Email**: `support@<your-domain>` *(replace before publishing)*
- **Asset Store**: use the product's "Ask a question" / review reply channel.

## Before filing a bug

Please include:

1. Unity version, target platform (Editor / Windows / Android IL2CPP / …), and scripting backend (Mono / IL2CPP).
2. Praxis version (see `CHANGELOG.md` / `package.json`).
3. The exact expression you evaluated and the full error text (Praxis errors include an error code and `(line, col)`).
4. Whether it reproduces in the Editor, in a development build, and/or on device.

## Common issues

- **"Praxis service refused to start"** — it only runs in the Editor / development builds by default. See the security section of the integration guide.
- **"member … was stripped" on IL2CPP** — add the type/assembly to a `link.xml` or `[Preserve]`. See the integration guide's deployment checklist.
- **The in-game console shows no text on device** — ensure you're on the current version (the console uses Unity's built-in font; no TMP Essentials import required).

## Compatibility

- Unity 2022.3 LTS and newer (code targets netstandard2.1; also builds on Unity 6).
- Mono and IL2CPP; HybridCLR compatible.
