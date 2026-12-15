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
function save(name, n, rgb, channels=3) {
    const header = Buffer.alloc(13)
    header.writeUInt32BE(n)
    header.writeUInt32BE(n, 4)
    header[8] = 8
    header[9] = channels===4 ? 6 : 2
    const stride=n*channels
    const scan = Buffer.alloc(n * (stride + 1))
    for (let i=0; i<n; i++) rgb.copy(scan, i * (stride+1) + 1, i*stride, (i+1)*stride)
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
// Trace widening and tapering stress paths in continuous UV space. All LODs
// use the same paths. Rasterize across tile boundaries, including the shoulder.
function fissures(n, road) {
    const depth=new Float32Array(n*n)
    let seq=0
    const random=()=>hash(++seq,road?703:173)
    function stamp(x,y,w,power) {
        x*=n; y*=n; w*=n
        const radius=Math.ceil(3.1*w+1)
        for(let j=Math.floor(y)-radius;j<=y+radius;j++){
            for(let i=Math.floor(x)-radius;i<=x+radius;i++){
                const d=Math.sqrt((i-x)**2+(j-y)**2)
                if(d>radius)continue
                const k=(j&(n-1))*n+(i&(n-1))
                const center=1-ramp(.03*w,w+.59,d)
                const worn=1-ramp(.4*w,2.82*w+.55,d)
                depth[k]=Math.max(depth[k],power*(.76*center+.24*worn))
            }
        }
    }
    function trace(x,y,angle,span,width,level) {
        const count=Math.ceil(span/.014)
        const step=span/count
        let trend=angle,previous=angle
        for(let i=0;i<count;i++){
            const f=i/count,seed=random()
            trend+=(random()-.5)*.35
            angle=trend+(random()-.5)*1.31
            const tangent=(previous+angle)*.5
            const samples=Math.ceil(step*n*1.65)
            for(let j=0;j<samples;j++){
                const u=j/samples,t=(i+u)/count
                const a=mix(previous,tangent,u)
                const cross=.00057*Math.sin(t*177+3*level)+.00031*Math.sin(t*461)
                const xx=x+step*u*Math.cos(a)-Math.sin(a)*cross
                const yy=y+step*u*Math.sin(a)+Math.cos(a)*cross
                const taper=(1-ramp(.57,1,t))*(level===2?ramp(0,.08,t):1)
                const w=width*(.71+.39*Math.sin(t*24+seed*.25)+.59*field(xx,yy,97))*taper
                stamp(xx,yy,w,(.68+.32*field(xx,yy,32))*Math.sqrt(taper))
            }
            x+=step*Math.cos(tangent)
            y+=step*Math.sin(tangent)
            previous=tangent
            if(level>0 && f>.07 && f<.79 && random()<.137)
                trace(x,y,trend+(random()<.5?1:-1)*(.44+.73*random()),
                    span*(.12+.24*random()),width*(.36+.28*random()),level-1)
        }
    }
    for(let k=0;k<(road?26:17);k++) {
        const x=random(),y=random()
        const angle=road ? random()*Math.PI*2 : Math.PI*(.35+.34*random()+(k%2))
        trace(x,y,angle,.166+.49*random(),(road?.0012:.00095)+random()*.0021,2)
    }
    return depth
}
function bake(name,n,reliefOnly=false) {
    const paths=(name==='cast'||name==='bitumen') ? fissures(n,name==='bitumen') : null
    const height=reliefOnly ? null : new Float32Array(n*n)
    const orm=reliefOnly ? null : Buffer.alloc(n*n*3), normal=reliefOnly ? null : Buffer.alloc(n*n*3)
    const relief=reliefOnly ? Buffer.alloc(n*n*3) : null
    const joint=t=>Math.abs(t-Math.round(t))
    for (let y=0;y<n;y++) for (let x=0;x<n;x++) {
        const i=y*n+x,u=x/n,v=y/n
        const grain=hash(x+28,y+17), grit=field(u,v,363), stone=field(u,v,135)
        const wear=.35*field(u,v,9)+.25*field(u,v,25)+.22*field(u,v,71)+.18*grit
        let z,rough,metal=0,cavity
        if(name==='bark'){
            // Split along the grain. Cuts taper out instead of closing into cells.
            const a=u+.037*field(u,v,6,3)+.009*field(u,v,33,8)+.003*field(u,v,91,29)
            const scale=field(a,v,38,6), fibre=field(a,v,273,21)
            const strand=field(a,v,103,12)
            const split=1-ramp(.012,.141,Math.abs(scale+.12*(strand-.5)-.43))
            const seam=split*ramp(.19,.59,field(a+.41,v,27,9))
            const pit=ramp(.56,.79,field(a,v,69,42)+.26*(grit-.5))
            const furrow=1-ramp(.2,.52,strand+.16*(fibre-.5))
            z=.78*scale+.47*strand+.52*fibre+grit*.29+grain*.12-furrow*.64-seam*1.62-pit*.47
            cavity=.26*furrow+.49*seam+.15*(1-fibre)+.14*pit
            rough=.67+.12*fibre+.11*furrow+.07*seam
        }else if(name==='alloy'){
            const scrape=ramp(.76,.93,field(u,v,14,451)) * ramp(.22,.5,wear)
            const rust=ramp(.46,.58,wear+.09*(grain-.5))
            z=.06*grain+rust*(.33+.39*grit+.23*stone)-.18*scrape
            rough=.26+.095*grain+.48*rust+.087*grit
            metal=.94-.89*rust
            cavity=.11*rust+.15*scrape
        } else {
            const road=name==='bitumen'
            const core=paths[i]
            // Micro-spalling follows the actual crack. Grit interrupts the
            // shoulder far more than the sheltered, darker center.
            const chipEdge=ramp(.04,.44,core)*(1-ramp(.51,.87,core))
            const cut=clamp(core+chipEdge*((stone-.43)*.32+(grit-.45)*.22))
            const chip=ramp(.59,.76,wear+.094*(stone-.5))
            const pits=ramp(.76,.95,.61*stone+.39*grain)
            if(road){
                const aggregate=ramp(.19,.74,stone+.23*(grain-.5))
                z=.58*aggregate+.24*grain+.32*grit-1.51*cut-1.21*chip-.46*pits
                rough=.65+.19*aggregate+.14*grit-.11*wear+.067*cut
                cavity=.54*cut+.38*chip+.21*pits+.12*(1-aggregate)
            }else{
                // Recessed formwork joins, worn tie holes, flaked mortar.
                const seam=1-ramp(.001,.008,Math.min(joint(u*2)/2,joint(v*3)/3)+.002*(grit-.5))
                const dx=(joint(u*2)-.071)/2, dy=(joint(v*3)-.128)/3
                const tie=1-ramp(.003,.007,Math.hypot(dx,dy)+.001*(grain-.5))
                z=.12*grain+.22*grit+.34*stone+.7*wear-1.14*seam-2.14*tie-1.45*cut-1.31*chip-.65*pits
                cavity=.35*seam+.64*tie+.48*cut+.32*chip+.16*pits
                rough=.68+.15*stone+.11*grit+.09*chip-.11*seam+.06*cut
            }
        }
        if(reliefOnly){
            // RGB = depth below the intact surface, mineral grain, moisture.
            // Grain and erosion share the exact relief used for the ray test.
            relief[3*i]=Math.round(255*clamp(.062+.13*(.84-z)+.67*cavity))
            relief[3*i+1]=Math.round(255*clamp(.18+.30*stone+.28*grain+.23*grit-.28*cavity))
            relief[3*i+2]=Math.round(255*clamp(.41*wear+.33*field(u,v,6)+.2*stone+.4*cavity))
            continue
        }
        height[i]=z
        orm[3*i]=Math.round(255*clamp(1-cavity))
        orm[3*i+1]=Math.round(255*clamp(rough))
        orm[3*i+2]=Math.round(255*metal)
    }
    if(reliefOnly){save(name+'_relief',n,relief);return}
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
// Compact material signal for the last metre of detail. RG store the
// tangent slopes, B the local reflectance, A the material mask. Work in
// pixels here so height, abrasion and relief always meet at a shared edge.
function micro(name,n) {
    const metal=name==='mill', asphalt=name==='gravel'
    const h=new Float32Array(n*n), rgba=Buffer.alloc(4*n*n)
    const index=(x,y)=>(x&(n-1))+(y&(n-1))*n
    const byte=v=>Math.round(255*clamp(v))
    // Scatter irregular elliptical fragments with chipped perimeters.
    const relief=new Float32Array(n*n), iron=new Float32Array(n*n)
    for(let j=0;j<n*n/(metal?88:34);j++){
        const x=hash(j,16)*n,y=hash(j,63)*n,r=1+Math.pow(hash(j,21),3)*(metal?4:asphalt?10:6)
        const a=hash(j,703)*6.283, c=Math.cos(a),s=Math.sin(a)
        const ratio=1+hash(j,89)*1.4, shade=hash(j,271), limit=Math.ceil(r*1.34)
        for(let v=-limit;v<=limit;v++)for(let u=-limit;u<=limit;u++){
            const p=Math.floor(x)+u,q=Math.floor(y)+v,k=index(p,q)
            const dx=(p-x)*c-(q-y)*s,dy=((p-x)*s+(q-y)*c)*ratio
            const d=Math.hypot(dx,dy)/r+.061*Math.sin(dx*1.73+dy*.71)+.078*Math.sin(dy*.96)
            const face=(1-ramp(.46,1.08,d))*(.77+.23*shade)
            if(face>relief[k]){relief[k]=face;iron[k]=shade}
        }
    }
    for(let y=0;y<n;y++) for(let x=0;x<n;x++){
        const i=index(x,y),u=x/n,v=y/n
        const grain=hash(x+901,y+44)-.5,grit=field(u,v,451)-.5
        const blot=field(u,v,15)*.42+field(u+.14,v,39)*.35+field(u,v,113)*.23
        const speck=field(u+.56,v,249)-.5
        const bed=relief[i], chip=iron[i]-.5
        let light,mask
        if(metal){
            const rolled=field(u,v,14,672)-.5
            const seam=field(u,v+.037*field(u,v,3),8,213)
            const scratch=ramp(.786,.935,seam)*ramp(.22,.61,field(u,v,9))
            mask=ramp(.49,.685,blot+.15*grit+.12*speck-.07*grain)
            h[i]=.11*rolled+.055*grain-.47*scratch+mask*(.33*grit-.57*bed+.29*speck+.39)
            light=.54+.11*rolled+.09*grain+.21*scratch+mask*(.37*grit-.35*bed-.071)
        } else {
            const holes=asphalt ? 0 : ramp(.61,.89,iron[i])*bed
            const pocked=.44*speck+.39*grit+.13*grain
            const compact=ramp(.25,.74,blot+.23*speck)
            mask=asphalt ? bed : Math.max(holes,ramp(.36,.82,blot+.22*pocked))
            h[i]=pocked*.52+grain*.16+bed*(asphalt?.86:.24)+.24*compact-1.18*holes
            light=.51+.16*grain+.071*grit+.099*compact+bed*(chip*.6+.045)-.55*holes+.17*pocked
        }
        rgba[4*i+2]=byte(light)
        rgba[4*i+3]=byte(.03+.94*mask)
    }
    for(let y=0;y<n;y++) for(let x=0;x<n;x++){
        const k=index(x,y)*4
        const dx=h[index(x-1,y)]-h[index(x+1,y)]
        const dy=h[index(x,y+1)]-h[index(x,y-1)]
        const inv=.5/Math.sqrt(1.4+dx*dx+dy*dy)
        rgba[k]=byte(.5+dx*inv)
        rgba[k+1]=byte(.5+dy*inv)
    }
    save(name+'_detail',n,rgba,4)
}
if(process.argv.includes('--micro')){
    micro('gravel',2048)
    micro('mortar',2048)
    micro('mill',1024)
}else if(process.argv.includes('--mineral')){
    for(const name of ['cast','bitumen']){
        bake(name,2048,true)
        bake(name,1024)
    }
}else if(process.argv.includes('--detail')){
    bake('cast',2048,true)
    bake('bitumen',2048,true)
    bake('bark',1024)
}else{
    bake('cast',1024)
    bake('bitumen',1024)
    bake('alloy',512)
}
