// JSON bridge for the Godot editor. The reviewed upstream client owns all package writes.
const path = require('node:path')
const { projectAt, fetchCatalog, names } = require('./porcelain.cjs')
const source = 'https://github.com/kyu9996/porcelain-face.git'

function run(project, action, args) {
  const local = projectAt(project)
  if (action === 'fork' && args.length === 2) {
    local.fork(...args)
    return { alias: args[1] }
  }
  if (!['list', 'sync'].includes(action)) throw Error('지원하지 않는 작업입니다.')
  const repo = fetchCatalog(source)
  try {
    let applied = []
    if (action === 'sync') {
      const [commit, ...ids] = args
      if (repo.commit !== commit) throw Error('배포본이 바뀌었습니다. 목록을 새로고침하세요.')
      applied = local.sync(repo, 'sync', ids)
    }
    const items = Array.from(repo.entries.values(), entry => {
      const { state, reason, info } = local.status(entry)
      const shaders = entry.files.length > names.length
      const shadersOnly = shaders && state === 'update' &&
        names.every((_, i) => info.files[i].sha256 === entry.files[i].sha256)
      return {
        shaders, shadersOnly,
        id: entry.id, name: entry.ko || entry.name || entry.id, preview: entry.preview,
        revision: entry.revision, installed: info?.revision, state, reason,
        bytes: entry.files.reduce((sum, f) => sum + f.bytes, 0)
      }
    })
    return { commit: repo.commit, items, applied }
  } finally {
    repo.close()
  }
}

if (require.main === module) {
  process.env.GIT_TERMINAL_PROMPT = '0'
  process.env.GCM_INTERACTIVE = 'never'
  let result
  try {
    result = run(path.resolve(__dirname, '../..'), process.argv[2], process.argv.slice(3))
  } catch (error) {
    result = { error: error.message }
    process.exitCode = 1
  }
  // OS.execute uses the Windows console encoding on some editor builds.
  console.log(JSON.stringify(result).replace(/[^\x20-\x7e]/g,
    c => '\\u' + c.charCodeAt(0).toString(16).padStart(4, '0')))
}
module.exports = { run }
