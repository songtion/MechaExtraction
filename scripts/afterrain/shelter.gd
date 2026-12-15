extends Node3D
# Transit concourse, viewed from under the remains of its concrete canopy.
const STONE:=Color("746c75")
const LIP:=Color("928690")
const NIGHT:=Color("3f384c")
const STEEL:=Color("514553")
const RUST:=Color("834f3b")
const BLACK:=Color("272333")
const PAINT:=Color("bd7741")
const CLAD:=Color("485058")
const BACK:=Vector3.BACK
const UP:=Vector3.UP
const X:=Vector3.RIGHT
const ATLAS=preload("res://scripts/afterrain/wall.png")
const CONCRETE:="""
shader_type spatial;
#include "res://scripts/afterrain/micro.gdshaderinc"
uniform sampler2D mortar_detail:filter_linear_mipmap_anisotropic,repeat_enable;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://scripts/afterrain/exposure.gdshaderinc"
uniform sampler2D wall:source_color,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D relief:hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D finish:filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D wall_normal:hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D wall_orm:filter_linear_mipmap_anisotropic,repeat_enable;
uniform bool textured=false;
varying vec3 wp;
varying vec3 n;
void vertex(){
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    n=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment(){
    vec2 p=abs(n.y)>.62?wp.xz:vec2(abs(n.x)>.66?wp.z:wp.x,wp.y);
    vec3 pigment=vec3(.37);
    if(textured) pigment=texture(wall,p*vec2(.38,-.38)).rgb;
    float drip=sin(p.x*11.6+sin(p.y*1.73))+sin(p.x*24.6+.6*sin(p.x*6.01))+.52*sin(98.*p.x);
    float foot=smoothstep(.08,.52,wp.y);
    float under=clamp(-n.y,0.,1.);
    float dirt=smoothstep(.14,.56,pigment.g*.71+drip*.041+.07);
    vec3 color=mix(COLOR.rgb*.75,COLOR.rgb*pigment*3.22,.66);
    color*=mix(vec3(.67,.64,.79),vec3(1.,.98,1.),dirt);
    color*=mix(.57,1.,foot);
    color*=mix(vec3(1.),vec3(.89,.81,.94),under);
    EMISSION=color*(.044+.115*under);
    vec2 uv=p*vec2(.33,-.32);
    vec2 slope=texture(relief,uv).rg*2.-1.;
    vec3 data=texture(finish,uv).rgb;
    vec2 stone_uv=p*vec2(.38,-.38);
    vec3 grit=texture(wall_orm,stone_uv).rgb;
    slope+=.55*(texture(wall_normal,stone_uv).rg*2.-1.);
    data.r*=grit.r;
    data.g=mix(data.g,grit.g,.35);
    grain_finish(mortar_detail,p*.65,length(VERTEX),.98,false,slope,color,data.g);
    vec3 v=abs(n.y)>.62?vec3(slope.x,0.,slope.y):(abs(n.x)>.66?vec3(0.,slope.y,slope.x):vec3(slope,0.));
    NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*(v-n*dot(v,n))*.95);
    ALBEDO=color*mix(.42,1.,data.r);
    AO=data.r*(.98-under*.11);
    ROUGHNESS=data.g;
    vec3 coat=weather_layer(wp,n,1.-data.r,TIME);
    weather_finish(coat,wp,ALBEDO,ROUGHNESS);
    SPECULAR=.31;
}
"""
const METAL:="""
shader_type spatial;
#include "res://scripts/afterrain/exposure.gdshaderinc"
#include "res://scripts/afterrain/micro.gdshaderinc"
uniform sampler2D mill_detail:filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D oxide:filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D grain:hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2D finish:filter_linear_mipmap_anisotropic,repeat_enable;
varying vec2 plate;
void vertex(){
    mat3 basis=mat3(MODEL_MATRIX);
    vec2 span=vec2(length(basis*TANGENT),length(basis*BINORMAL));
    plate=(UV-.5)*span*.74+fract(MODEL_MATRIX[3].xz*.39);
}
void fragment(){
    vec3 finish_data=texture(finish,plate).rgb;
    vec3 stain=texture(oxide,plate).rgb;
    float rust=smoothstep(.07,.36,stain.r-stain.b);
    vec2 edge=min(UV,1.-UV)/max(fwidth(UV),vec2(.00001));
    float worn=(1.-smoothstep(.1,1.4,min(edge.x,edge.y)))*(1.-rust);
    ALBEDO=mix(COLOR.rgb*(.7+.65*stain.g),vec3(.19,.076,.033),rust*.75)+.058*worn;
    NORMAL_MAP=texture(grain,plate).rgb;
    AO=finish_data.r;
    METALLIC=mix(max(.53,finish_data.b),.05,rust);
    ANISOTROPY=.38*(1.-rust);
    ANISOTROPY_FLOW=vec2(1.,0.);
    ROUGHNESS=clamp(finish_data.g+rust*.28-worn*.25,.26,.95);
    vec3 at=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 coat=weather_layer(at,mat3(INV_VIEW_MATRIX)*NORMAL,.18,TIME);
    vec2 slope=NORMAL_MAP.rg*2.-1.;
    grain_finish(mill_detail,plate*1.27,length(VERTEX),1.,true,slope,ALBEDO,ROUGHNESS);
    NORMAL_MAP.rg=.5+.5*slope;
    weather_finish(coat,at,ALBEDO,ROUGHNESS);
    float lip=worn*(1.-coat.y)*smoothstep(.28,.74,finish_data.r);
    ROUGHNESS=mix(ROUGHNESS,.094,lip);
    CLEARCOAT=lip*.67;
    CLEARCOAT_ROUGHNESS=.07;
    METALLIC*=1.-coat.y;
}
"""
const IVY:="""
shader_type spatial;
render_mode cull_disabled;
#include "res://scripts/afterrain/exposure.gdshaderinc"
uniform sampler2D atlas:filter_linear_mipmap,repeat_disable;
uniform sampler2D veins:hint_normal,filter_linear_mipmap,repeat_disable;
uniform sampler2D surface:filter_linear_mipmap,repeat_disable;
varying vec2 lookup;
void vertex(){
    vec3 base=MODEL_MATRIX[3].xyz;
    vec2 q=floor(fract(base.xy*vec2(11.31,4.74)+base.z*.82)*2.);
    lookup=(UV*.993+.0035+q)*.5;
    VERTEX.x+=UV.y*UV.y*(.057*sin(TIME*1.47+base.x*2.3+base.y)+.023*sin(TIME*3.18+base.z*4.7));
}
void fragment(){
    vec3 leaf=texture(atlas,lookup).rgb;
    vec3 finish_data=texture(surface,lookup).rgb;
    vec3 relief=texture(veins,lookup).rgb;
    float mask=max(leaf.r,max(leaf.g,leaf.b));
    if(mask<.241-.06*smoothstep(.002,.062,fwidth(UV.x)+fwidth(UV.y))) discard;
    if(!FRONT_FACING) NORMAL=-NORMAL;
    ALBEDO=COLOR.rgb*(.42+.85*mask)*mix(vec3(1.),leaf/mask,.32);
    NORMAL_MAP=relief;
    AO=finish_data.r;
    ROUGHNESS=finish_data.g;
    vec3 at=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    weather_finish(weather_layer(at,mat3(INV_VIEW_MATRIX)*NORMAL,.05,TIME),at,ALBEDO,ROUGHNESS);
    BACKLIGHT=ALBEDO*vec3(.53,.67,.31);
}
"""
var rng:=RandomNumberGenerator.new()
var parts:=[[],[],[]]

func f(a:float,b:float)->float:
    return rng.randf_range(a,b)

func piece(p:Vector3,sz:Vector3,c:Color,kind:=0,rot:=Basis.IDENTITY):
    parts[kind].append([Transform3D(rot*Basis.from_scale(sz),p),c.srgb_to_linear()])

func bar(a:Vector3,b:Vector3,width:float,c:Color):
    var v:=(a-b).normalized()
    piece((a+b)*.5,Vector3(width,width,a.distance_to(b)+.004),c,1,Basis.looking_at(v,UP if absf(v.y)<.98 else X))

func drape(a:Vector3,b:Vector3,sag:float,width:float):
    var p:=a
    for i in range(1,12):
        var t:=float(i)/11.
        var q:=a.lerp(b,t)-UP*(sag*4.*t*(1.-t))
        bar(p,q,width,BLACK)
        p=q

func vine(origin:Vector3,length:float):
    for k in range(4):
        var p:=origin+X*f(-.18,.18)+BACK*f(-.04,.07)
        var n:=maxi(3,int(length*f(.42,1.1)/.105))
        for j in n:
            var q:=p+Vector3(f(-.042,.041),-.105,f(-.023,.02))
            if j%2==0: bar(p,q-UP*.108,.011,Color("4b4736"))
            var w:=f(.082,.155)*(1.-float(j)/n*.53)
            for s in [-1.,1.]:
                var pos:Vector3=q+X*s*w*.46
                var tilt:=Basis.from_euler(Vector3(f(-.4,.34),f(-.6,.6),s*f(.37,1.28)))
                piece(pos,Vector3(w*2.15,w*2.72,1.),Color("34462b").lerp(Color("a2ac63"),f(.08,.89)),2,tilt)
            p=q

func support(x:float,z:float,sign_x:float):
    var p:=Vector3(x,0,z)
    piece(p+UP*1.52,Vector3(.59,3.12,.69),STONE)
    piece(p+UP*.27,Vector3(.72,.54,.81),CLAD)
    piece(p+UP*.57,Vector3(.76,.056,.84),STEEL,1)
    piece(p+UP*2.8,Vector3(.98,.38,1.04),NIGHT)
    piece(p+UP*2.59,Vector3(.85,.068,.92),STEEL,1)
    var a:=p+BACK*.377
    for j in range(3):
        var v:=a+X*(.03+.12*j)*sign_x
        bar(v+UP*.52,v+UP*2.65,.09 if j==2 else .04,IRON_TONE)
    for h in [.75,1.57,2.34]:
        piece(a+UP*h,Vector3(.64,.052,.112),STEEL,1)
    piece(a+UP*1.78-X*.107*sign_x,Vector3(.32,.44,.168),CLAD)
    piece(a+UP*1.78-X*.107*sign_x+BACK*.091,Vector3(.26,.38,.03),NIGHT,1)
    for i in range(5):
        piece(a+UP*(1.72+i*.044)-X*.107*sign_x+BACK*.121,Vector3(.168,.017,.028),BLACK,1)
    for i in range(4):
        var t:=p+UP*(.92+i*.14)-X*.19*sign_x+BACK*.348
        piece(t,Vector3(.134,.062,.015),PAINT,0,Basis(BACK,-sign_x*.44))
    var d:=X*-sign_x
    var joint:=p+d*.24+UP*2.05
    bar(joint,joint+UP*.78+d*.72,.132,STEEL)
    bar(joint+UP*.21,joint+UP*.8+d*.24,.073,STEEL)
    piece(joint+UP*.06,Vector3(.22,.28,.29),NIGHT,1)
    for j in range(2):
        piece(joint+UP*(.03+j*.083)+BACK*.151,Vector3(.039,.042,.029),RUST,1)

const IRON_TONE:=Color("443b43")
func canopy():
    # The loft edge is uneven; each broken bay has a different failure line.
    piece(Vector3(1.,3.35,1.76),Vector3(10.6,.38,5.84),NIGHT)
    piece(Vector3(1.,3.03,-.84),Vector3(10.25,.28,.52),STONE)
    piece(Vector3(1.,2.871,-.78),Vector3(10.25,.057,.53),STEEL,1)
    for j in range(8):
        var x:=-3.24+1.224*j
        piece(Vector3(x,3.01,1.25),Vector3(.172,.27,4.48),NIGHT)
        piece(Vector3(x,2.87,1.25),Vector3(.22,.04,4.48),STEEL,1)
        for side in [-1.,1.]:
            var edge:=Vector3(x+side*.32,3.133,.71)
            piece(edge,Vector3(.43,.059,3.33),BLACK,1)
            piece(edge-UP*.032,Vector3(.372,.024,3.18),NIGHT,1)
    var edge_z:=[-2.48,-2.56,-2.78,-2.15,-1.68,-1.09,-1.47,-1.31,-1.79,-2.13,-2.54,-2.4,-2.67,-2.28,-2.79,-2.34,-2.56]
    for i in edge_z.size():
        var x:=-3.7+i*.58
        var z:float=edge_z[i]
        var turn:=Basis(X,f(-.065,.17))*Basis(BACK,f(-.024,.023))
        var lip:=Vector3(x,3.09,z)
        piece(Vector3(x,3.19,(z-.63)*.5),Vector3(.585,.397,-z-.63),STONE,0,turn)
        for j in range(4):
            var q:=lip+Vector3(f(-.24,.22),f(-.116,.17),f(-.12,.14))
            piece(q,Vector3(f(.114,.34),f(.098,.26),f(.119,.41)),NIGHT.lerp(STONE,f(.24,1.)),0,Basis.from_euler(Vector3(f(-.53,.52),f(-.3,.4),f(-.26,.39))))
        if i%2==0 or i==5:
            var joint:=lip+Vector3(.065,-.058,.21)
            var end:=joint-Vector3(.051,.17,f(.46,.82))
            bar(joint,end,.024,RUST)
            bar(end,end+Vector3(f(-.13,.21),f(-.48,.03),f(-.27,.11)),.021,RUST)
    for i in range(3):
        var p:=Vector3(-3.,2.984,-.34+i*.116)
        bar(p,p+X*8.41,.065 if i==0 else .029,BLACK)
        for j in range(5):
            var q:=p+X*(1.78*j+.83)
            bar(q,q+UP*.21,.024,IRON_TONE)

func parapet():
    var p:=Vector3(3.52,0,.05)
    var rot:=Basis(UP,.44)
    var side:=rot*X
    var face:=rot*BACK
    piece(p+UP*.282,Vector3(2.37,.564,.48),STONE,0,rot)
    piece(p+UP*.557,Vector3(2.35,.082,.53),LIP,0,rot)
    piece(p+UP*.113+face*.254,Vector3(2.33,.21,.041),NIGHT,0,rot)
    for j in range(6):
        var q:=p+side*(.35*j-.98)+UP*.39+face*.247
        piece(q,Vector3(.311,.148,.022),NIGHT,1,rot)
        if j!=3:
            piece(q+face*.016,Vector3(.12,.141,.023),PAINT,0,rot*Basis(BACK,.53))
    for i in range(19):
        var a:=p-side*1.14+Vector3(f(-.21,.09),f(.03,.48),f(-.31,.22))
        piece(a,Vector3(f(.064,.26),f(.06,.22),f(.11,.31)),STONE.lerp(NIGHT,f(.06,.67)),0,Basis.from_euler(Vector3(f(-.27,.52),f(-.76,.82),f(-.28,.61))))
    for i in range(3):
        var a:=p-side*.92+UP*.44+face*(i*.126-.21)
        var tip:=a-side*.47+UP*(.24-i*.085)
        bar(a,tip,.02,RUST)
        bar(tip,tip-side*.12-UP*.086,.019,RUST)
    vine(p+side*.23+UP*.63+face*.241,.62)
    vine(p+side*.66+UP*.61+face*.234,.45)

func build():
    rng.seed=145127
    support(-2.35,-1.25,-1.)
    support(4.5,-.9,1.)
    canopy()
    parapet()
    drape(Vector3(-2.19,2.79,-1.29),Vector3(.42,3.,-1.43),.46,.023)
    drape(Vector3(-2.29,2.71,-1.13),Vector3(-.62,2.96,-1.58),.56,.015)
    drape(Vector3(1.72,2.98,-1.68),Vector3(4.61,2.75,-.83),.38,.023)
    drape(Vector3(3.61,2.94,-1.86),Vector3(4.24,2.83,-1.52),.72,.013)
    vine(Vector3(-1.79,3.11,-2.08),1.31)
    vine(Vector3(-1.34,3.02,-1.95),.68)
    vine(Vector3(2.31,3.04,-2.53),.61)
    vine(Vector3(3.68,3.03,-2.61),1.14)
    vine(Vector3(4.06,3.05,-2.34),.82)
    # Torn outer facing, flooded expansion joints and a section of bent railing.
    for j in range(13):
        var x:=-3.86+j*.812
        var p:=Vector3(x,3.39,4.72)
        if j not in [2,3,8]:
            piece(p,Vector3(.787,.47,.14),STONE.lerp(LIP,f(.01,.75)),0,Basis(BACK,f(-.041,.041)))
            piece(p+UP*.224,Vector3(.81,.064,.25),CLAD,1)
        else:
            bar(p-X*.45,p+X*.46-UP*.15,.037,RUST)
            bar(p-X*.47+UP*.083,p+X*.53+UP*.08,.025,IRON_TONE)
        if j<4 or j>8:
            var a:=p+UP*.17-BACK*.21
            var drop:=.08*j if j<4 else .024*(13-j)
            var tip:=a+UP*(.91-drop)+BACK*drop
            bar(a,tip,.063,RUST)
            if j!=3 and j!=12:
                var step:=Vector3(.812,-.08,.08) if j<4 else Vector3(.812,.024,-.024)
                bar(tip,tip+step,.052,STEEL)
                bar(a.lerp(tip,.62),a.lerp(tip,.62)+step,.028,RUST)
    drape(Vector3(-3.69,3.44,4.82),Vector3(-1.05,3.28,4.82),.52,.032)
    drape(Vector3(2.16,3.33,4.84),Vector3(5.82,3.22,4.84),.76,.021)
    for x in [-3.5,-2.9,-2.51,2.38,3.14,4.74,5.11]:
        vine(Vector3(x,3.72,4.92),f(.71,1.67))
    # Old overhead lines between the surviving utility posts.
    for side in [-1.,1.]:
        var foot:=Vector3(.85+5.35*side,0.,-11.6-2.15*side)
        var tip:=foot+Vector3(-.39*side,7.52+side*.54,.53)
        bar(foot,tip,.145,CLAD)
        bar(foot,foot.lerp(tip,.22),.235,STONE)
        bar(tip-BACK*.8,tip+BACK*.8,.122,STEEL)
        for k in [-1,0,1]:
            var pin:Vector3=tip+BACK*k*.67
            bar(pin,pin+UP*.18,.082,RUST)
    for k in [-1,0,1]:
        var offset:Vector3=BACK*k*.67+UP*.163
        drape(Vector3(-4.11,6.98,-8.92)+offset,Vector3(5.81,8.06,-13.22)+offset,1.6+.36*k,.026)
    var stone:=ShaderMaterial.new()
    stone.shader=Shader.new()
    stone.shader.code=CONCRETE
    stone.set_shader_parameter("wall",ATLAS)
    stone.set_shader_parameter("relief",preload("res://scripts/afterrain/cast_normal.png"))
    stone.set_shader_parameter("wall_normal",preload("res://scripts/afterrain/wall_normal.png"))
    stone.set_shader_parameter("wall_orm",preload("res://scripts/afterrain/wall_orm.png"))
    stone.set_shader_parameter("finish",preload("res://scripts/afterrain/cast_orm.png"))
    stone.set_shader_parameter("textured",true)
    var steel:=ShaderMaterial.new()
    steel.shader=Shader.new()
    steel.shader.code=METAL
    stone.set_shader_parameter("mortar_detail",preload("res://scripts/afterrain/mortar_detail.png"))
    steel.set_shader_parameter("mill_detail",preload("res://scripts/afterrain/mill_detail.png"))
    steel.set_shader_parameter("oxide",preload("res://scripts/afterrain/patina.png"))
    steel.set_shader_parameter("grain",preload("res://scripts/afterrain/alloy_normal.png"))
    steel.set_shader_parameter("finish",preload("res://scripts/afterrain/alloy_orm.png"))
    var foliage:=ShaderMaterial.new()
    foliage.shader=Shader.new()
    foliage.shader.code=IVY
    foliage.set_shader_parameter("atlas",preload("res://scripts/afterrain/leaves.png"))
    foliage.set_shader_parameter("veins",preload("res://scripts/afterrain/leaves_normal.png"))
    foliage.set_shader_parameter("surface",preload("res://scripts/afterrain/leaves_orm.png"))
    var box:=BoxMesh.new()
    var leaf:=QuadMesh.new()
    leaf.size=Vector2.ONE
    for i in range(3):
        var mm:=MultiMesh.new()
        mm.transform_format=MultiMesh.TRANSFORM_3D
        mm.use_colors=true
        mm.mesh=leaf if i==2 else box
        mm.instance_count=parts[i].size()
        for j in mm.instance_count:
            mm.set_instance_transform(j,parts[i][j][0])
            mm.set_instance_color(j,parts[i][j][1])
        var batch:=MultiMeshInstance3D.new()
        batch.multimesh=mm
        batch.material_override=[stone,steel,foliage][i]
        if i==2:
            batch.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        add_child(batch)
        parts[i].clear()


