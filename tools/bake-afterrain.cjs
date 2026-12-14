// Offline, dependency-free material baker. Run with Node 22.2+.
// These are linear data textures. Bake a periodic relief first, then derive
// OpenGL normals and occlusion from the same surface at several radii.
const fs = require('node:fs')
const path = require('node:path')
const {crc32, deflateSync} = require('node:zlib')
const out = path.join(__dirname, '..', 'scripts', 'afterrain')

function chunk(id, data) {
    const b = Buffer.alloc(12 + data.length)
    b.writeUInt32BE(data.length)
    b.write(id, 4)
    data.copy(b, 8)
    b.writeUInt32BE(crc32(b.subarray(4, -4)), b.length - 4)
    return b
}
function save(name, n, rgb) {
    const header = Buffer.alloc(13)
    header.writeUInt32BE(n)
    header.writeUInt32BE(n, 4)
    header[8] = 8
    header[9] = 2
    const scan = Buffer.alloc(n * (n * 3 + 1))
    for (let i=0; i<n; i++) rgb.copy(scan, i * (n*3+1) + 1, i*n*3, (i+1)*n*3)
    fs.writeFileSync(path.join(out, name+'.png'), Buffer.concat([
        Buffer.from([137,80,78,71,13,10,26,10]), chunk('IHDR',header),
        chunk('IDAT',deflateSync(scan)), chunk('IEND',Buffer.alloc(0))
    ]))
}
function hash(x,y) {
    let a=Math.imul(x,374761393)+Math.imul(y,668265263)
    a=Math.imul(a ^ (a>>>13), 1274126177)
    return ((a ^ (a>>>16))>>>0) / 4294967296
}
const clamp=x=>Math.min(1, Math.max(0,x))
const hermite=t=>t*t*(3-2*t)
const ramp=(a,b,x)=>hermite(clamp((x-a)/(b-a)))
const mix=(a,b,k)=>a+(b-a)*k
const wrap=(i,w)=>(i%w+w)%w
function field(u,v,w,h=w) {
    const x=u*w,y=v*h,i=Math.floor(x),j=Math.floor(y)
    const a=wrap(i,w), b=wrap(j,h), c=(a+1)%w, d=(b+1)%h
    return mix(mix(hash(a,b),hash(c,b),hermite(x-i)),
               mix(hash(a,d),hash(c,d),hermite(x-i)),hermite(y-j))
}
function fissure(u,v,scale) {
    const x=u*scale, y=v*scale
    let a=10,b=10
    for(let iy=Math.floor(y)-1;iy<=Math.floor(y)+1;iy++){
        for(let ix=Math.floor(x)-1;ix<=Math.floor(x)+1;ix++){
            const i=wrap(ix,scale),j=wrap(iy,scale)
            const dx=ix+.13+.74*hash(i+43,j)-x,dy=iy+.13+.74*hash(j,i+17)-y
            const l=dx*dx+dy*dy
            if(l<a){b=a;a=l}else if(l<b)b=l
        }
    }
    return Math.sqrt(b)-Math.sqrt(a)
}
function bake(name,n) {
    const height=new Float32Array(n*n), orm=Buffer.alloc(n*n*3), normal=Buffer.alloc(n*n*3)
    const joint=t=>Math.abs(t-Math.round(t))
    for (let y=0;y<n;y++) for (let x=0;x<n;x++) {
        const i=y*n+x,u=x/n,v=y/n
        const grain=hash(x+28,y+17), grit=field(u,v,363), stone=field(u,v,135)
        const wear=.35*field(u,v,9)+.25*field(u,v,25)+.22*field(u,v,71)+.18*grit
        const warp=(a,b)=>.04*field(a,b,7)+.009*field(a,b,39)+.004*field(a,b,134)
        let z,rough,metal=0,cavity
        if(name==='alloy'){
            const scrape=ramp(.76,.93,field(u,v,14,451)) * ramp(.22,.5,wear)
            const rust=ramp(.46,.58,wear+.09*(grain-.5))
            z=.06*grain+rust*(.33+.39*grit+.23*stone)-.18*scrape
            rough=.26+.095*grain+.48*rust+.087*grit
            metal=.94-.89*rust
            cavity=.11*rust+.15*scrape
        } else {
            const road=name==='bitumen'
            const edge=fissure(u+warp(u,v),v+warp(v+.34,u),road?6:4)
            const cut=(1-ramp(.002,.028,edge))*ramp(.35,.57,field(u+.3,v,7))
            const chip=ramp(.59,.76,wear+.094*(stone-.5))
            const pits=ramp(.76,.95,.61*stone+.39*grain)
            if(road){
                const aggregate=ramp(.19,.74,stone+.23*(grain-.5))
                z=.58*aggregate+.24*grain+.32*grit-1.45*cut-1.21*chip-.46*pits
                rough=.65+.19*aggregate+.14*grit-.11*wear
                cavity=.54*cut+.38*chip+.21*pits+.12*(1-aggregate)
            }else{
                // Recessed formwork joins, worn tie holes, flaked mortar.
                const seam=1-ramp(.001,.008,Math.min(joint(u*2)/2,joint(v*3)/3)+.002*(grit-.5))
                const dx=(joint(u*2)-.071)/2, dy=(joint(v*3)-.128)/3
                const tie=1-ramp(.003,.007,Math.hypot(dx,dy)+.001*(grain-.5))
                z=.12*grain+.22*grit+.34*stone+.7*wear-1.14*seam-2.14*tie-1.45*cut-1.31*chip-.65*pits
                cavity=.35*seam+.64*tie+.48*cut+.32*chip+.16*pits
                rough=.68+.15*stone+.11*grit+.09*chip-.11*seam
            }
        }
        height[i]=z
        orm[3*i]=Math.round(255*clamp(1-cavity))
        orm[3*i+1]=Math.round(255*clamp(rough))
        orm[3*i+2]=Math.round(255*metal)
    }
    const h=(x,y)=>height[(y&(n-1))*n+(x&(n-1))]
    for(let y=0;y<n;y++)for(let x=0;x<n;x++){
        const i=(y*n+x)*3
        let dx=0,dy=0,ao=0
        for(const r of [1,3,8]){
            const l=h(x-r,y),right=h(x+r,y),t=h(x,y-r),b=h(x,y+r)
            dx+=(l-right)*.56/r
            dy+=(b-t)*.56/r
            ao+=Math.max(0,(l+right+t+b)*.25-h(x,y))*.19/Math.sqrt(r)
        }
        const k=127.5/Math.sqrt(1+dx*dx+dy*dy)
        normal[i]=Math.round(127.5+dx*k)
        normal[i+1]=Math.round(127.5+dy*k)
        normal[i+2]=Math.round(127.5+k)
        orm[i]=Math.round(orm[i]*(1-Math.min(.62,ao)))
    }
    save(name+'_normal',n,normal)
    save(name+'_orm',n,orm)
}
bake('cast',1024)
bake('bitumen',1024)
bake('alloy',512)
