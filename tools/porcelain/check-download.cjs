// Network integration test. No writes to the game project or the supplier.
const fs = require('node:fs')
const { join } = require('node:path')
const { tmpdir } = require('node:os')
const { createHash } = require('node:crypto')
const assert = require('node:assert/strict')
const { projectAt, names, shaderNames } = require('./porcelain.cjs')
const { run } = require('./editor.cjs')

process.env.GIT_TERMINAL_PROMPT = '0'
const project = fs.mkdtempSync(join(tmpdir(), 'porcelain-test-'))
const library = join(project, 'Porcelain', 'Library')
const custom = join(project, 'Porcelain', 'Custom', 'test-copy')
const sha = data => createHash('sha256').update(data).digest('hex')
const read = file => fs.readFileSync(file)
const snapshot = dir => fs.readdirSync(dir, { recursive: true }).sort()
  .filter(f => fs.statSync(join(dir, f)).isFile()).map(f => [f, sha(read(join(dir, f)))])

try {
  const { items, commit } = run(project, 'list', [])
  assert.ok(items.length >= 2 && items.every(i => i.state === 'new' && i.preview))
  const [first, second] = items
  const id = first.id
  const dir = join(library, id)
  const lock = join(dir, 'porcelain.lock.json')
  const installed = run(project, 'sync', [commit, id, second.id])
  assert.deepEqual(installed.applied, [id, second.id])
  assert.deepEqual(fs.readdirSync(library).sort(), installed.applied.sort())
  assert.equal(installed.items.filter(i => i.state === 'current').length, 2)
  console.log('GitHub', commit, 'catalog', items.length, 'batch', installed.applied)

  // Generate a valid prior release solely in this temporary project.
  const info = JSON.parse(read(lock))
  const old = join(project, 'fixture', id)
  fs.mkdirSync(join(old, 'Shaders'), { recursive: true })
  assert.deepEqual(info.files.map(f => f.file), [...names, ...shaderNames])
  for (const { file } of info.files) fs.copyFileSync(join(dir, file), join(old, file))
  const glb = read(join(old, 'Character.glb'))
  assert.equal(glb.toString('ascii', 0, 4), 'glTF')
  fs.appendFileSync(join(old, 'Shaders/hair.frag'), '\n// fixture')
  const files = info.files.map(({ file }) => {
    const data = read(join(old, file))
    return { file, bytes: data.length, sha256: sha(data) }
  })
  const prior = { id, files, revision: sha(JSON.stringify(files)) }
  const local = projectAt(project)
  local.sync({
    entries: new Map([[id, prior]]), commit: '0'.repeat(40),
    download: () => join(project, 'fixture')
  }, 'update', [id])
  assert.equal(local.status(info).state, 'update')
  assert.equal(run(project, 'list', []).items.find(i => i.id === id).shadersOnly, true)
  run(project, 'fork', [id, 'test-copy'])
  assert.throws(() => run(project, 'fork', [id, 'test-copy']), /이미 존재/)
  assert.throws(() => run(project, 'fork', [id, '../bad']), /잘못된 ID/)
  fs.appendFileSync(join(custom, 'fit.json'), '\n')
  fs.appendFileSync(join(custom, 'Shaders/hair.frag'), '\n// custom')
  assert.deepEqual(read(join(custom, 'Shaders/hair-ink.png')), read(join(dir, 'Shaders/hair-ink.png')))
  const extra = ['Character.glb.import', 'Character.tscn', 'settings.cfg', 'walk.anim', 'pilot.gd']
  for (const file of extra) {
    fs.writeFileSync(join(dir, file), 'local ' + file)
    fs.writeFileSync(join(custom, file), 'custom ' + file)
  }
  const copy = snapshot(custom)
  const other = snapshot(join(library, second.id))
  const updated = run(project, 'sync', [commit, id])
  assert.deepEqual(updated.applied, [id])
  assert.equal(local.status(info).state, 'current')
  assert.equal(sha(read(join(dir, 'Character.glb'))), info.files[0].sha256)
  assert.deepEqual(snapshot(custom), copy)
  assert.deepEqual(snapshot(join(library, second.id)), other)
  for (const file of extra) assert.equal(String(read(join(dir, file))), 'local ' + file)
  console.log('Fixture → GitHub', id, prior.revision.slice(0, 10), '→', info.revision.slice(0, 10),
    'custom files preserved', copy.length, 'extra files preserved', extra.length)

  fs.appendFileSync(join(dir, 'Shaders/body.frag'), 'local change')
  const protectedFiles = snapshot(dir)
  assert.equal(local.status(info).state, 'conflict')
  assert.throws(() => local.sync({ entries: new Map([[id, prior]]) }, 'update', [id]), /파일 보호/)
  assert.deepEqual(snapshot(dir), protectedFiles)
  assert.deepEqual(snapshot(custom), copy)
  console.log('PASS conflict and duplicate protection, independent copy, selective update')
} finally {
  fs.rmSync(project, { recursive: true, force: true, maxRetries: 4 })
}
