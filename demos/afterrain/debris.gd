extends Node3D

var rng:=RandomNumberGenerator.new()
var geo:=SurfaceTool.new()
var pose:=Transform3D.IDENTITY
var rust:=Color("77492e")
var steel:=Color("525354")
var light:=Color("b69c6a")
var ochre:=Color("ad743d")
var mortar:=Color("9c9482")
var stone:=Color("b5ad99")
var shade:=Color("645f58")
var green:=Color("60632f")

const WEATHER="""
shader_type spatial;
render_mode cull_disabled, specular_disabled;
varying vec3 wp;
varying vec3 nw;
void vertex(){
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    nw=NORMAL;
}
float h(vec2 p) {
    vec3 p3=fract(p.xyx*vec3(.1031,.103,.0973));
    p3+=dot(p3,p3.yzx+33.33);
    return fract((p3.x+p3.y)*p3.z);
}
float n(vec2 p){
    vec2 a=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(h(a),h(a+vec2(1,0)),f.x),mix(h(a+vec2(0,1)),h(a+vec2(1,1)),f.x),f.y);
}
void fragment(){
    vec2 p=vec2(wp.x+.762*wp.z,wp.y+.326*wp.z);
    float grit=n(p*94.);
    float spots=n(p*17.);
    float stains=n(p*2.1);
    float crust=.33*grit+.34*spots+.33*stains;
    float streaks=n(vec2(16.*p.x,1.8*wp.y));
    vec3 oxide=vec3(.19,.081,.039);
    vec3 c=COLOR.rgb*(.44+.57*crust+.25*streaks);
    c*=.68+.34*smoothstep(.05,.57,wp.y);
    c*=1.-.72*smoothstep(.61,.8,.55*streaks+.45*crust);
    c=mix(c,oxide,.65*smoothstep(.66,.77,crust));
    vec3 lichen=mix(vec3(.042,.058,.017),vec3(.18,.198,.048),spots);
    float moss=smoothstep(.647,.754,.36*spots+.38*stains+.26*grit+.094*max(0.,nw.y)+.127*exp(-wp.y*3.7));
    ALBEDO=mix(c,lichen,.92*moss);
    ROUGHNESS=.964;
}
"""

func r(a:float,b:float)->float:
    return rng.randf_range(a,b)

func tone(c:Color, k:float)->Color:
    return Color(c.r*k,c.g*k,c.b*k)

func quad(a:Vector3,b:Vector3,c:Vector3,d:Vector3,col:Color):
    var norm=pose.basis*((b-a).cross(c-a)).normalized()
    geo.set_normal(norm)
    geo.set_color(col.srgb_to_linear())
    for v in [a,c,b,a,d,c]:
        geo.add_vertex(pose*v)

func block(p:Vector3,s:Vector3,c:Color,ry:float=0.0,rz:float=0.0):
    var b=Basis.from_euler(Vector3(0,ry,rz))
    var x=b.x*s.x*.5
    var y=b.y*s.y*.5
    var z=b.z*s.z*.5
    quad(p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z,c)
    if s.z<=.012: return
    quad(p+x-y-z,p-x-y-z,p-x+y-z,p+x+y-z,c)
    quad(p+x-y+z,p+x-y-z,p+x+y-z,p+x+y+z,c)
    quad(p-x-y-z,p-x-y+z,p-x+y+z,p-x+y-z,c)
    quad(p-x+y+z,p+x+y+z,p+x+y-z,p-x+y-z,tone(c,1.07))
    quad(p-x-y-z,p+x-y-z,p+x-y+z,p-x-y+z,tone(c,.76))

# Hairline rods and paint do not need end caps or a closed cross-section.
# The stage is viewed from the boulevard, looking along -Z.
func tube(a:Vector3,b:Vector3,rad:float,c:Color,k:int=7):
    var axis=(b-a).normalized()
    var local_z=pose.basis.inverse()*Vector3.BACK
    var u=axis.cross(local_z if abs(axis.dot(local_z.normalized()))<.94 else Vector3.RIGHT).normalized()*rad
    var v=axis.cross(u)
    var distant=pose.origin.z < -12.
    if rad<=.019 or (distant and rad<.08):
        quad(a+u,a-u,b-u,b+u,c)
        return
    if rad<.066:
        quad(a+u,a-u,b-u,b+u,c)
        quad(a+v,a-v,b-v,b+v,c)
        return
    k=mini(k,4 if distant else 7)
    var t=u
    for i in range(1,k+1):
        var f=TAU*i/k
        var w=u*cos(f)+v*sin(f)
        quad(a+t,a+w,b+w,b+t,c)
        if rad>.137: tri(b,b+t,b+w,c)
        t=w

func tri(a:Vector3,b:Vector3,c:Vector3,col:Color):
    geo.set_normal(pose.basis*((b-a).cross(c-a)).normalized())
    geo.set_color(col.srgb_to_linear())
    geo.add_vertex(pose*a)
    geo.add_vertex(pose*c)
    geo.add_vertex(pose*b)

# Small rubble uses a chipped crest and three sloping faces. Reserve profile
# breaks for large rocks by the camera, leaving the buried faces open.
func shard(p:Vector3,sz:Vector3,col:Color):
    var side=Vector3.RIGHT.rotated(Vector3.UP,r(0.,TAU))
    var x=side*sz.x*.62
    var z=side.cross(Vector3.UP)*sz.z*.67
    var y=Vector3.UP*sz.y
    var a=p-x-y*.28
    var b=p+z-y*.35
    var c=p+x+y*.07
    var d=p-z-y*.11
    var peak=p+y*r(.44,.96)+x*.12
    if sz.length()<.155:
        tri(a,b,peak,col)
        tri(b,c,peak,tone(col,.77))
        tri(c,a,peak,tone(col,1.07))
        return
    var crest=peak-x*.58-y*.14
    tri(a,b,crest,col)
    tri(b,peak,crest,tone(col,1.09))
    tri(b,c,peak,tone(col,.78))
    tri(c,d,peak,col)
    tri(d,crest,peak,tone(col,.94))
    tri(d,a,crest,tone(col,.69))

func rubble(p:Vector3,radius:float,height:float,count:int):
    var distant=p.z < -12.
    if distant:
        shard(p+Vector3.UP*height*.36,Vector3(radius*1.74,height,radius*2.3),shade)
    var rocks=clampi(count/6,8,23) if distant else roundi(count*.65)
    for i in rocks:
        var a=r(0,TAU)
        var t=sqrt(r(0,1))
        var size=pow(r(.52 if distant else .21,.98),2.2)*radius*(.68 if distant else .444)
        var q=p+Vector3(cos(a)*t*radius,(1.-t)*height*r(.53,1.),sin(a)*t*radius*1.49)
        var c=mortar.lerp(shade,r(.05,.89)) if i%6!=0 else Color("8c624c")
        shard(q,Vector3(size*r(.65,1.73),size*r(.39,1.02),size*r(.72,1.22)),c)

func vine(p:Vector3,l:float):
    var x=p
    for k in int(l*13.):
        var t=x+Vector3(r(-.061,.062),-.069,r(-.018,.027))
        tube(x,t,.009,green,3)
        var d=Vector3(.086*(1 if k%2==0 else -1),-.134,.031)
        var c=tone(green,r(.74,1.47))
        var mid=x+d*.44
        var w=Vector3(.066,d.x*.42,r(-.042,.038))
        quad(x,mid-w,x+d,mid+w,c)
        x=t

func broken_slab(p:Vector3,rot:Vector3,scale_by:float):
    pose=Transform3D(Basis.from_euler(rot).scaled(Vector3.ONE*scale_by),p)
    var prev=Vector3(-1.62,1.07,.29)
    var back=Vector3.FORWARD*.61
    var distant=p.z < -12.
    var slices=6 if distant else 20
    for i in slices:
        var u=(i+1.)/slices
        var h=1.15+.19*sin(u*9.2)+r(-.082,.073)-maxf(0.,u-.6)*2.44
        var q=Vector3(-1.62+u*3.2,h,r(.266,.31))
        var low=Vector3(prev.x,-.08,prev.z)
        var end=Vector3(q.x,-.08,q.z)
        quad(low,end,q,prev,mortar)
        quad(low+back,prev+back,q+back,end+back,shade)
        quad(prev,q,q+back,prev+back,stone)
        if i==0: quad(prev,prev+back,low+back,low,shade)
        if i==slices-1: quad(end,end+back,q+back,q,mortar)
        if i%3==0:
            var base=q+back*.76
            var tip=base+Vector3(r(-.04,.12),r(.16,.52),.046)
            var bend=tip+Vector3(r(.082,.234),r(-.15,.06),r(-.08,.06))
            tube(base-Vector3.UP*.22,tip,.018,rust,5)
            tube(tip,bend,.018,rust,5)
        for j in (0 if distant else 3):
            shard(q+Vector3(-.076,r(-.018,.042),r(-.57,-.018)),Vector3(r(.043,.197),r(.071,.164),.191),tone(stone,r(.54,1.15)))
        if not distant and i%3==1:
            vine(q+Vector3.BACK*.017,r(.16,.68))
        if not distant and i%4==0:
            var pos=q+Vector3(0,.0,.009)
            for j in 6:
                var next=pos+Vector3(r(-.092,.092),r(-.17,-.063),.0)
                tube(pos,next,.0095,shade,3)
                pos=next
        prev=q
    tube(Vector3(-1.22,1.36,-.19),Vector3(.48,1.29,-.18),.016,rust)
    tube(Vector3(.48,1.29,-.18),Vector3(1.52,.47,-.12),.016,rust)
    # The remains of an ochre-painted caution band.
    if distant:
        block(Vector3(-.59,.691,.314),Vector3(1.94,.123,.01),ochre)
    for i in (0 if distant else 18):
        var x=-1.51+i*.111
        var y=.689+r(-.02,.015)
        block(Vector3(x,y,.312),Vector3(.105,r(.08,.147),.011),ochre,.0,r(-.14,.12))
        if i%4==1: block(Vector3(x,y,.32),Vector3(.169,.146,.012),steel,.0,-.21)
    pose=Transform3D.IDENTITY

func signal_pole(p:Vector3,rot:Vector3):
    pose=Transform3D(Basis.from_euler(rot),p)
    tube(Vector3(0,-.23,0),Vector3.UP*4.64,.084,steel,9)
    tube(Vector3(0,-.15,0),Vector3.UP*.57,.179,rust,9)
    var distant=p.z < -12.
    for i in ([.62,4.19] if distant else [0.,.11,.62,.7,2.11,2.94,3.21,4.19,4.51]):
        tube(Vector3.UP*i,Vector3.UP*(i+.076),.107,ochre)
    var joint=Vector3(0,4.26,.0)
    var arm=Vector3(2.54,4.18,.0)
    tube(joint,arm,.063,steel)
    tube(joint-Vector3.UP*.76,joint+Vector3(.85,-.027,0),.036,rust)
    tube(arm,arm+Vector3.DOWN*.378,.049,steel)
    block(Vector3(.03,1.55,.115),Vector3(.357,.464,.133),steel)
    for i in (0 if distant else 6): block(Vector3(.059,1.612-i*.031,.19),Vector3(.186,.016,.025),mortar)
    var face=Vector3(2.44,3.53,.093)
    block(face,Vector3(1.39,.616,.135),ochre,0,-.129)
    block(face+Vector3.BACK*.071,Vector3(1.31,.532,.12),steel,0,-.129)
    for i in 3:
        var lens=face+Vector3((i-1)*.42,-(i-1)*.054,.126)
        tube(lens,lens+Vector3.BACK*.048,.204,rust,13)
        tube(lens,lens+Vector3.BACK*.056,.165,[Color("33564d"),Color("795b31"),Color("753730")][i],15)
        block(lens+Vector3(0,.183,.12),Vector3(.366,.042,.225),steel,.0,-.125)
    for j in (1 if distant else 3):
        var a=joint+Vector3(0,r(-.11,.23),.07)
        var b=arm+Vector3(-j*.32,0,.072)
        var depth=r(.3,.93)
        var prev=a
        for i in 7:
            var t=(i+1.)/7.
            var q=a.lerp(b,t)+Vector3.DOWN*4.*t*(1.-t)*depth
            tube(prev,q,.012,steel,4)
            prev=q
    if not distant: vine(face+Vector3(-.59,.27,.205),.58)
    pose=Transform3D.IDENTITY

func railing(p:Vector3,rot:Vector3):
    pose=Transform3D(Basis.from_euler(rot),p)
    var distant=p.z < -12.
    for j in 3:
        var root=Vector3(0,0,-1.43*j)
        tube(root,root+Vector3.UP*.96,.054,rust)
        if not distant: block(root,Vector3(.174,.112,.215),steel)
    for y in [.24,.71,.93]:
        var a=Vector3(.0,y,.0)
        var b=Vector3(.0,y,-2.92)
        var prev=a
        var segments=3 if distant else 7
        for k in range(1,segments+1):
            var f=float(k)/segments
            var dent=sin(f*TAU)*.084
            var tip=a.lerp(b,f)+Vector3(dent,-abs(dent)*.8,.0)
            tube(prev,tip,.033,rust)
            if not distant and k%4==1: tube(prev,prev.lerp(tip,.22),.041,ochre)
            prev=tip
        tube(b,b+Vector3(.23,-.17,-.53),.031,rust)
    for i in 16:
        if i%5==1 or (distant and i%2==1): continue
        var a=Vector3(0,.24,-.181*i)
        tube(a,a+Vector3(r(-.09,.14),.47,r(-.07,.07)),.017,steel,4)
    pose=Transform3D.IDENTITY

func build():
    rng.seed=88942
    geo.begin(Mesh.PRIMITIVE_TRIANGLES)
    broken_slab(Vector3(-4.78,.094,-4.8),Vector3(.075,-.367,-.11),1.)
    rubble(Vector3(-4.84,0,-4.),1.37,.49,161)
    rubble(Vector3(-3.83,0,-5.25),.785,.74,81)
    railing(Vector3(-4.66,.116,-1.29),Vector3(.011,.08,-1.19))
    signal_pole(Vector3(-7.47,.0,-8.26),Vector3(-.07,-.29,-.37))
    rubble(Vector3(-7.082,0,-8.527),1.724,.92,137)
    broken_slab(Vector3(-6.96,.317,-10.18),Vector3(.27,-.382,.57),1.71)
    railing(Vector3(-3.87,.0,-8.32),Vector3(.02,.12,-.26))
    railing(Vector3(4.31,.0,-1.26),Vector3(.06,.11,.91))
    rubble(Vector3(3.337,0,-2.57),.648,.32,68)
    for s in [-1.,1.]:
        for k in 8:
            var z=-14.-k*7.44+r(-1.46,1.)
            var pos=Vector3(s*r(7.3,8.79),0,z)
            var h=r(1.52,3.36)
            rubble(pos,2.665,h,139)
            rubble(Vector3(s*4.52,0,z+.61),1.42,.62,58)
            var rot=Vector3(r(-.83,.81),r(-.92,.92),r(-.68,.61))
            broken_slab(pos+Vector3.UP*h*.46,rot,r(1.19,1.75))
            railing(Vector3(s*4.57,.0,z-1.36),rot)
            if k%3==1:
                signal_pole(pos+Vector3(.0,0.,-3.),Vector3(.12,PI if s>0 else .0,s*.36))
            for j in 4:
                var a=pos+Vector3(r(-.96,1.04),.07,r(-1.42,1.42))
                var b=a+Vector3(r(-1.44,1.61),r(.95,h+1.46),r(-.72,.94))
                tube(a,b,r(.029,.085),rust,5)
                tube(b,b+Vector3(.41,-.03,-.29),.033,rust,5)
        for j in 252:
            var q=Vector3(s*r(2.39,5.33),.019,r(-25.,.0))
            var size=r(.052,.141)
            shard(q,Vector3(size,size*.49,size*1.42),shade.lerp(mortar,r(.0,1.)))
    var mesh=MeshInstance3D.new()
    geo.index()
    mesh.mesh=geo.commit()
    var sh=Shader.new()
    sh.code=WEATHER
    var mat=ShaderMaterial.new()
    mat.shader=sh
    mesh.material_override=mat
    add_child(mesh)
    if OS.get_cmdline_user_args().has("--mesh-stats"): print("debris: ",maxi(mesh.mesh.surface_get_array_len(0), mesh.mesh.surface_get_array_index_len(0)) / 3," tri ", mesh.mesh.surface_get_array_len(0), " vtx")
