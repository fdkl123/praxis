// Rasterize the marketing SVGs to PNG with resvg-js (prebuilt native, no system deps;
// loads OS fonts so Segoe UI / Consolas resolve). Run: node Tools/svg2png.mjs
import { Resvg } from '@resvg/resvg-js'
import { readFileSync, writeFileSync, readdirSync, mkdirSync } from 'node:fs'
import { dirname, join, basename } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = dirname(dirname(fileURLToPath(import.meta.url)))
const srcDir = join(root, 'Docs', 'marketing')
const outDir = join(root, 'Docs', 'marketing', 'png')
mkdirSync(outDir, { recursive: true })

// icon also gets an exact 160px raster for the store icon slot
const extraSizes = { 'icon': [160] }

const svgs = readdirSync(srcDir).filter((f) => f.endsWith('.svg'))
for (const file of svgs) {
  const name = basename(file, '.svg')
  const svg = readFileSync(join(srcDir, file))

  const r = new Resvg(svg, { fitTo: { mode: 'original' }, font: { loadSystemFonts: true } })
  const png = r.render().asPng()
  writeFileSync(join(outDir, `${name}.png`), png)
  console.log(`${file}  ->  ${name}.png  (${r.width}x${r.height})`)

  for (const w of extraSizes[name] || []) {
    const rr = new Resvg(svg, { fitTo: { mode: 'width', value: w }, font: { loadSystemFonts: true } })
    const p = rr.render().asPng()
    writeFileSync(join(outDir, `${name}-${w}.png`), p)
    console.log(`${file}  ->  ${name}-${w}.png  (${rr.width}x${rr.height})`)
  }
}
console.log('done ->', outDir)
