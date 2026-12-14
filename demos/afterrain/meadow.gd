extends Node3D

# Grass, its mossy root bed, leaves and wildflowers share one wind field.
# UV.x is the bending distance from each root, UV.y selects the plant tissue.
var points:=PackedVector3Array()
var pigment:=PackedColorArray()
var data:=PackedVector2Array()
var rand:=RandomNumberGenerator.new()

const SWAY="""
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
varying float wave;
varying vec2 field;
float hash(vec2 p) {
    vec3 p3=fract(p.xyx*vec3(.1031,.1030,.0973));
    p3+=dot(p3,p3.yzx+33.33);
    return fract((p3.x+p3.y)*p3.z);
}
float noise2(vec2 p) {
    vec2 a=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(hash(a),hash(a+vec2(1.,0.)),f.x),
               mix(hash(a+vec2(0.,1.)),hash(a+vec2(1.,1.)),f.x),f.y);
}
void vertex(){
    field=(MODEL_MATRIX*vec4(VERTEX,1.)).xz;
    float t=TIME;
    float phase=dot(field,vec2(1.83,.95))-t*2.15+1.72*sin(field.y*.67+t*.38);
    float gust=smoothstep(.13,1.,sin(phase));
    float breeze=sin(phase*.66+sin(field.y*3.1+t*2.35));
    float flutter=sin(field.x*6.7+field.y*4.9-t*6.1);
    wave=gust+.2*breeze;
    float lean=.051+.18*gust+.092*breeze+.025*flutter;
    float bend=max(0.,UV.x);
    VERTEX.xz+=vec2(lean,.072*breeze-.11*lean)*bend;
    VERTEX.y-=.44*lean*lean*bend;
    NORMAL=normalize(vec3(.14*flutter,.98,.132+.09*breeze));
}
void fragment(){
    // Procedural clumps share one quad per tuft outside the close strip.
    // UV.x tracks height for the same wind equation as individual blades.
    float vertical=clamp(UV.x/max(.01,COLOR.a),0.,1.);
    float tone=1.;
    if(UV.y>=4.){
        float u=UV.y-4.;
        float sel=7.*u+(u-.5)*(-2.3*vertical*vertical)+.57*vertical;
        float n=fract(floor(sel)*.618+.32);
        float q=vertical/(.56+.44*n);
        float width=.47-.466*q*q;
        if(abs(fract(sel)-.5) > width || q>=1.) discard;
        tone=.73+.38*n;
    }
    float margin=noise2(field*1.32);
    float hue=noise2(field*.47);
    float small=noise2(field*4.7);
    float variation=smoothstep(.11,.88,.58*hue+.42*margin);
    vec3 jade=vec3(.023,.129,.061);
    vec3 green=vec3(.149,.335,.055);
    vec3 ground=mix(jade,green,variation)*(.71+.39*small);
    vec3 lightgreen=mix(vec3(.117,.394,.076),vec3(.479,.636,.079),variation);
    float height=clamp(UV.x/.442,0.,1.);
    vec3 c=mix(ground,lightgreen,height);
    c*=COLOR.rgb*tone;
    c+=vec3(.061,.068,.013)*wave*height;
    float occlusion=mix(.47,1.0,smoothstep(.0,.176,UV.x));
    float dry=smoothstep(.61,.88,hue*.37+margin*.43+.20*small);
    c=mix(c,vec3(.38,.264,.064)*(.41+.76*height),dry*.79);
    if(UV.y>1.5 && UV.y<3.5){
        c=COLOR.rgb;
    } else if(UV.y>.5 && UV.y<1.5) {
        c=mix(ground*.62,COLOR.rgb,.91);
    }
    if(UV.y<-.5) {
        float breakage=noise2(field*13.41);
        if(breakage*.34+margin*.33+UV.x<.26){discard;}
        c=mix(vec3(.071,.063,.036),ground*.62,.21+.65*breakage);
    }
    c*=vec3(.674,.621,.537);
    c=mix(c,vec3(.23,.178,.079)*(.35+.76*height),.24);
    if(UV.y<1.5 || UV.y>=4.){ c*=occlusion; }
    ALBEDO=c;
    EMISSION=c*(UV.y>1.5 ? .145 : .102)+vec3(.002,.007,.008)+height*vec3(.009,.012,.001);
    ROUGHNESS=.96;
}
"""

func r(a:float,b:float)->float:
    return rand.randf_range(a,b)

func point(p:Vector3,c:Color,h:float,k:float):
    points.append(p)
    pigment.append(c)
    data.append(Vector2(h,k))

func blade(a:Vector3,b:Vector3,c:Vector3,col:Color,h:float,kind:float=0.0,h0:float=0.0):
    point(a,col,h0,kind)
    point(b,col,h0,kind)
    point(c,col,h,kind)

func ribbon(a:Vector3,b:Vector3,c:Vector3,d:Vector3,col:Color,lo:float,hi:float,kind:float):
    blade(a,b,c,col,hi,kind,lo)
    blade(c,d,a,col,lo,kind,hi)

func offset(ang:float)->Vector3:
    return Vector3(cos(ang),0,sin(ang))

func patch(p:Vector3,wx:float,wz:float):
    var c=Color(.84,.91,.8)
    var start=p+Vector3(wx,0,0)
    var prev=start
    var m=6 if p.z < -12 else 9
    for j in range(1,m+1):
        var q=p+offset(j*TAU/m)*Vector3(wx,0,wz)*r(.78,1.08)
        if j==m: q=start
        blade(prev,q,p,c,.052,-1.,-.006)
        prev=q

func tuft(p:Vector3,h:float,count:int):
    var rgb=r(.62,1.0)
    var shade=Color(rgb,rgb,rgb)
    var angle=r(0,TAU)
    var tip=offset(angle)*h*.26
    if p.z< -5. or absf(p.x)>4.5 or (count>=6 and rgb<.833):
        var side=offset(r(-.86,.86))*h*r(.52,.86)
        var base=p-Vector3.UP*.017
        var tip_h=h*r(.94,1.29)
        var head=base+tip+Vector3.UP*tip_h
        shade.a=tip_h
        point(base-side,shade,0.,4.)
        point(base+side,shade,0.,5.)
        point(head+side,shade,tip_h,5.)
        point(head+side,shade,tip_h,5.)
        point(head-side,shade,tip_h,4.)
        point(base-side,shade,0.,4.)
        return
    for j in mini(count,5):
        angle+=2.38
        var dir=offset(angle)
        var size=h*r(.57,1.33)
        var at=p+dir*r(.0,.44)*h
        var side=Vector3(dir.z,0,-dir.x)*size*r(.042,.10)
        var drift=dir*r(.17,.96)*size+tip
        var end=at+drift+Vector3.UP*size
        var color=shade if j%3!=0 else Color(rgb,.91,rgb*.65)
        if j==0 and angle<7.: color=Color(.77,.52,.26)
        if p.z < -3 or j>0:
            blade(at-side,at+side,end,color,size)
        else:
            var mid=at+drift*.31+Vector3.UP*size*.697
            ribbon(at-side,at+side,mid+side*.66,mid-side*.66,color,0.,size*.29,0.)
            blade(mid-side*.66,mid+side*.66,end,color,size,0.,size*.29)

func rosette(p:Vector3,h:float):
    var a=r(0,TAU)
    for j in (6 if p.z> -5 else 4):
        a+=2.398
        var dir=offset(a)
        var end=p+(dir*r(.45,1.4)+Vector3.UP*r(.46,1.18))*h
        var mid=p.lerp(end,.53)+Vector3.UP*h*.172
        var wing=dir.cross(Vector3.UP)*r(.101,.261)*h
        var c=Color(.067,.334,.104).lerp(Color(.412,.667,.081),r(.0,.79))
        blade(mid-wing,mid+wing,p,c*.74,.0,1.,h*.31)
        blade(mid-wing,mid+wing,end,c,h,1.,h*.31)
        if p.z > -3.0 and j%2==0:
            ribbon(p-wing*.016,p+wing*.016,mid+wing*.026+Vector3.UP*.001,mid-wing*.026+Vector3.UP*.001,Color(.47,.65,.1),.0,h*.31,1.)

func flower(p:Vector3,h:float,kind:int):
    var lean=offset(r(.0,TAU))*h*r(.076,.52)
    var top=p+lean+Vector3.UP*h
    var side=Vector3.RIGHT*.0045
    var bend=h*.68
    var stalk=Color(.095,.284,.036)
    ribbon(p-side,p+side,top+side,top-side,stalk,.0,bend,1.)
    if p.z< -6.:
        var c=[Color(.89,.83,.71),Color(.875,.421,.051),Color(.335,.251,.68)][kind]
        var size=r(.034,.064)
        var x=Vector3.RIGHT*size
        var y=Vector3.UP*size*(1.45 if kind==2 else .52)+Vector3.BACK*size*.38
        blade(top-x,top+x,top+y,c,bend,2.,bend)
        blade(top-y,top+y,top+Vector3.RIGHT*size*.61,c,bend,2.,bend)
        return
    for j in [-1.,1.]:
        var f=r(.17,.44)
        var root=p.lerp(top,f)
        var tip=root+Vector3(j*.081,.065,.024)
        var v=Vector3(-.014,j*.017,.0)
        var mid=root.lerp(tip,.54)
        blade(mid-v,mid+v,root,stalk,f*bend,1.,f*bend+.024)
        blade(mid-v,mid+v,tip,Color(.244,.5,.038),f*bend+.044,1.,f*bend+.024)
    if kind==2:
        var purple=Color("5355c8").srgb_to_linear()
        var pale=Color("b4a4ff").srgb_to_linear()
        for i in 9:
            var f=i/9.
            var stem=p.lerp(top,.59+.41*f)
            var d=offset(i*2.38)
            var w=.034*(1.2-f*.62)
            var v=Vector3.UP*w
            var outwards=d*w
            var span=d.cross(Vector3.UP)*w*.51
            var a=stem+outwards*.62+v*.37
            var shade=purple.lerp(pale,f*f+.03)
            var k=(.59+.41*f)*bend
            blade(a-span,a+span,stem,shade*.77,k,2.,k)
            blade(a-span,a+span,stem+outwards+v,shade,k,2.,k)

        return
    var up=Vector3(r(-.91,.91),r(.19,1.),r(-.23,.95)).normalized()
    var u=up.cross(Vector3.UP).normalized()
    var v=up.cross(u)
    var col=Color(.984,.926,.817) if kind==0 else Color(.938,.48,.038)
    col=col.lerp(Color(.51,.314,.114),pow(r(.0,.85),4.))
    var disk=Color(1.,.489,.016) if kind==0 else Color(.654,.207,.018)
    var petals=rand.randi_range(7,10) if kind==0 else rand.randi_range(5,7)
    var rad=r(.026,.058)
    var spin=r(.0,TAU)
    var center=top+up*rad*.15
    for j in petals:
        var a=spin+TAU*j/petals+r(-.062,.062)
        var d=(u*cos(a)+v*sin(a))*rad*r(.83,1.11)
        var w=up.cross(d)*(.177 if kind==0 else .282)
        var m=top+d*.62+up*rad*r(.012,.186)
        blade(m+w,m-w,top,col*r(.67,.93),bend,2.,bend)
        var tip=top+d+up*rad*r(-.123,.393)
        blade(m-w,m+w,tip+d*.086,col,bend,2.,bend)
        blade(center+d*.27+w*.54,center+d*.27-w*.54,center+up*rad*.19,disk,bend,2.,bend)

func drift(x:float,z:float,w:float,d:float,h:float,n:int,k:int):
    var p=Vector3(x,.023,z)
    patch(p,w*.84,d*.83)
    var count=clampi(int(w*d*37.),10,44) if z> -7. else 8
    for i in count:
        var at=p+offset(r(0,TAU))*Vector3(w,0,d)*sqrt(r(0,1))
        tuft(at,h*r(.43,1.1),9)
        if i%7==1 and z> -9.:
            rosette(at,h*r(.59,.92))
    for j in (n if z> -7 else mini(n,10)):
        var off=offset(r(0.,TAU))*Vector3(w,0,d)*sqrt(r(0.,1.))
        flower(p+off,h*r(1.05,1.89)*(1.28 if k==2 else 1.),k)

# Frond curvature and its pairs of leaflets share a single centreline. Store
# distance along each arch, rather than height, so tips droop in the breeze.
func fern(p:Vector3,size:float):
    var a=r(0.,TAU)
    var cool=Color(.024,.133,.092).lerp(Color(.071,.205,.061),r(0.,1.))
    var sun=cool.lerp(Color(.39,.57,.098),r(.28,.73))
    var dry=rand.randf()<.12
    if dry:
        cool=Color(.164,.086,.028)
        sun=Color(.492,.329,.092)
    for frond in rand.randi_range(4,6):
        a+=2.399+r(-.18,.18)
        var dir=offset(a)
        var side=dir.cross(Vector3.UP)
        var span=size*r(.65,1.32)
        var reach=r(.48,1.03)
        var lift=r(.77,1.12)
        var bend=r(-.23,.25)
        var prev=p
        var old=.0
        var pieces=9 if p.z> -3. else 6
        var roll=r(-.46,.46)
        var across=(side+Vector3.UP*roll).normalized()
        for k in range(1,pieces+1):
            var t=float(k)/pieces
            var h=span*t*.46
            var q=p+(dir*reach*t+Vector3.UP*lift*(1.41*t-1.04*t*t)+side*bend*t*t)*span
            var radius=side*span*.009*(1.12-t*.76)
            var stem=cool.lerp(sun,t*.81)
            ribbon(prev-radius,prev+radius,q+radius,q-radius,stem*1.19,old,h,1.)
            if t>.21:
                var tangent=(q-prev).normalized()
                for sign_x in [-1.,1.]:
                    var width=span*(.139+.035*lift)*pow(sin(t*PI*.98),.72)*r(.72,1.03)
                    var tip=q+(across*sign_x+tangent*(.37+t*t)+Vector3.UP*r(-.22,.34))*width
                    var mid=q.lerp(tip,.44)+Vector3.UP*width*.113
                    var leaf_width=tangent*width*r(.149,.264)
                    var hue=stem*r(.76,1.19)
                    blade(mid-leaf_width,mid+leaf_width,q,hue*.72,h,1.,h+.007)
                    blade(mid-leaf_width,mid+leaf_width,tip,hue*1.11,h+.019,1.,h+.007)
            old=h
            prev=q

func rush(p:Vector3,h:float):
    var tawny=Color(.57,.346,.133).lerp(Color(.819,.677,.356),r(.0,1.))
    var root=Color(.161,.179,.044)
    var dir=offset(r(.0,TAU))
    var side=Vector3.RIGHT*h*.004
    var prev=p
    for i in range(1,8):
        var t=i/7.
        var q=p+(Vector3.UP*(t-.18*t*t)+dir*t*t*.34)*h
        var c=root.lerp(tawny,t*t)
        ribbon(prev-side,prev+side,q+side,q-side,c,h*(t-1./7.)*.71,h*t*.71,1.)
        if i>=5:
            for s in [-1.,1.]:
                var d=offset(i*.7)*s
                var w=Vector3.RIGHT*h*.009
                var f=q+(Vector3.UP*.054+d*r(.029,.078))*h
                var m=q.lerp(f,.62)
                blade(m-w,m+w,q,tawny*r(.58,.94),h*t*.71,2.,h*t*.71)
                blade(m-w,m+w,f,tawny,h*t*.71,2.,h*t*.71)
        prev=q

func litter(p:Vector3,size:float):
    var d=offset(r(0,TAU))*size
    var w=d.cross(Vector3.UP)*r(.18,.32)
    var c=Color(.083,.056,.022).lerp(Color(.411,.214,.039),r(.0,1.))
    var a=p+d*.37
    var ridge=a+Vector3.UP*size*.109
    for s in [-1.,1.]:
        blade(p,a+w*s,ridge,c*.62,0.,2.)
        blade(ridge,a+w*s,p+d+Vector3.UP*.008,c,0.,2.)

func verge(s:float):
    for j in 72:
        var z=-.32*j+r(-.26,.25)
        var bound=2.88+.31*sin(z*1.64+s)+.28*cos(z*.67)
        var root=Vector3(s*(bound+r(-.085,1.44)),.015,z)
        var h=r(.085,.192)
        for k in (3 if z> -6. else 2):
            var q=root+offset(r(0,TAU))*r(.009,.36)
            tuft(q,h*r(.59,1.26),7)
            if k==1 and j%3==0: rosette(q,h*.75)
        if j%5==0 and z> -13.:
            fern(root,r(.49,.88))
        elif j%4==0 and z> -9.:
            for i in rand.randi_range(3,6):
                rush(root+offset(r(0.,TAU))*r(.008,.244),r(.32,.81))
        for k in (4 if z> -6 else 1):
            var x=bound-r(.22,1.2)
            var point_at=Vector3(s*x,r(.016,.028),z+r(-.28,.28))
            litter(point_at,r(.042,.118))
            if k%3==0: tuft(point_at,r(.036,.079),4)
        if j%24==23: flush()
    flush()

func flush():
    if points.is_empty(): return
    var array=[]
    array.resize(Mesh.ARRAY_MAX)
    array[Mesh.ARRAY_VERTEX]=points
    array[Mesh.ARRAY_COLOR]=pigment
    array[Mesh.ARRAY_TEX_UV]=data
    var mesh=ArrayMesh.new()
    mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,array)
    var obj=MeshInstance3D.new()
    obj.mesh=mesh
    obj.material_override=mat
    obj.extra_cull_margin=.66
    obj.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    add_child(obj)
    points=PackedVector3Array()
    pigment=PackedColorArray()
    data=PackedVector2Array()

var mat:=ShaderMaterial.new()
func build():
    var shader=Shader.new()
    shader.code=SWAY
    mat.shader=shader
    rand.seed=361739
    for sign_x in [-1.,1.]: verge(sign_x)
    rand.seed=31763
    for s in [-1.,1.]:
        for section in 6:
            var near=section<2
            var density=[396,246,174,125,95,60][section]
            var z0=3.-section*10.
            for i in 13:
                var z=z0-i*.82
                var edge=3.95+.46*sin(z*.95+s)+.34*sin(z*1.8)
                patch(Vector3(s*(edge+11.)*.5,r(.011,.024),z),(11.-edge)*.556,r(.94,1.62))
            for j in density:
                var z=z0-r(0.,10.)
                var edge=3.95+.46*sin(z*.95+s)+.34*sin(z*1.8)
                var at=Vector3(s*lerpf(edge,11.,pow(r(.0,1.),1.59)),.018,z)
                var h=r(.18,.438)*(.86+.21*cos(at.x*2.+z*1.35))
                tuft(at,h,8 if near else 6)
                if j%15==0 and near:
                    rosette(at,h*.85)
            for j in (5 if near else 2):
                drift(s*r(3.91,5.5),z0-r(.0,10.),r(.39,.83),r(.51,1.48),r(.19,.39),rand.randi_range(9,24),j%3)
            flush()
    drift(2.94,-.71,.74,.83,.254,19,0)
    drift(2.56,-1.79,.38,.61,.314,12,2)
    fern(Vector3(2.61,.021,-.43),.74)
    fern(Vector3(-2.28,.021,-1.27),.77)
    fern(Vector3(-2.04,.024,-1.55),.45)
    fern(Vector3(2.65,.023,-1.75),.5)
    fern(Vector3(2.77,.021,-4.18),.73)
    drift(3.09,-1.62,.38,.55,.193,19,1)
    drift(2.31,-.68,.222,.317,.147,6,1)
    drift(-2.28,-1.69,.54,.89,.278,18,0)
    drift(-2.68,-1.38,.423,.76,.302,15,2)
    drift(-2.52,-2.74,.44,.87,.225,17,1)
    drift(-3.16,-3.95,.59,1.23,.279,21,0)
    drift(3.19,-5.63,.61,1.17,.29,23,0)
    drift(3.55,-6.27,.58,.86,.331,13,2)
    flush()
    for j in range(12):
        var side=1. if j%2==0 else -1.
        drift(r(2.82,3.64)*side,-7.-j*1.71,r(.28,.71),r(.55,1.31),r(.16,.32),13,j%3)
    for pos in [Vector3(1.54,.021,-.46),Vector3(-1.17,.021,-1.89),Vector3(2.1,.021,-3.61),Vector3(-2.16,.021,-5.47),Vector3(.97,.021,-8.81)]:
        for j in 6:
            var at=pos+Vector3(j*.056,0,j*.039+r(-.07,.07))
            tuft(at,r(.037,.124),7)
            if j==2: flower(at,.142,0)
    flush()
    for s in [-1.,1.]:
        for group in 10:
            var rock=Vector3(s*r(4.92,9.12),0.,r(-49.,-.28))
            for i in 3:
                var radius=r(.28,.84)/(i+1.)
                var center=rock+offset(r(0.,TAU))*i*.39
                var height=radius*r(.54,1.21)
                var peak=center+Vector3.UP*height
                var axis=Vector3(1.,1.,r(.54,1.46))
                var base=center+Vector3.RIGHT*radius
                var rim=peak+Vector3.RIGHT*radius*.59-Vector3.UP*height*.1
                var bottom=base
                var top=rim
                for k in range(1,8):
                    var dir=offset(TAU*k/7.)*axis*radius
                    var low=bottom if k==7 else center+dir*r(.88,1.19)
                    var high=top if k==7 else peak+dir*r(.51,.79)-Vector3.UP*height*r(.11,.31)
                    ribbon(base,low,high,rim,Color(.23,.255,.212)*r(.5,1.17),0.,0.,2.)
                    blade(rim,high,peak,Color(.38,.403,.304)*r(.73,1.08),0.,2.)
                    base=low
                    rim=high
    flush()
    if OS.get_cmdline_user_args().has("--botany-stats"):
        var triangles:=0
        for child in get_children():
            if child is MeshInstance3D:
                triangles+=child.mesh.surface_get_array_len(0)/3
            if child is MultiMeshInstance3D:
                triangles+=child.multimesh.instance_count*child.multimesh.mesh.surface_get_array_len(0)/3
        print("meadow triangles ",triangles)
