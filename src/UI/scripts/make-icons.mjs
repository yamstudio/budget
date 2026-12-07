// Renders public/favicon.svg into the PNG and ICO icons in public/. Run from src/UI: node scripts/make-icons.mjs
import { chromium } from 'playwright'
import { readFileSync, writeFileSync } from 'node:fs'

const svg = readFileSync('public/favicon.svg', 'utf8')
// iOS and Android mask a home-screen icon themselves, so those are full-bleed squares. The mark already lies inside the middle
// 80% that a maskable icon is guaranteed to keep.
const fullBleed = svg.replace(/ rx="116"/, '')

const browser = await chromium.launch()
const page = await browser.newPage()
const render = async (source, size) => {
  await page.setViewportSize({ width: size, height: size })
  await page.setContent(
    `<style>html,body{margin:0;background:transparent}svg{display:block;width:${size}px;height:${size}px}</style>${source}`
  )
  return page.screenshot({ omitBackground: true, clip: { x: 0, y: 0, width: size, height: size } })
}

writeFileSync('public/logo192.png', await render(svg, 192))
writeFileSync('public/logo512.png', await render(svg, 512))
writeFileSync('public/apple-touch-icon.png', await render(fullBleed, 180))
writeFileSync('public/logo-maskable512.png', await render(fullBleed, 512))

// An ICO can hold PNG images directly.
const sizes = [16, 32, 48]
const images = []
for (const size of sizes) images.push(await render(svg, size))
const header = Buffer.alloc(6 + 16 * sizes.length)
header.writeUInt16LE(1, 2)
header.writeUInt16LE(sizes.length, 4)
let offset = header.length
sizes.forEach((size, i) => {
  const entry = 6 + 16 * i
  header.writeUInt8(size, entry)
  header.writeUInt8(size, entry + 1)
  header.writeUInt16LE(1, entry + 4)
  header.writeUInt16LE(32, entry + 6)
  header.writeUInt32LE(images[i].length, entry + 8)
  header.writeUInt32LE(offset, entry + 12)
  offset += images[i].length
})
writeFileSync('public/favicon.ico', Buffer.concat([header, ...images]))
await browser.close()
