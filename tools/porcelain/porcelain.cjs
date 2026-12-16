#!/usr/bin/env node
// Standalone client. Node.js and Git only. No package installation or project Git changes.
const fs = require('node:fs')
const path = require('node:path')
const os = require('node:os')
const crypto = require('node:crypto')
const {execFileSync} = require('node:child_process')
const {parseArgs} = require('node:util')
const {join} = path
const remote = 'https://github.com/kyu9996/porcelain-face.git'
const branch = 'character-library'
const names = ['Character.glb','Viewer.html','portrait.png','face-parts.png','fit.json']
const shaderNames = [...['face','hair','body','outline'].flatMap(n=>[n+'.vert',n+'.frag']),
  'material.json','hair-ink.png'].map(n=>'Shaders/'+n)
const fullNames = [...names,...shaderNames]
const lock = 'porcelain.lock.json'
const hash = b => crypto.createHash('sha256').update(b).digest('hex')
const stat = p => fs.lstatSync(p,{throwIfNoEntry:false})
function check(condition,message) { if (!condition) throw Error(message) }
function valid(id) {
  check(typeof id==='string' && /^[a-z][a-z0-9_-]{1,39}$/.test(id)
    && !/^(con|prn|aux|nul|com[1-9]|lpt[1-9])$/.test(id),'잘못된 ID '+id)
  return id
}
function read(file) {
  check(stat(file)?.isFile(),'일반 파일이 필요합니다. '+file)
  return fs.readFileSync(file)
}
function folder(dir) {
  const info = stat(dir)
  check(!info || info.isDirectory(),'폴더 또는 링크 충돌 '+dir)
  return dir
}
function validate(entry,expected=entry.files?.length===names.length ? names : fullNames) {
  valid(entry.id)
  check(entry.files?.length === expected.length && entry.files.every((f,i) =>
    f.file===expected[i] && Number.isSafeInteger(f.bytes) && f.bytes>0 && /^[0-9a-f]{64}$/.test(f.sha256))
    && hash(JSON.stringify(entry.files)) === entry.revision,'잘못된 패키지 정보 '+entry.id)
  return entry
}
// Keep the original five-file catalog readable by first-release clients.
// Current clients use a single revision and installation record for the whole package.
function packageEntry(item) {
  validate(item,names)
  if (item.shaders===undefined && item.packageRevision===undefined) return item
  check(Array.isArray(item.shaders),'셰이더 목록 누락 '+item.id)
  const {shaders,packageRevision,...base} = item
  return validate({...base,files:[...item.files,...shaders],revision:packageRevision},fullNames)
}
function git(cwd,...args) {
  return execFileSync('git',args,{cwd,encoding:'utf8',stdio:['ignore','pipe','pipe']}).trim()
}
function fetchCatalog(source) {
  const tmp = fs.mkdtempSync(join(os.tmpdir(),'porcelain-'))
  const close = () => fs.rmSync(tmp,{recursive:true,force:true,maxRetries:4})
  try {
    // Keep one commit for both the catalog and the selected assets, even if HEAD moves.
    git(tmp,'clone','--quiet','--depth=1','--single-branch','--branch',branch,
      '--filter=blob:none','--sparse','--no-tags','--',source,'.')
    const commit = git(tmp,'rev-parse','HEAD')
    const catalog = JSON.parse(read(join(tmp,'catalog.json')))
    check(catalog.schema===1 && Array.isArray(catalog.characters),'지원하지 않는 카탈로그')
    const entries = new Map()
    for (const item of catalog.characters) {
      check(!entries.has(item.id),'중복 ID '+item.id)
      entries.set(item.id,packageEntry(item))
    }
    return {commit,entries,close,download(ids) {
      git(tmp,'sparse-checkout','add','--',...ids.map(id=>'packs/'+valid(id)))
      return folder(join(tmp,'packs'))
    }}
  } catch(e) { close(); throw e }
}
function projectAt(project) {
  check(fs.statSync(project).isDirectory(),'대상 프로젝트를 확인하세요.')
  const base = folder(join(project,'Porcelain'))
  const upstream = folder(join(base,'Library')), custom = folder(join(base,'Custom'))
  function dir(id) {
    folder(base)
    folder(upstream)
    return folder(join(upstream,valid(id)))
  }
  function inspect(id) {
    const target = dir(id)
    if (!stat(target)) return {state:'new'}
    try {
      const info = validate(JSON.parse(read(join(target,lock))))
      check(info.id===id && info.schema===1,'설치 기록 불일치')
      if (info.files.length>names.length) folder(join(target,'Shaders'))
      for (const f of info.files) {
        const file = join(target,f.file)
        check(stat(file)?.size===f.bytes && hash(read(file))===f.sha256,'로컬 변경 '+file)
      }
      return {state:'clean',info}
    } catch(e) { return {state:'conflict',reason:e.message} }
  }
  function status(item) {
    const result = inspect(item.id)
    if (result.info) {
      const old = result.info.files.length
      if (old>item.files.length) return {state:'conflict',reason:'셰이더 없는 이전 버전으로 변경할 수 없습니다.'}
      if (old<item.files.length && stat(join(dir(item.id),'Shaders')))
        return {state:'conflict',reason:'기존 Shaders 폴더를 별도로 보관하세요.'}
      result.state = result.info.revision===item.revision ? 'current' : 'update'
    }
    return result
  }
  function fork(id,alias) {
    const {info} = inspect(valid(id))
    check(info,'설치 상태를 먼저 확인하세요. '+id)
    const dest = join(folder(custom),valid(alias))
    check(!stat(dest),'이미 존재하는 사본 '+dest)
    fs.mkdirSync(custom,{recursive:true})
    const temp = fs.mkdtempSync(join(custom,'.fork-'))
    try {
      if (info.files.length>names.length) fs.mkdirSync(join(temp,'Shaders'))
      for (const {file} of info.files) fs.copyFileSync(join(dir(id),file),join(temp,file))
      fs.writeFileSync(join(temp,'origin.json'),JSON.stringify({id,revision:info.revision,commit:info.commit},null,2)+'\n')
      fs.renameSync(temp,dest)
    } finally { fs.rmSync(temp,{recursive:true,force:true}) }
    return dest
  }
  function sync(repo,action,ids) {
    check(['install','update','sync'].includes(action) && ids.length,'캐릭터 ID를 선택하세요.')
    const todo = []
    for (const id of new Set(ids)) {
      const item = repo.entries.get(valid(id))
      check(item,'목록에 없는 캐릭터 '+id)
      const {state,reason} = status(item)
      check(state!=='conflict',id+' 파일 보호 · '+reason)
      check(action!=='update' || state!=='new','미설치 '+id+' · install 사용')
      check(action!=='install' || state==='new','이미 설치됨 '+id+' · update 사용')
      if (state!=='current') todo.push({item,state})
    }
    if (!todo.length) return []
    const packs = repo.download(todo.map(t => t.item.id))
    fs.mkdirSync(upstream,{recursive:true})
    const stage = fs.mkdtempSync(join(upstream,'.sync-'))
    const undo = []
    let keep = false
    try {
      for (const {item} of todo) {
        const from = folder(join(packs,item.id)), to = join(stage,item.id)
        fs.mkdirSync(to)
        if (item.files.length>names.length) {
          folder(join(from,'Shaders'))
          fs.mkdirSync(join(to,'Shaders'))
        }
        for (const f of item.files) {
          const data = read(join(from,f.file))
          check(data.length===f.bytes && hash(data)===f.sha256,'무결성 검사 실패 '+item.id+'/'+f.file)
          fs.writeFileSync(join(to,f.file),data)
        }
        const {id,revision,files} = item
        const info = {schema:1,id,revision,commit:repo.commit,files}
        fs.writeFileSync(join(to,lock),JSON.stringify(info,null,2)+'\n')
      }
      for (const {item,state} of todo) {
        const current = status(item)
        check(current.state===state,'설치 중 변경됨 '+item.id)
        const to = dir(item.id), from = join(stage,item.id)
        if (state==='new') {
          fs.renameSync(from,to)
          undo.push(() => fs.renameSync(to,from))
          continue
        }
        // Leave engine import metadata and unrelated project files in place.
        if (current.info.files.length<item.files.length) {
          fs.renameSync(join(from,'Shaders'),join(to,'Shaders'))
          undo.push(()=>fs.renameSync(join(to,'Shaders'),join(from,'Shaders')))
        }
        for (const file of [...current.info.files.map(f=>f.file),lock]) {
          const target = join(to,file), backup = join(from,file+'.old')
          fs.renameSync(target,backup)
          undo.push(() => fs.renameSync(backup,target))
          fs.renameSync(join(from,file),target)
          undo.push(() => fs.renameSync(target,join(from,file)))
        }
      }
      return todo.map(t=>t.item.id)
    } catch(e) {
      for (const reverse of undo.reverse()) {
        try { reverse() } catch { keep = true }
      }
      if (keep) throw Error(e.message+' · 복구용 파일 보존 '+stage)
      throw e
    } finally { if (!keep) fs.rmSync(stage,{recursive:true,force:true}) }
  }
  return {base,status,sync,fork}
}

function serve(local,source) {
  const token = crypto.randomBytes(24).toString('hex')
  const html = read(join(__dirname,'ui.html'))
  let repo
  const server = require('node:http').createServer(async (req,res) => {
    const host = '127.0.0.1:'+server.address().port
    res.setHeader('Cache-Control','no-store')
    res.setHeader('X-Frame-Options','DENY')
    res.setHeader('Referrer-Policy','no-referrer')
    try {
      check(req.headers.host===host && req.url==='/'+token,'잘못된 요청')
      if (req.method==='GET') {
        res.setHeader('Content-Type','text/html; charset=utf-8')
        return res.end(html)
      }
      check(req.method==='POST' && req.headers.origin==='http://'+host &&
        req.headers['content-type']==='application/json','잘못된 요청')
      let body = ''
      for await (const part of req) {
        body += part
        check(body.length < 8192,'요청 크기 초과')
      }
      const {action,ids,alias,commit} = JSON.parse(body)
      let message
      if (action==='list') {
        const next = fetchCatalog(source)
        repo?.close()
        repo = next
      } else {
        check(repo && repo.commit===commit,'목록을 새로 고치세요.')
        if (action==='fork') message = '사본 생성 완료 · '+local.fork(ids[0],alias)
        else {
          check(action==='sync' && Array.isArray(ids),'지원하지 않는 작업')
          const applied = local.sync(repo,action,ids)
          message = applied.length ? '적용 완료 · '+applied.join(', ') : '이미 최신입니다.'
        }
      }
      const items = [...repo.entries.values()].map(entry=>({...entry,...local.status(entry)}))
      res.setHeader('Content-Type','application/json')
      res.end(JSON.stringify({items,commit:repo.commit,base:local.base,message}))
    } catch(e) { res.writeHead(400); res.end(JSON.stringify({error:e.message})) }
  })
  process.once('exit',()=>repo?.close())
  process.once('SIGINT',()=>process.exit())
  server.listen(0,'127.0.0.1',()=>console.log('브라우저에서 열기 · http://127.0.0.1:'+server.address().port+'/'+token+'\n종료 · Ctrl+C'))
}

function main() {
  const {values,positionals:[cmd='ui',...ids]} = parseArgs({allowPositionals:true,options:{
    project:{type:'string',default:process.cwd()},source:{type:'string',default:remote}}})
  const local = projectAt(path.resolve(values.project))
  if (cmd==='fork' && ids.length===2) return console.log(local.fork(...ids))
  const source = fs.existsSync(values.source) ? path.resolve(values.source) : values.source
  check(source===remote || path.isAbsolute(source),'저장소 경로를 확인하세요.')
  if (cmd==='ui') return serve(local,source)
  check(['list','install','update','sync'].includes(cmd),'ui | list | install ID... | update ID... | sync ID... | fork ID NEW_ID')
  const repo = fetchCatalog(source)
  try {
    if (cmd==='list') {
      for (const item of repo.entries.values()) {
        const {state,info,reason} = local.status(item)
        console.log(item.id,item.ko,state,info?.revision.slice(0,10)||'-','→',item.revision.slice(0,10),reason||'')
      }
    } else {
      const applied = local.sync(repo,cmd,ids)
      console.log(applied.length ? '적용 완료 · '+applied.join(', ') : '이미 최신입니다.',local.base)
    }
  } finally { repo.close() }
}
if (require.main === module) {
  try { main() } catch(e) { console.error(e.message); process.exitCode=1 }
}
module.exports = {projectAt,fetchCatalog,packageEntry,names,shaderNames,branch}
