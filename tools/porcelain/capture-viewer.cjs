// Offline reference. Playwright serves only the selected package from disk.
const { chromium } = require('playwright')
const fs = require('node:fs')
const path = require('node:path')
async function capture() {
  const browser = await chromium.launch({
    executablePath: process.env.EDGE_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    headless: true, args: ['--enable-unsafe-swiftshader']
  })
  try {
    for (const id of ['lumi', 'vega', 'akane']) {
      const dir = path.resolve('Porcelain/Library', id)
      const page = await browser.newPage({ serviceWorkers: 'block' })
      page.on('pageerror', e => console.error(e.message.slice(0,200)))
      await page.route('**/*', route => {
        const url = new URL(route.request().url())
        const filename = url.pathname.slice(1)
        if (url.hostname !== 'viewer.invalid' || !/^(Viewer\.html|Shaders\/[\w.-]+)$/.test(filename))
          return route.abort()
        return route.fulfill({ path: path.join(dir, filename) })
      })
      await page.goto('http://viewer.invalid/Viewer.html?render&shaders=local')
      await page.waitForSelector('body[data-ready="1"][data-shaders="local"]', { timeout: 15000 })
      for (const frame of ['all', 'bust']) {
        const image = await page.evaluate(frame => {
          orbitView.body = true
          orbitView.back = true
          orbitView.frame = frame
          size(720,720)
          draw(0,0)
          return cv.toDataURL()
        }, frame)
        const file = '.godot/viewer-' + id + '-' + frame + '.png'
        fs.writeFileSync(file, Buffer.from(image.split(',')[1], 'base64'))
        console.log(file)
      }
      await page.close()
    }
  } finally {
    await browser.close()
  }
}
capture().catch(error => { console.error(error.message.slice(0,500)); process.exitCode = 1 })
