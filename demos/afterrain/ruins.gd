extends Node3D

# City blocks. The near curtain walls use inset panes, chipped spandrels and
# exposed beams, with a coarser stepped silhouette beyond the boulevard.
const CEMENT := Color("a59f94")
const EDGE := Color("c4beb0")
const IRON := Color("514c48")
const RUST := Color("805138")
const SHADE := Color("33343a")
const GLASS := Color("3f505b")
const FOLIAGE := [Color("254135"), Color("435836"), Color("637d3c"), Color("8f9e46"), Color("a7aa4b")]
var rng := RandomNumberGenerator.new()
var tilt:=Basis.IDENTITY
var hinge:=Vector3.ZERO
var batches := [[], [], [], [], [], [], [], []]
var quad:=QuadMesh.new()
var tris:=0
var materials := []
var box_mesh := BoxMesh.new()


const WEATHER := """
shader_type spatial;

uniform sampler2D masonry : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool has_masonry = false;
varying vec3 wp;
varying vec3 wn;

float hash(vec2 st) {
    vec3 p = fract(vec3(st.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}
float noise2(vec2 st) {
    vec2 uv = fract(st);
    vec2 i = floor(st);
    uv = uv*uv*(3.0-2.0*uv);
    return mix(mix(hash(i),hash(i+vec2(1.,0.)),uv.x),mix(hash(i+vec2(0.,1.)),hash(i+1.),uv.x),uv.y);
}
void vertex(){
    wp=(MODEL_MATRIX * vec4(VERTEX,1.0)).xyz;
    wn=normalize(MODEL_NORMAL_MATRIX * NORMAL);
}
void fragment(){
    vec2 p=vec2(abs(wn.z)>.68 ? wp.x : wp.z,wp.y);
    vec3 axis=pow(abs(wn),vec3(6.0));
    axis/=max(dot(axis,vec3(1.)),.001);
    vec3 tex=vec3(.38);
    if(has_masonry){
        vec3 uv=wp*.235;
        tex=texture(masonry,uv.zy).rgb*axis.x+texture(masonry,uv.xz).rgb*axis.y+texture(masonry,uv.xy).rgb*axis.z;
    }
    float pigment=dot(tex,vec3(.25,.6,.15));
    float n=noise2(p*1.5)*.68+noise2(p*7.)*.32;
    float soot=noise2(p*vec2(.46,.26))*.73+noise2(p*vec2(1.3,.93))*.27;
    float runoff=noise2(p*vec2(3.,.29))*.55+noise2(p*vec2(31.,.34))*.27+noise2(p*vec2(8.,1.1))*.18;
    float crust=smoothstep(.54,.75,runoff*.7+soot*.3+.09*(n-.5));
    float wet=smoothstep(.36,.84,soot*.65+runoff*.35+(.4-pigment)*.5);
    float moss=smoothstep(.54,.74,soot+.15*(runoff-.4)+(.39-pigment)*.36+.07*wn.y);
    float base=1.-smoothstep(.2,2.84,wp.y);
    vec3 concrete=mix(COLOR.rgb*vec3(.945,.976,1.03),COLOR.rgb*tex*2.76,.77);
    concrete*=1.16-.33*base-.41*wet;
    concrete=mix(concrete,concrete*vec3(.53,.64,.36),moss*.87);
    concrete=mix(concrete,concrete*vec3(.64,.36,.21),crust*.86);
    ALBEDO=concrete;
    ROUGHNESS=mix(.85,.51,wet);
    NORMAL=normalize(NORMAL+clamp(dFdx(pigment)*.63,-.14,.14)*vec3(1.,0.,.1)+clamp(dFdy(pigment)*.63,-.14,.14)*vec3(0.,1.,.1));
}
"""

const WINDOW := """
shader_type spatial;
varying vec3 pos;
varying vec3 ctr;
void vertex(){
    pos=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    ctr=MODEL_MATRIX[3].xyz;
}
float h(vec2 p){
    vec3 q=fract(vec3(p.xyx)*.1031);
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
void fragment(){
    float seed=h(ctr.xz+ctr.yy);
    vec2 q=UV-vec2(.23+seed*.47,.24+h(ctr.zy)*.48);
    float angle=atan(q.y,q.x);
    float a=angle*4.4563;
    float cut=length(q)-mix(.25,.51,seed)-.18*mix(h(vec2(floor(a),seed)),h(vec2(floor(a)+1.,seed)),fract(a));
    float glint=0.;
    if(COLOR.a<.75) {
        if(cut<.0) discard;
        glint=1.-smoothstep(.002,.008,cut);
        glint+=.34*(1.-smoothstep(.002,.021,abs(sin(14.*angle+seed))))*(1.-smoothstep(.015,.18,cut));
    }
    vec3 ray=(INV_VIEW_MATRIX*vec4(reflect(-VIEW,NORMAL),0.)).xyz;
    vec3 sky=mix(vec3(.043,.06,.068),vec3(.27,.37,.49),smoothstep(-.18,.64,ray.y));
    float wall=step(ray.y,.18+.55*h(vec2(floor((ray.z+ray.x)*11.),.38)));
    sky*=1.-wall*.74;
    float grime=smoothstep(.33,.53,max(abs(UV.x-.5),abs(UV.y-.5)));
    ALBEDO=COLOR.rgb*(1.-grime*.56);
    EMISSION=sky*(.18+seed*.36)*COLOR.a*(1.-grime*.71)+vec3(.42,.56,.62)*glint;
    ROUGHNESS=COLOR.a>.75 ? .21+grime*.49 : .88;
    METALLIC=COLOR.a>.75 ? .37 : 0.;
}
"""


func r(a:float,b:float) -> float:
    return rng.randf_range(a,b)

func shade(col:Color,k:float) -> Color:
    return Color(col.r*k,col.g*k,col.b*k)

func b(p:Vector3,s:Vector3,c:Color,mat:int=0,rot:Basis=Basis.IDENTITY):
    if mat==1 and s.z<=.18 and s.x*s.y<.73:
        # Flat trim is a two-sided face. All volume remains on deep sections.
        mat=6
        p+=rot.z*s.z*.43
        s.z=1.
    batches[mat].append([Transform3D(tilt*rot*Basis.from_scale(s),hinge+tilt*(p-hinge)),c.srgb_to_linear()])

func rod(v:Vector3,w:Vector3,d:float,color:Color):
    # A thin brace is a two-sided ribbon facing the center of the avenue.
    var side:=(w-v).normalized()
    var eye:=tilt.inverse()*(Vector3(0,4,2)-hinge)+hinge-(v+w)*.5
    var up:=eye.cross(side).normalized()
    if up.is_zero_approx(): return
    b((v+w)*.5,Vector3(v.distance_to(w),d,1.),color,6,Basis(side,up,side.cross(up)))

func flush(label:String):
    for i in range(batches.size()):
        var batch:Array=batches[i]
        if batch.is_empty():
            continue
        var mm:=MultiMesh.new()
        mm.transform_format=MultiMesh.TRANSFORM_3D
        mm.use_colors=true
        mm.mesh=[box_mesh,box_mesh,quad,quad,tube,quad,quad,box_mesh][i]
        if DisplayServer.get_name()=="headless":
            tris+=int(mm.mesh.get_faces().size()/3.0)*batch.size()
        mm.instance_count=batch.size()
        for j in batch.size():
            mm.set_instance_transform(j,batch[j][0])
            mm.set_instance_color(j,batch[j][1])
        var inst:=MultiMeshInstance3D.new()
        inst.name=label+str(i)
        inst.multimesh=mm
        inst.material_override=materials[i]
        if i in [2,3,5,6] or label=="Skyline":
            inst.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        if i in [3,5,6] and label!="Skyline":
            inst.visibility_range_end=96.
            inst.visibility_range_end_margin=4.
        add_child(inst)
        batch.clear()

func ivy(top:Vector3,side:Vector3,normal:Vector3,length:float,width:float):
    for stem in range(4):
        var offset:=r(-width,width)
        var extent:=length*r(.38,1.2)*(1.-absf(offset)*.35/width)
        var p:=top+side*offset+normal*r(.08,.26)
        var sway:=r(0,6.28)
        var count:=maxi(3,int(extent/.22))
        for i in range(count):
            var t:=float(i)/count
            var w:=.28*(1.15-t*.77)
            var nx:=p+Vector3.DOWN*.22+side*(sin(sway+t*16.)*.036+r(-.045,.045))+normal*r(-.029,.029)
            if i%2==0:
                rod(p+Vector3.UP*.025,nx+Vector3.DOWN*.17,.026,Color("555427"))
            for k in range(1):
                var pos:=nx+side*r(-w,w)+normal*r(0.,.15)
                var color:Color=FOLIAGE[rng.randi_range(0,4)]
                var rotation:=Basis(side,UP,normal)*Basis.from_euler(Vector3(r(-.8,.8),r(-1.06,1.06),r(-1.1,1.1)))
                b(pos,Vector3(w*r(1.45,2.4),w*r(1.96,3.25),1.),shade(color,r(.88,1.23)),5,rotation)
            p=nx


const DOWN:=Vector3.DOWN
const UP:=Vector3.UP

var family:=0
var wall_tone:=CEMENT
var trim_color:=EDGE
var tube:=CylinderMesh.new()


func pipe(a:Vector3,z:Vector3,size:float,col:Color):
    var up:=(z-a).normalized()
    var side:=up.cross(Vector3.BACK if absf(up.z)<.95 else Vector3.RIGHT).normalized()
    b((a+z)*.5,Vector3(size,a.distance_to(z),size),col,4,Basis(side,up,side.cross(up)))

func condenser(pos:Vector3,axis:Vector3,outward:Vector3,frame:Basis,k:float):
    var p:=pos+outward*.37*k
    b(p,Vector3(1.19,.84,.61)*k,Color("998f7d"),0,frame)
    b(p+UP*.443*k,Vector3(1.25,.08,.66)*k,EDGE,0,frame)
    var fan:=p+(outward*.318-axis*.163)*k
    pipe(fan-outward*.04*k,fan+outward*.026*k,.696*k,Color("24292b"))
    pipe(fan,fan+outward*.054*k,.147*k,IRON)
    for i in range(-5,6):
        var t:=fan+outward*.064*k+axis*(i*.057*k)
        rod(t-UP*.32*k,t+UP*.32*k,.018*k,Color("959289"))
    for i in range(5):
        b(p+(outward*.317+axis*.373+UP*(i*.1-.23))*k,Vector3(.25,.044,.042)*k,IRON,1,frame)
    for m in [-.41,.41]:
        var q:Vector3=p+axis*m*k-UP*.469*k
        rod(q-outward*.36*k,q+outward*.33*k,.061*k,RUST)

func plumbing(c:Vector3,axis:Vector3,outward:Vector3,frame:Basis,h:float):
    var p:=c+outward*.44
    for j in range(3):
        var a:=p+axis*(j*.17)+UP*.49
        var size:=.14 if j==0 else .072
        var top:=a+UP*(h-.62)
        pipe(a,top,size,shade(RUST,.76 if j==0 else .55))
        pipe(a,a-outward*.42,size,IRON)
        for i in range(int(h/1.62)):
            var q:=a+UP*i*1.62
            pipe(q,q+UP*.074,size*1.35,Color("403831"))
    for k in range(int(h/3.25)):
        var q:=p+UP*(k*3.25+.62)+axis*.16
        b(q+outward*.126,Vector3(.68,.084,.055),Color("958779"),1,frame)
        if k%3==1:
            condenser(q+axis*1.05-outward*.435,axis,outward,frame,.94)
        if k%2==0:
            var a:=q+axis*.24
            for j in range(9):
                var z:=a+axis*.32+UP*((j-4)*.12)
                rod(a,z,.024,SHADE)
                a=z

# Broken directory plates from a disused municipal transit district.
func marker(pos:Vector3,axis:Vector3,outward:Vector3,frame:Basis,digit:int):
    var p:=pos+outward*.43+UP*.42
    var enamel:=[Color("376368"),Color("975741"),Color("405059")][family] as Color
    b(p,Vector3(2.76,.83,.13),enamel,0,frame)
    b(p+outward*.07+UP*.366,Vector3(2.79,.032,.032),IRON,1,frame)
    b(p+outward*.071-UP*.394,Vector3(2.77,.042,.024),RUST,1,frame)
    var origin:=p+outward*.08-axis*.982
    for j in range(2):
        var q:=origin+axis*.438*j
        var code:=119 if j==0 else int([93,107,46,107,123,37,127,111][digit%8])
        for i in range(7):
            if code&(1<<i):
                var vert:=i in [1,2,4,5]
                var x:float=[0.,-.145,.145,0.,-.145,.145,0.][i]
                var y:float=[.287,.14,.14,0.,-.14,-.14,-.287][i]
                b(q+axis*x+UP*y,Vector3(.058,.29,.022) if vert else Vector3(.346,.058,.022),Color("dcc493"),0,frame)
    for i in range(4):
        var q:=p+outward*.075+axis*.496+UP*(.206-i*.13)
        b(q,Vector3(r(.79,1.38),.041,.02),shade(EDGE,.86),0,frame)
    for i in range(14):
        b(p+outward*.101+axis*r(-1.3,1.3)+UP*r(-.34,.34),Vector3(r(.02,.18),r(.023,.082),.011),shade(IRON,.84),1,frame)


# A twig silhouette with two lateral lobes and a drooping central leaf.
const LEAF_CARD := """
shader_type spatial;
render_mode cull_disabled;
void fragment() {
    vec2 q=UV*2.-1.;
    q.x=abs(q.x);
    float long_tip=abs(q.y-.14)*.91+.99*q.x+.18*q.y;
    float side=abs(q.x-.53)*.77+abs(q.y+.35-q.x*.39)*.98;
    if (min(long_tip-.59,side-.38)>0.) discard;
    if(!FRONT_FACING) NORMAL=-NORMAL;
    ALBEDO=COLOR.rgb*(1.12-.38*UV.y+.16*step(.52,q.x));
    ROUGHNESS=.95;
}
"""
# Structural bays on distant slabs use the object's own coordinates; dimensions
# from the instance transform keep real floor spacing on slumped buildings.
const FAR_FACE := """
shader_type spatial;
varying vec2 p;
varying float cap;
varying float phase;
void vertex() {
    vec3 dim=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    vec3 local=(VERTEX+.5)*dim;
    p=vec2(abs(NORMAL.z)>.5?local.x:local.z,local.y);
    cap=abs(NORMAL.y);
    phase=dot(MODEL_MATRIX[3].xyz,vec3(.332,.744,.123));
}
float rnd(vec2 v){
    vec3 h=fract(v.xyx*vec3(.1101,.1143,.1327));
    h+=dot(h,h.zxy+18.46);
    return fract((h.x+h.y)*h.z);
}
void fragment() {
    vec2 tile=p/vec2(3.48,3.25);
    vec2 uv=fract(tile);
    vec2 cell=floor(tile)+floor(phase*7.);
    float ruin=rnd(cell);
    float pane=rnd(cell+vec2(.5,floor(uv.x*3.)));
    float age=rnd(floor(p*vec2(6.27,.78))+floor(phase));
    float jag=rnd(floor(p*7.82));
    float ledge=rnd(floor(vec2(p.x*.41,phase)));
    float erosion=sin(p.y*1.7+phase)+sin(p.x*2.2)+age*.88+jag*.42;
    if(cap<.5 && ruin>.766 && erosion>.91 && abs(uv.y-.55)<.28+.05*jag){discard;}
    float margins=min(min(uv.x,1.-uv.x)-.054,min(uv.y-.26,.88-uv.y));
    float span=max(.007,fwidth(tile.x)+fwidth(tile.y));
    float glass=smoothstep(-.45*span,.45*span,margins)*(1.-cap);
    float bars=min(abs(fract(uv.x*3.+.5)-.5)/3.,abs(.715-uv.y));
    glass*=.46+.54*smoothstep(.0,.032,bars);
    float drip=.065*cos(p.x*14.+phase)+.11*sin(p.x*.77+phase+sin(p.y*.82))+.033*sin(p.x*46.);
    vec3 wall=COLOR.rgb*(.7+.43*ruin+drip);
    wall*=1.-.33*smoothstep(.07,.28,uv.y)*(1.-glass)*(1.-cap);
    vec3 pane_col=mix(vec3(.019,.023,.027),vec3(.097,.149,.177),step(.33,ruin)*pane);
    float wear=smoothstep(.39,.75,age*.51+.26*jag+.23*ruin);
    wall*=mix(vec3(1.07,1.05,.94),vec3(.29,.26,.192),wear);
    vec3 c=mix(wall,pane_col,glass);
    float ivy=smoothstep(.72,.86,.61*ledge+.17*age+.11*jag+.11*sin(p.y*1.14+phase));
    c=mix(c,vec3(.092,.138,.05)*(.82+jag),ivy);
    ALBEDO=c;
    EMISSION=(vec3(.147,.189,.215)*smoothstep(.65,.97,pane)*step(ruin,.52)*(.5+.5*uv.y)+vec3(.088,.082,.075)*step(.8,age)*step(ruin,.084))*glass;
    ROUGHNESS=1.-.54*glass*pane;
}
"""

func surface(code:String)->ShaderMaterial:
    var mat:=ShaderMaterial.new()
    mat.shader=Shader.new()
    mat.shader.code=code
    return mat

func district_block(base:Vector3,w:float,d:float,n:int,split:int,lean:float):
    var out:=Vector3.LEFT*signf(base.x)
    var front:=Vector3.BACK
    var street:=base.z> -65.
    for k in n:
        tilt=Basis.IDENTITY if k<split else Basis.from_euler(Vector3(lean*.43,lean*.19,lean))
        var c:=base+UP*(3.25*k)
        var bite:=r(.66,2.32) if k==split or k==n-1 or r(0.,1.)<.21 else 0.
        var offset:=(front+out)*bite*.5
        b(c+UP*1.62-offset,Vector3(w-bite,3.22,d-bite),shade(wall_tone,r(.85,1.02)),7)
        b(c-DOWN*.04-offset*.38,Vector3(w+.32-bite*.41,.22,d+.32-bite*.41),wall_tone,0)
        if bite>.0:
            var lurch:=Basis(front,signf(base.x)*r(.26,.68))
            var edge:=c+front*d*.48+out*(w*.5-1.2)
            b(edge+UP*.68,Vector3(3.46,.29,2.31),CEMENT,0,lurch)
            for j in range(3):
                var a:=edge+UP*r(.05,.93)+out*r(-1.3,1.24)
                rod(a,a+out*.44+front*.59+DOWN*r(.33,1.21),.057,RUST)
        if base.z > -105. and absf(base.x)<27. and k>=1:
            # Sparse balconies and twisted facade sections at the skyline break.
            var save_state=rng.state
            var cliff:=c+front*(d*.5-bite+.28)
            var left:=cliff+out*(w*.5-bite)
            var flip=1. if k%2 else -1.
            var broken:=Basis(Vector3.BACK,flip*r(.26,.86))
            if k%2 or bite>0.1:
                var p:=left-out*.64
                b(p+front*.68,Vector3(3.55,.31,2.24),CEMENT,0,broken)
                for l in range(6):
                    var root=p+front*r(.67,1.49)+Vector3.RIGHT*r(-1.72,1.71)
                    rod(root,root+front*.42+DOWN*r(.25,2.25)+out*r(-.37,.37),r(.041,.115),RUST)
            if k%3==0:
                var edge:=cliff-out*1.11
                gallery(edge,Vector3.RIGHT,front,Basis.IDENTITY,w*.42)
                for j in range(3):
                    var pt=edge+front*1.28+Vector3.RIGHT*r(-1.51,1.43)
                    for l in range(11):
                        var tip:Vector3=pt+Vector3(r(-.13,.15),-.391,r(-.12,.12))
                        b(tip,Vector3(.67-.033*l,.91-.05*l,1.),FOLIAGE[rng.randi_range(1,4)],3,Basis(Vector3.BACK,r(-.86,.81)))
                        pt=tip
            if k==n-1:
                for j in range(11):
                    var a:=cliff+UP*3.25+Vector3.RIGHT*r(-.46*w,.46*w)
                    rod(a,a+UP*r(.41,3.23)+out*r(-.78,.91),r(.066,.15),IRON)
            rng.state=save_state
        if street and k%3==1:
            var join:=c+front*(d*.5+.26)-out*r(.23,3.63)
            gallery(join,Vector3.RIGHT,front,Basis.IDENTITY,3.2)
            ivy(join+front*1.31,Vector3.RIGHT,front,4.12,1.15)
        if k==n-1:
            b(c+UP*3.24,Vector3(w-1.1,.29,d-1.48),CEMENT,0)
            b(c+UP*4.62,Vector3(w*.42,2.92,d*.4),wall_tone,0)
            for j in range(7):
                var a:=c+Vector3(r(-w*.39,w*.39),3.27,r(-d*.39,d*.39))
                var peak:=a+UP*r(2.12,6.29)
                rod(a,peak,.106,IRON)
                rod(peak+Vector3.RIGHT*.91,peak-Vector3.RIGHT*.91,.096,RUST)
    tilt=Basis.IDENTITY
    flush("Midtown")

func interior(c:Vector3,axis:Vector3,n:Vector3,frame:Basis,w:float,near:bool):
    # Open corners reveal a dark broken corridor behind the front structural line.
    var center:=c-n*1.22
    b(center+UP*2.88,Vector3(w,.23,1.64),shade(CEMENT,.52),0,frame)
    b(center+axis*(w*.36)+UP*1.19,Vector3(.129,2.36,1.89),shade(wall_tone,.5),0,frame)
    b(center+UP*.14,Vector3(w*.8,.158,1.62),shade(IRON,.67),1,frame)
    if near:
        for j in range(3):
            var pos:=center+UP*2.61+axis*.16*j
            pipe(pos-axis*w*.43,pos+axis*w*.31,.092,shade(RUST,.75))
        for j in range(6):
            var p:=center+UP*.27+axis*r(-w*.46,w*.44)+n*r(.44,.96)
            var f:=frame*Basis(Vector3.BACK,r(-.64,.64))
            b(p,Vector3(r(.37,.96),r(.16,.37),.78),shade(CEMENT,r(.54,.97)),0,f)
        var edge:=c+UP*2.96
        for j in range(7):
            var start:=edge+axis*(j-3)*.39
            var tilt_vec:=DOWN*r(.12,.65)+n*r(-.26,.23)
            rod(start,start+tilt_vec,.042,IRON)
            rod(start+tilt_vec,start+tilt_vec+axis*.135+tilt_vec*.33,.039,RUST)

func panes(c:Vector3,axis:Vector3,normal:Vector3,frame:Basis,w:float,gap:float,band:float,near:bool):
    var divisions:=4 if family==2 else 3
    var step:=w/divisions
    var continuous:=r(0.,1.)
    var top:=c+UP*(band+gap)-normal*.043
    var lintel:=top-UP*(gap*.26)
    var shade_color:=Color("2e3c3c") if family==1 else Color("504d46")
    for j in divisions:
        var mid:=top+axis*((j+.5)*step-w*.5)-UP*gap*.5-normal*.073
        var intact:=r(0.,1.)*.57+continuous*.43>.49
        if intact or near and r(0.,1.)<.7:
            var tone:=GLASS.lerp(Color("8398a3"),r(-.38,.32))
            tone.a=1. if intact else .26
            b(mid,Vector3(step-.057,gap-.034,.036),tone,2,frame)
        if j<divisions-1:
            b(mid+axis*step*.5,Vector3(.054,gap,.143),shade_color,1,frame)
            if near:
                b(mid+axis*step*.5+normal*.077,Vector3(.014,gap,.022),Color("948b7b"),1,frame)
    b(lintel,Vector3(w,.048,.132),shade_color,1,frame)
    if near:
        b(top,Vector3(w,.062,.23),shade_color,1,frame)
        b(c+UP*band+normal*.248,Vector3(w-.053,.068,.103),shade(EDGE,.9),0,frame)
        b(c+UP*(band-.084)+normal*.196,Vector3(w-.045,.046,.046),shade(IRON,.8),1,frame)
        var corner:=c-axis*w*.5+UP*1.52+normal*.328
        b(corner,Vector3(.196,3.25,.118),shade(trim_color,.79),0,frame)
        for j in range(3):
            var p:=corner+UP*(j-1)*1.13+normal*.063
            b(p,Vector3(.051,.058,.043),IRON,1,frame)
        if continuous>.76:
            for j in range(rng.randi_range(4,11)):
                b(top-UP*(j*.107+.16)-normal*.23+axis*.072,Vector3(w-.47,.08,.146),shade(wall_tone,.58),0,frame*Basis(Vector3.BACK,-.048))

func gallery(q:Vector3,axis:Vector3,normal:Vector3,frame:Basis,w:float):
    var tip:=q+normal*1.31+UP*.15
    b(q+normal*.66+UP*.11,Vector3(w,.16,1.37),shade(CEMENT,.85),0,frame)
    for j in range(4):
        var a:=q+axis*(j-1.5)*w/3.
        rod(a+DOWN*.85,a+normal*1.24,.088,RUST)
        rod(a+normal*1.25,a+normal*1.25+UP*1.15,.052,RUST)
    for j in range(3):
        var a:=tip+UP*(j*.42+.15)
        rod(a-axis*w*.5,a+axis*w*.5,.046,IRON)

func fracture(q:Vector3,axis:Vector3,normal:Vector3,frame:Basis,sign_dir:float,w:float):
    # Sheared floor overhang with cracked coping and projecting reinforcement.
    var rot:=frame*Basis(Vector3.BACK,r(.32,.78)*sign_dir)
    for j in range(4):
        var pos:=q+rot*Vector3((j-1.5)*w*.25,-.66,r(-.62,.12))
        b(pos-normal*.69,Vector3(w*.25-.018,r(.21,.44),2.21),shade(CEMENT,r(.73,1.08)),0,rot)
        if r(0.,1.)<.67:
            b(pos+normal*.38+UP*.25,Vector3(w*.25,r(.32,.65),.28),shade(EDGE,.84),0,rot)
        for k in range(4):
            var a:=pos+axis*r(-.49,.49)+normal*r(.2,.47)
            var skew:=Basis.from_euler(Vector3(r(-1.,1.),r(-.8,.8),r(-.9,.9)))
            b(a,Vector3(r(.17,.61),r(.08,.48),r(.18,.44)),shade(CEMENT,r(.6,1.17)),0,skew)
            var h:=a+normal*r(.25,.88)+axis*r(-.21,.21)
            rod(a,h,.033,RUST)
            rod(h,h+DOWN*r(.05,.96)+axis*r(-.15,.15),.03,RUST)

func face(q:Vector3,axis:Vector3,normal:Vector3,span:float,floor_i:int,top:bool,near:bool,scar:int):
    var frame:=Basis(axis,UP,normal)
    var count:=roundi(span/3.7)
    var w:=span/count
    var y:=floor_i*3.25
    var break_at:=clampi(scar+roundi(sin(floor_i*1.76)),0,count-1)
    for i in count:
        var c:=q+axis*((i+.5)*w)
        var cracked:=(i==break_at and floor_i%4!=0) or (top and r(0.,1.)<.39)
        var tint:=shade(wall_tone,r(.87,1.07))
        var mossy:=r(0.,1.)<.45
        var slab:=c-UP*.13
        if cracked:
            interior(c,axis,normal,frame,w,near)
            if not top or r(0.,1.)<.45:
                fracture(slab,axis,normal,frame,1. if i%2==0 else -1.,w)
            if r(0.,1.)<.4:
                var wire:=c+UP*2.93
                for j in range(8):
                    var end:=wire+DOWN*.36+axis*(.17*sin(j*.74))
                    rod(wire,end,.042,IRON)
                    wire=end
            continue
        b(slab-normal*.98,Vector3(w-.021,.32,2.69),shade(tint,.84),0,frame)
        var pillar:=c-axis*(w*.5)
        b(pillar+UP*1.56,Vector3(.42,3.16,.63),shade(tint,.87),0,frame)
        var band:float=[.76,1.04,.52][family] if floor_i>0 else .19
        b(c+UP*band*.5,Vector3(w-.044,band,.34),tint,0,frame)
        b(c+UP*band+normal*.05,Vector3(w-.04,.093,.45),shade(EDGE,.94),0,frame)
        b(c+UP*2.965,Vector3(w-.021,.24,.36),shade(tint,.82),0,frame)
        var gap:=2.86-band
        panes(c,axis,normal,frame,w,gap,band,near)
        if near and floor_i==1 and i==1:
            marker(c,axis,normal,frame,scar+2)
        if (i*2+floor_i)%(5+family)==2 and floor_i>0:
            gallery(c,axis,normal,frame,w)
        if mossy and floor_i>0:
            for j in range(6):
                var p:=c+axis*r(-1.8,1.8)+normal*.31+UP*.08
                b(p,Vector3(r(.62,1.31),r(.29,.62),1.),FOLIAGE[rng.randi_range(0,2)],3,frame)
            if r(0.,1.)<(.73 if near else .32):
                ivy(c+UP*.13+normal*.48,axis,normal,r(1.3,minf(9.2,y+.24)),r(.41,1.33))
        if top and r(0.,1.)<.57:
            for j in range(4):
                var a:=pillar+UP*3.1+axis*r(-.13,.13)+normal*r(-.14,.11)
                rod(a,a+UP*r(.57,2.5)+axis*r(-.17,.26),.056,RUST)

func tower(x:float,z:float,w:float,d:float,n:int,lean:float,near:bool):
    var base:=Vector3(x,0,z)
    family=absi(int(x*5.+z*3.))%3
    wall_tone=[Color("bdb6a7"),Color("aeab9d"),Color("a49e96")][family]
    trim_color=[Color("e3d8c5"),Color("899691"),Color("c19a78")][family]
    var sg:=signf(x)
    var split:=n-3 if x!=-10.7 else 1
    var right:=Vector3.RIGHT
    var back:=Vector3.BACK
    hinge=base+UP*(3.25*split)
    if z< -27.:
        district_block(base,w,d,n,split,lean)
        return
    var scar_x:=rng.randi_range(0,roundi(w/3.7)-1)
    var scar_z:=rng.randi_range(0,roundi(d/3.7)-1)
    if near:
        plumbing(base-right*sg*w*.5+back*d*.22,back*sg,-right*sg,Basis(back*sg,UP,-right*sg),minf(19.,split*3.25+.17))
        plumbing(base+back*d*.5-right*w*.27,right,back,Basis.IDENTITY,minf(17.,split*3.25+.13))
    for k in n:
        tilt=Basis.IDENTITY if k<split else Basis.from_euler(Vector3(lean*.43,lean*.19,lean))
        var c:=base+UP*(3.25*k)
        var broken:=k==n-1
        var depth:=d-4.7
        b(c+UP*1.47,Vector3(w-4.75,3.12,depth),shade(SHADE,r(.73,1.02)))
        b(c+DOWN*.18,Vector3(w-4.22,.36,depth+.42),shade(CEMENT,.73))
        if not broken:
            for j in range(3):
                var a:=c-right*sg*(w*.5-1.86)+back*(j-1)*(d*.5-2.32)
                b(a+UP*1.5,Vector3(.44,3.19,.44),shade(CEMENT,.68))
                b(c+back*(d*.5-1.92)+right*(j-1)*(w*.5-2.34)+UP*1.52,Vector3(.43,3.19,.45),shade(CEMENT,.71))
        face(c-right*w*.5+back*d*.5,right,back,w,k,broken,near,scar_x)
        face(c-right*sg*w*.5-back*sg*d*.5,back*sg,-right*sg,d,k,broken,near,scar_z)
        if k==split-1:
            for j in range(26):
                var a:=c+Vector3(r(-w*.5,w*.5),3.38,d*.49)
                b(a,Vector3(r(.52,2.11),r(.31,1.03),r(.47,1.32)),shade(CEMENT,r(.55,1.)),0,Basis.from_euler(Vector3(r(-1.,1.),r(-1.,1.),r(-1.,1.))))
        if k==n-1:
            for j in range(2):
                condenser(c+UP*4.23+right*(j*2.09-1.16)+back*(d*.27),right,back,Basis.IDENTITY,1.64)
            b(c+UP*3.25,Vector3(w-2.67,.33,d-2.6),CEMENT)
            b(c+UP*4.55,Vector3(w*.36,2.48,d*.39),shade(CEMENT,.83))
            for j in range(7):
                var a:=c+Vector3(r(-w*.36,w*.36),3.32,r(-d*.38,d*.38))
                var peak:=a+UP*r(2.,6.56)
                rod(a,peak,.087,IRON)
                rod(peak+right*.75,peak-right*.75,.063,RUST)
    tilt=Basis.IDENTITY
    if near:
        for j in range(56):
            var p:=base-right*sg*(w*.5+r(-1.2,1.17))+back*r(-d*.5,d*.5)
            var s:=r(.12,.74)
            b(p+UP*.06,Vector3(s*1.4,s*.6,s),shade(CEMENT,r(.47,.93)),0,Basis.from_euler(Vector3(r(-1.,1.),r(-1.,1.),r(-1.,1.))))
    flush("Tenement")

func skyline():
    for i in range(122):
        var z:=r(-275.,-110.)
        var x:=r(-140.,140.)
        var w:=r(9.,21.)
        var d:=r(10.,21.)
        var floors:=rng.randi_range(7,22)
        if x+w*.5>-.19*(-z-d*.5) and x-w*.5<.45*(-z+d*.5):
            floors=rng.randi_range(1,4)
        var c:=Vector3(x,0,z)
        var h:=floors*3.32
        var tone:=shade(CEMENT,r(.63,.97))
        hinge=c
        tilt=Basis(Vector3.BACK,r(-.17,.17))
        if absf(x)>95. and absf(z)>185.: continue
        b(c+UP*h*.5,Vector3(w,h,d),tone,7)
        b(c+UP*(h+1.12),Vector3(w*.61,2.34,d*.74),tone,1)
        if i%3==0:
            var q:=c+Vector3(r(-w*.38,w*.38),h,0.)
            rod(q,q+UP*r(2.5,6.2),.16,IRON)
    tilt=Basis.IDENTITY
    # Batch by city sector so streets behind the camera don't reach the GPU.
    var sectors:={}
    for i in [1,6,7]:
        for item in batches[i]:
            var p:Vector3=item[0].origin
            var key:=Vector2i(floori(p.x/85.),floori(p.z/85.))
            if not sectors.has(key): sectors[key]=[[],[],[],[],[],[],[],[]]
            sectors[key][i].append(item)
        batches[i].clear()
    for key in sectors:
        batches=sectors[key]
        flush("Skyline")

func build():
    rng.seed=34765
    quad.size=Vector2.ONE
    var shader:=Shader.new()
    shader.code=WEATHER
    var concrete:=ShaderMaterial.new()
    concrete.shader=shader
    if FileAccess.file_exists("res://demos/afterrain/art/wall.png"):
        var img:=Image.load_from_file("res://demos/afterrain/art/wall.png")
        if img!=null and not img.is_empty():
            img.generate_mipmaps()
            concrete.set_shader_parameter("masonry",ImageTexture.create_from_image(img))
            concrete.set_shader_parameter("has_masonry",true)
    materials.append(concrete)
    for i in range(1,4):
        var mat:=StandardMaterial3D.new()
        mat.vertex_color_use_as_albedo=true
        mat.roughness=.29 if i==2 else .86
        mat.metallic=.23 if i==2 else 0.
        materials.append(mat)

    var glass:=ShaderMaterial.new()
    glass.shader=Shader.new()
    glass.shader.code=WINDOW
    materials[2]=glass
    tube.radial_segments=5
    tube.cap_top=false
    tube.cap_bottom=false
    tube.height=1.
    tube.top_radius=.5
    tube.bottom_radius=.5
    materials.append(materials[1])
    materials[3]=surface(LEAF_CARD)
    materials.append(materials[3])
    var ribbon:=StandardMaterial3D.new()
    ribbon.vertex_color_use_as_albedo=true
    ribbon.cull_mode=BaseMaterial3D.CULL_DISABLED
    materials.append(ribbon)
    materials.append(surface(FAR_FACE))
    tower(-15.,-16.,14.6,19.,10,.072,true)
    tower(18.,-19.,14.,14.,11,-.165,true)
    tower(-22.,-41.,14.,18.,7,-.17,true)
    tower(30.,-38.,14.5,16.,5,.233,true)
    tower(-23.,-66.,15.,16.,10,.116,false)
    tower(39.,-59.,15.,16.,8,-.136,false)
    tower(57.,-86.,16.,17.,11,.178,false)
    tower(-34.,-90.,17.,14.,6,-.218,false)
    tower(-42.,-116.,17.,15.,11,.164,false)
    skyline()
    # Substantial masses lost under the cross-city viaduct.
    tower(-10.7,-83.,13.6,12.,10,-.405,true)
    tower(-2.7,-103.,11.8,12.,6,-.16,false)
    tower(5.6,-69.,12.,14.2,3,.45,true)
    tower(25.7,-61.,10.2,15.3,7,.21,true)
    tower(20.,-102.,14.,15.3,5,-.26,false)
    tower(-13.,-53.,14.,12.,5,.24,true)
    tower(13.45,-43.,10.,11.,3,-.27,true)
    tower(10.,-119.,15.,11.,9,.4,false)
    tower(-6.,-155.,14.,14.,20,.23,false)
    if DisplayServer.get_name()=="headless": print("[facades] triangles=",tris," batches=",get_child_count())
