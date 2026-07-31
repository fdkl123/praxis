# Marketing assets

Source graphics for the store listing and social channels. The **SVG** files are the master
(crisp at any size, easy to edit — change a color or line once here); ready-to-upload **PNG**
renders are in [`png/`](png/) and regenerate from the SVGs with one command.

## Assets

### Brand / listing

| File | Size | Use |
|---|---|---|
| [`icon.svg`](icon.svg) | 160×160 | Asset Store **icon** |
| [`card.svg`](card.svg) | 420×280 | Asset Store **card** (search/browse thumbnail) |
| [`cover.svg`](cover.svg) | 1600×900 | Asset Store **cover / key image**, hero banner, docs header |
| [`social.svg`](social.svg) | 1280×640 | GitHub social preview, X/LinkedIn/Discord share card |

### Screenshots (one per angle, for the listing gallery)

| File | Size | Angle |
|---|---|---|
| [`screenshot-editor.svg`](screenshot-editor.svg) | 1600×1000 | **Editor / PC** — Praxis Console docked in Unity: snapshot → read → mutate live, no recompile |
| [`screenshot-cli.svg`](screenshot-cli.svg) | 1600×1000 | **CLI + AI** — `discover → eval → repl → observe` in a terminal, and MCP driving from an agent |
| [`screenshot-mobile.svg`](screenshot-mobile.svg) | 1600×1000 | **Mobile / on-device** — in-game console overlay on a real IL2CPP build, three-finger open |
| [`comparison.svg`](comparison.svg) | 1600×1000 | **Positioning matrix** — Praxis vs command consoles / REPLs / hot reload / inspectors / Editor-MCP (pairs with [`../landscape.md`](../landscape.md)) |

All illustrative content uses generic mock objects only (`Enemy`, `Player`, `GameManager`,
`Rigidbody`, `Time`, fake IPs) — no proprietary code, data, or project names.

All four share one visual system: deep `#0A0E14` canvas, subtle grid, teal→cyan→violet brand
gradient (`#2DD4BF → #38BDF8 → #A78BFA`), a live terminal panel, and the four-surfaces story
(console · CLI · Editor · MCP-for-AI). Edit the gradient stops or `Praxis` wordmark in any file
and the rest stay consistent.

## Regenerate the PNGs

The PNGs in `png/` are produced by [`../../Tools/svg2png.mjs`](../../Tools/svg2png.mjs), which
uses `@resvg/resvg-js` (prebuilt native, no system Cairo; loads OS fonts so `Segoe UI` /
`Consolas` resolve). After editing any SVG:

```bash
cd Tools && npm install     # first time only (installs @resvg/resvg-js)
node Tools/svg2png.mjs       # from the repo root — re-renders every SVG at native size
```

Output sizes match each SVG's `width`/`height`; the icon also gets an exact `icon-160.png`.
No Node? Any of these also work: `inkscape in.svg --export-filename=out.png`,
`rsvg-convert in.svg -o out.png`, or open the SVG in a browser and screenshot.

## Notes

- **Fonts** are referenced, not embedded (`Segoe UI` for display, `Cascadia Code`/`Consolas`
  for the terminal). Export on a machine that has them — Windows does — or substitute a bundled
  font in the SVG before exporting on other platforms.
- The Asset Store also wants **screenshots** (≥1200px wide): capture the real product — the
  in-game console overlay, the Editor window, a `praxis repl` session, and an AI agent driving
  the game through MCP. Those show, rather than tell, and convert best.
- Copy that pairs with these images lives in [`../asset-store-listing.md`](../asset-store-listing.md).
