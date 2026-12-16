// Run after the Viewer and isolated Deep Blue captures. Everything stays local.
const fs = require('node:fs')
const { PNG } = require('pngjs')
const read = name => fs.readFileSync('.godot/' + name + '.png')
const url = file => 'data:image/png;base64,' + file.toString('base64')
const subjects = { lumi: '루미', vega: '베가', akane: '아카네' }
const captures = []
for (const [id, label] of Object.entries(subjects)) {
  for (const frame of ['bust', 'all']) {
    const key = id + '-' + frame
    const a = read('viewer-' + key), b = read('game-' + key)
    const ref = PNG.sync.read(a), game = PNG.sync.read(b)
    if ([ref, game].some(p => p.width !== 720 || p.height !== 720)) throw Error(key + ' resolution')
    let sum = 0, count = 0
    for (let i = 0; i < ref.data.length; i += 4) {
      // The Viewer backdrop is a vertical gradient. Compare the union of
      // both foregrounds, including silhouettes which only one side draws.
      const row = i - i % (720 * 4)
      const rgb = [0, 1, 2]
      if (!rgb.some(k => Math.abs(ref.data[i+k] - ref.data[row+k]) > 4 ||
          Math.abs(game.data[i+k] - game.data[row+k]) > 4)) continue
      for (const k of rgb) sum += Math.abs(ref.data[i+k] - game.data[i+k])
      count++
    }
    if (count < 25000) throw Error('Empty frame ' + key)
    const error = (sum / count / 3).toFixed(2)
    console.log(key, count, 'pixels, RGB MAE', error)
    captures.push({ name: label + (frame === 'all' ? ' 전신' : ' 상반신'),
      ref: url(a), game: url(b), error })
  }
}

const html = `<!doctype html><html lang="ko"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>PORCELAIN · 렌더링 비교</title>
<style>
body{margin:0 auto;padding:24px;max-width:1120px;background:#101a22;color:#edf5f6;font:16px/1.6 system-ui,sans-serif}
header,nav,footer{display:flex;gap:8px;flex-wrap:wrap;align-items:center;justify-content:space-between}
nav{justify-content:flex-start;margin:16px 0}h1{font-size:22px;margin:0}strong{color:#84eadc;letter-spacing:.13em}
button{background:#21323d;padding:9px 14px;color:inherit;border:none;border-radius:6px;font:inherit;cursor:pointer}
button[aria-pressed=true]{background:#88e4d5;color:#101a22}small,p{color:#abc1cc}img{display:block;width:100%}
main{display:grid;grid-template-columns:1fr 1fr;gap:8px}main.overlay{display:block;position:relative;max-width:720px;margin:auto}
.overlay img+img{position:absolute;inset:0;clip-path:inset(0 0 0 var(--position,50%))}
input{width:100%;accent-color:#84eadc}details{margin:18px 0}summary{cursor:pointer}details img{margin:10px 0}
</style>
<header><h1><strong>PORCELAIN</strong>　렌더링 비교</h1><button id="mode" aria-pressed="false">겹쳐 보기</button></header>
<nav></nav><footer><b>Viewer.html · WebGL 2</b><b>딥블루 · Forward+</b></footer>
<main><img alt="공급 뷰어"><img alt="딥블루 렌더링"></main>
<input type="range" min="0" max="100" value="50" aria-label="비교 경계" hidden>
<p></p><small>720 × 720 정면 · 등 파츠 켬 · 기본 표정. 각 행의 배경과 RGB 채널 하나라도 4단계 넘게 다른 두 화면의 전경을 합쳐 계산했습니다. 윤곽과 색상 차이가 모두 반영됩니다.</small>
<details><summary>정비대와 출격 화면</summary><img alt="정비대" src="${url(read('porcelain-bay'))}"><img alt="출격" src="${url(read('porcelain-raid'))}"></details>
<script>
const captures = ${JSON.stringify(captures)}
const main = document.querySelector('main'), slider = document.querySelector('input'), mode = document.querySelector('#mode')
captures.forEach((item,i)=>{
 const button=document.createElement('button')
 button.textContent=item.name
 button.onclick=()=>{
  document.querySelectorAll('nav button').forEach(n=>n.setAttribute('aria-pressed',String(n===button)))
  main.children[0].src=item.ref
  main.children[1].src=item.game
  document.querySelector('p').textContent=item.name+'　·　전경 RGB 채널 평균 절대 오차 '+item.error+' / 255'
 }
 document.querySelector('nav').append(button)
})
document.querySelector('nav button').click()
mode.onclick=()=>{
 slider.hidden=!main.classList.toggle('overlay')
 mode.setAttribute('aria-pressed',String(!slider.hidden))
 mode.textContent=slider.hidden?'겹쳐 보기':'나란히 보기'
}
slider.oninput=()=>main.style.setProperty('--position',slider.value+'%')
</script></html>`
fs.writeFileSync('.godot/porcelain-compare.html', html)
