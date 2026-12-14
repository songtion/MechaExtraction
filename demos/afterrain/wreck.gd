extends Node3D
# Electric streetcar no. 07. Local +Z points out of the cracked windscreen.
var rng := RandomNumberGenerator.new()
var st := SurfaceTool.new()
const INK = "17212b"
const RUBBER = "222934"
const STEEL = "46505a"
const SALT = "b3a694"
const BONE = "e4d6b9"
const TEAL = "226561"
const GOLD = "df812e"
const RUST = "87442b"
const OXIDE = "54352e"

func tri(a:Vector3,b:Vector3,c:Vector3,col:String) -> void:
    st.set_color(Color(col).srgb_to_linear())
    st.set_uv(Vector2(tissue,0.))
    st.add_vertex(a)
    st.add_vertex(b)
    st.add_vertex(c)

func face(a:Vector3,b:Vector3,c:Vector3,d:Vector3,col:String) -> void:
    tri(a,b,c,col)
    tri(c,d,a,col)

func box(x,y,z,w,h,l,col,ang=0.0) -> void:
    var t := Transform3D(Basis(Vector3.BACK,ang).scaled_local(Vector3(w,h,l)*.5),Vector3(x,y,z))
    # Only the front of the destination blind is ever visible.
    if tissue==4.:
        face(t*Vector3(-1,-1,1),t*Vector3(-1,1,1),t*Vector3(1,1,1),t*Vector3(1,-1,1),col)
        return
    if tissue==1. and w<.04:
        face(t*Vector3(0,-1,1),t*Vector3(0,1,1),t*Vector3(0,1,-1),t*Vector3(0,-1,-1),col)
        return
    var v := []
    for i in 8:
        v.append(t * Vector3(1 if i&1 else -1,1 if i&2 else -1,1 if i&4 else -1))
    for f in [[4,6,7,5],[1,3,2,0],[0,2,6,4],[5,7,3,1],[6,2,3,7],[0,4,5,1]]:
        face(v[f[0]],v[f[1]],v[f[2]],v[f[3]],col)

func bar(a:Vector3,b:Vector3,r:float,col:String) -> void:
    var n := (b-a).normalized()
    # Single-sided geometry with a double-sided material for hairline details.
    if r<=.014:
        var t:=n.cross(Vector3.BACK if abs(n.z)<.90 else Vector3.RIGHT).normalized()*r
        face(a+t,b+t,b-t,a-t,col)
        return
    var t := n.cross(Vector3.UP if abs(n.y)<.95 else Vector3.RIGHT).normalized()*r
    var sides=4 if r>.025 else 3
    for i in sides:
        var u := t.rotated(n,TAU/sides)
        face(a+t,b+t,b+u,a+u,col)
        t=u

func bolt(a:Vector3,side:bool) -> void:
    var v=Vector3.UP*.012
    var u=Vector3.BACK*.012 if side else Vector3.RIGHT*.012
    face(a-u,a+v,a+u,a-v,OXIDE)

# Material groups: enamel, smoked glass, cabin / gaskets, plants, lettering.
var tissue:=0.0
const WEATHER = """
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D corrosion: source_color,filter_linear_mipmap_anisotropic,repeat_enable;
uniform bool has_map=false;
varying vec3 lp;
varying vec3 ln;
varying vec3 wp;
float hash(vec2 p){
    vec3 k=fract(p.xyx*vec3(.1031,.0973,.1099));
    k+=dot(k,k.yzx+33.33);
    return fract((k.x+k.y)*k.z);
}
float n(vec2 p){
    vec2 f=fract(p),a=floor(p);
    f*=f*(3.-2.*f);
    return mix(mix(hash(a),hash(a+vec2(1.,0.)),f.x),mix(hash(a+vec2(0.,1.)),hash(a+1.),f.x),f.y);
}
void vertex(){
    lp=VERTEX; ln=NORMAL;
    wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    if (UV.x>2.9 && UV.x<3.1){
        VERTEX.x+=.026*sin(wp.x*3.6+TIME*1.16+wp.y*4.1);
    }
}
void fragment(){
    vec3 c=COLOR.rgb;
    float type=UV.x;
    vec3 an=abs(ln);
    vec2 q=an.x>an.z?lp.zy:lp.xy;
    if(an.y>max(an.z,an.x)) q=lp.xz;
    vec2 rain=vec2(dot(wp.xz,vec2(.627,.78)),wp.y);
    float grit=n(q*166.);
    float chip=n(q*28.);
    float dirt=n(q*4.);
    float large=n(q*1.75);
    float fleck=.43*chip+.23*grit+.34*dirt;
    float drips=n(rain*vec2(53.,2.31))*.5+n(rain*vec2(18.,1.23))*.35+.15*grit;
    float seam=min(abs(lp.y+.49),min(abs(lp.y-.93),abs(lp.y-.477)));
    float rustline=exp(-seam*15.)+.47*exp(-abs(lp.y+.921)*22.);
    float humidity=1.-smoothstep(.0,.81,wp.y);
    float rim=pow(1.-clamp(abs(dot(NORMAL,VIEW)),0.,1.),2.);
    float rough=.81;
    float metal=.0;
    if(type<.5){
        vec3 pat=texture(corrosion,q*vec2(.62,.58)+vec2(.19,.41)).rgb;
        float texture_rust=has_map ? clamp((pat.r-pat.b)*3.+.22-dot(pat,vec3(.27,.5,.23)),0.,1.) : 0.;
        float stain=.24*large+.19*dirt+.30*drips+.27*fleck+.126*rustline+.143*humidity+.21*texture_rust;
        float bare=smoothstep(.599,.643,stain);
        vec3 rust=mix(vec3(.054,.031,.025),vec3(.322,.083,.016),.38*grit+.62*chip);
        if(has_map) rust=mix(rust,pat,.29);
        vec3 under=mix(vec3(.172,.144,.10),vec3(.376,.189,.075),dirt);
        vec3 oldcoat=c*(.66+.3*chip+.27*large);
        oldcoat=mix(oldcoat,under,smoothstep(.516,.596,stain)*.64);
        c=mix(oldcoat,rust,bare);
        c*=1.-.55*smoothstep(.62,.799,drips+.083*rustline);
        c*=1.-.28*exp(-seam*86.);
        float moss=.34*large+.43*chip+.23*grit+.16*max(0.,ln.y)+.19*humidity;
        c=mix(c,mix(vec3(.036,.056,.017),vec3(.164,.189,.049),dirt),smoothstep(.723,.794,moss));
        rough=mix(.42,.91,grit*.25+.65*bare);
        metal=.18*(1.-bare);
        NORMAL=normalize(NORMAL+vec3((chip-.5)*.153,(grit-.5)*.125,.0));
    } else if(type<1.5){
        vec3 ref=(INV_VIEW_MATRIX*vec4(reflect(-VIEW,NORMAL),0.)).xyz;
        float city=step(.14+.3*hash(floor(ref.xz*17.)),ref.y);
        float reflectivity=smoothstep(-.09,.48,ref.y);
        float chalk=smoothstep(.59,.77,.45*drips+.33*chip+.22*large);
        c=mix(c,vec3(.171,.235,.261),.48*reflectivity+.34*rim+.13*city);
        c=mix(c,vec3(.177,.168,.125),chalk*.78);
        c*=.62+.41*grit+.3*drips;
        rough=.19+.46*chalk;
        metal=.29;
    } else if(type<2.5){
        c*=.68+.54*fleck;
        rough=.66;
    } else if(type<3.5){
        c*=.67+.44*large+.45*grit;
        EMISSION=c*.066;
    } else {
        c*=.76+.37*grit;
        c=mix(c,vec3(.215,.098,.049),smoothstep(.61,.78,fleck));
        EMISSION=c*.18;
    }
    ALBEDO=c;
    ROUGHNESS=rough;
    METALLIC=metal;
}
"""

func weathered()->ShaderMaterial:
    var sh=Shader.new()
    sh.code=WEATHER
    var m=ShaderMaterial.new()
    m.shader=sh
    if FileAccess.file_exists("res://demos/afterrain/art/patina.png"):
        var img=Image.load_from_file("res://demos/afterrain/art/patina.png")
        if img!=null and not img.is_empty():
            img.generate_mipmaps()
            m.set_shader_parameter("corrosion",ImageTexture.create_from_image(img))
            m.set_shader_parameter("has_map",true)
    return m

func rim(y:float,x:float,z:float,k:float)->Array:
    var rr=[]
    for side in [-1.,1.]:
        var corner=Vector3((x-k)*side,y,z-k)
        for i in 4:
            var t=(i/3.)*PI*.5
            if side<0: t=PI*.5-t
            rr.append(corner+Vector3(k*sin(t)*side,0,k*cos(t)))
        if side<0:
            for f in [.09,.17,.22,.28,.41,.74,.802,.854,.908,.964]:
                var u=lerpf(k-x,x-k,f)
                var fold=.042*exp(-pow((u+.565)*9.,2.)-pow((y+.61)*7.,2.))
                var dent=.055*exp(-pow((u-.714)*7.,2.)-pow((y-.996)*9.,2.))
                rr.append(Vector3(u,y-.47*dent,z-fold-dent))
    for f in [.11,.172,.231,.286,.369,1.]:
        var u=lerpf(z-k,-6.34,f)
        var crease=.057*exp(-pow((u+1.574)*3.,2.)-pow((y+.666)*5.,2.))
        rr.append(Vector3(x-crease,y-.35*crease,u))
    rr.append(Vector3(-x,y,-6.34))
    return rr

func panel(a:Array,b:Array,col:String):
    for i in a.size():
        var j=(i+1)%a.size()
        face(a[i],b[i],b[j],a[j],col)

func hull():
    var a=rim(-1.04,1.138,.043,.16)
    var b=rim(-.927,1.189,.061,.181)
    panel(a,b,OXIDE)
    a=rim(-.89,1.221,.09,.177)
    panel(b,a,SALT)
    b=rim(-.743,1.232,.104,.19)
    panel(a,b,TEAL)
    a=rim(-.631,1.233,.098,.177)
    panel(b,a,BONE)
    b=rim(-.587,1.231,.096,.173)
    panel(a,b,GOLD)
    a=rim(-.487,1.224,.089,.168)
    panel(b,a,BONE)
    panel(a,rim(-.467,1.215,.075,.159),SALT)
    b=rim(.461,1.219,.058,.16)
    a=rim(.613,1.239,.097,.19)
    panel(b,a,TEAL)
    b=rim(.817,1.241,.085,.19)
    panel(a,b,BONE)
    a=rim(.882,1.239,.105,.21)
    panel(b,a,GOLD)
    b=rim(.91,1.252,.129,.227)
    panel(a,b,STEEL)
    a=rim(.939,1.236,.105,.2)
    panel(b,a,SALT)
    for j in 4:
        var t=PI*.5*(j+1)/4.
        b=rim(.939+.268*sin(t),.996+.24*cos(t),-.08+.185*cos(t),.16)
        panel(a,b,BONE)
        a=b
    for i in a.size(): tri(Vector3(0,1.207,-3.25),a[(i+1)%a.size()],a[i],SALT)
    box(0,-.693,-3.143,2.288,.444,6.29,INK)
    box(0,.566,-3.16,2.29,.194,6.21,INK)
    box(0,.04,-6.27,2.33,1.79,.085,STEEL)
    # Interior visible through missing glazing and peeled-open doors.
    tissue=2.
    for s in [-1,1]:
        for i in 5:
            var z=-1.12-i*1.043
            box(s*.752,-.236,z,.591,.101,.473,"514239")
            box(s*.752,-.013,z-.199,.595,.457,.083,"633f33")
            bar(Vector3(s*.465,-.42,z),Vector3(s*.465,.66,z),.016,"b8a476")
            box(s*.751,.188,z-.195,.613,.036,.086,STEEL)
        bar(Vector3(s*.467,.379,-.151),Vector3(s*.467,.379,-6.2),.025,SALT)
    box(-.43,-.294,-.191,.937,.236,.29,STEEL)
    for i in 9: box(-.828+i*.084,-.151,-.217,.065,.027,.087,SALT)
    tissue=0.

func window(x:float,broken:bool)->void:
    var origin=Vector3(x,0.,.064)
    tissue=1.
    if broken:
        # Only the sections still bonded into the weatherstrip remain.
        for s in [-1.,1.]:
            var last=origin+Vector3(-.454,s*.442,0)
            var tail=last
            for j in 11:
                var f=(j+1)/11.
                var edge=origin+Vector3(-.454+.908*f,s*.442,0)
                var depth=rng.randf_range(.019,.111)+.174*pow(abs(2.*f-1.),3)
                var chip=edge-Vector3(.024,s*depth,rng.randf_range(.0,.023))
                face(last,edge,chip,tail,"365465")
                bar(tail,chip,.0023,"86a6a7")
                last=edge
                tail=chip
        var corner=origin+Vector3(-.454,.441,.0)
        face(corner,origin+Vector3(-.454,-.446,0),origin+Vector3(-.255,-.435,0),origin+Vector3(-.162,-.309,0),"354b52")
    else:
        face(origin+Vector3(-.467,-.46,0),origin+Vector3(-.467,.456,0),origin+Vector3(.467,.456,0),origin+Vector3(.467,-.46,0),"28424d")
        var c=origin+Vector3(.37,.45,.006)
        for i in 8:
            var end=c+Vector3(rng.randf_range(-.116,.036),-.093,.0)
            bar(c,end,.0031,"6b8785")
            if i==3: bar(c,c+Vector3(-.203,-.028,.0),.0021,"6c8788")
            c=end
    tissue=2.
    for s in [-1,1]:
        box(x+s*.471,0,.076,.044,.949,.068,RUBBER)
        box(x,s*.462,.077,.991,.047,.071,RUBBER)
        box(x+s*.478,0,.114,.007,.956,.009,STEEL)
    bar(Vector3(x-.34,-.495,.153),Vector3(x+.043,-.218,.168),.013,INK)
    bar(Vector3(x-.123,-.383,.171),Vector3(x+.234,-.103,.181),.02,RUBBER)
    tissue=0.

func lamp(x:float,y:float,r:float)->void:
    var c=Vector3(x,y,.16)
    var prev=Vector3.RIGHT*r
    for j in range(1,13):
        var f=TAU*j/12.
        var d=Vector3(cos(f),sin(f),0)*r
        var lip=Vector3.BACK*.033
        face(c+prev,c+d,c+d*.92+lip,c+prev*.92+lip,STEEL)
        face(c+prev*.92+lip,c+d*.92+lip,c+d*.768+lip,c+prev*.768+lip,SALT)
        tissue=1.
        tri(c+lip*1.31,c+prev*.768+lip,c+d*.768+lip,"617071" if j<6 else "ae9a6b")
        tissue=0.
        prev=d
    box(x-.019,y+.029,.207,.035,.007,.004,BONE)

func ivy(p:Vector3,n:int,side:=false) -> void:
    for i in n:
        var q := p+Vector3(rng.randf_range(-.045,.045),-.049,rng.randf_range(-.024,.024))
        if i%2==0: bar(p,q+Vector3.DOWN*.049,.007,"495321")
        for k in 4:
            var span := Vector3(rng.randf_range(-.108,.108),rng.randf_range(-.119,.024),rng.randf_range(-.049,.09))
            if side: span=Vector3(span.z,span.y,span.x)
            var cross_vec := span.cross(Vector3.RIGHT if side else Vector3.BACK)*.45
            var mid := p+span*.48
            var index := rng.randi_range(0,3)
            # Keep seed consumption stable, including on the smaller side sprays.
            if k>=2 or (side and k==1 and i%2==1): continue
            cross_vec*=1.34
            var palette := ["23472c","315836","427431","709538","a1bb4b"]
            tri(p,mid+cross_vec,p+span,palette[index])
            tri(p,p+span,mid-cross_vec,palette[index+1])
        p=q

func build() -> void:
    rng.seed=42739
    st.begin(Mesh.PRIMITIVE_TRIANGLES)
    st.set_smooth_group(-1)
    position=Vector3(4.61,1.1,-5.8)
    basis=Basis(Vector3.UP,-.774)*Basis(Vector3.BACK,-.315)
    hull()
    box(0,-1.12,-3,1.85,.24,5.9,OXIDE)
    box(0,-.984,.097,2.202,.091,.184,STEEL,.025)
    box(.0,-1.07,.237,.34,.177,.264,OXIDE)
    for j in 23:
        var x=-1.06+j*.096
        for y in [.481,.878,-.551,-.902]:
            bolt(Vector3(x,y,.118),false)
    for j in 10:
        var x=-.864+j*.192
        bar(Vector3(x,1.198,-.123),Vector3(x,1.198,-6.19),.018,SALT)
    for j in 5:
        box(.0,1.219,-.513-j*1.206,1.943,.032,.046,STEEL)
    # A peeled section of the waist rail and wires hanging from the hinge.
    for i in 3:
        var a=Vector3(1.231,-.445,-1.135-i*.051)
        for j in range(1,14):
            var t=j/13.
            var b=Vector3(1.249+.16*sin(t*PI),-.447-(.265+.062*i)*sin(t*PI),-1.135-i*.051-.82*t)
            bar(a,b,.013,RUST if i==2 else RUBBER)
            a=b
    for i in 5:
        var a=Vector3(1.211,.333-i*.142,-1.172)
        bar(a,a+Vector3(.122,.041,.03),.017,OXIDE)
    for i in 5:
        var a=Vector3(-.99+1.97*i/4.,1.117,-.038)
        bar(a,a+Vector3(.0,.15,.037),.019,RUST)
        bar(a+Vector3(.0,.15,.037),a+Vector3(.0,.19,-.32),.014,OXIDE)
    bar(Vector3(-.99,1.266,-.001),Vector3(.99,1.266,-.001),.014,STEEL)
    for s in [-1,1]:
        box(1.109*s,-.005,.0,.161,1.06,.169,BONE)
        box(1.173*s,-.02,.087,.042,.95,.035,GOLD)
        window(s*.508,s>0)
        box(s*.945,-.724,.127,.363,.279,.053,RUBBER)
        lamp(s*1.007,-.718,.099)
        lamp(s*.836,-.73,.052)
        box(s*1.24,.349,.058,.067,.062,.24,OXIDE)
        box(s*1.32,.32,.147,.23,.043,.039,STEEL,-.21)
        box(s*1.405,.175,.15,.115,.225,.086,RUBBER,-.16)
        box(s*1.403,.175,.199,.078,.188,.018,"658687",-.16)
        for j in 6:
            var z := -.66-j*1.00
            if j in [0,3,5] or (s<0 and j==4):
                tissue=1.
                box(1.203*s,-.017,z,.022,.924,.89,"324952")
                tissue=0.
            if j==4:
                box(1.239*s,-.49,z,.085,.034,1.019,SALT)
            for k in 4:
                bolt(Vector3(1.297*s,.453-k*.293,z+.501),true)
            box(1.24*s,-.032,z+.494,.098,1.137,.095,BONE)
            box(1.223*s,.34,z,.044,.034,.913,SALT)
            box(1.247*s,-.77,z,.061,.172,.976,TEAL)
            box(1.199*s,-.962,z,.022,.112,.967,RUST)
            if j==2:
                box(1.26*s,-.174,z,.076,1.5,.937,TEAL)
                box(1.306*s,.071,z,.03,.866,.746,RUBBER)
                tissue=1.
                box(1.324*s,.08,z,.029,.791,.679,"355662")
                tissue=0.
                box(1.306*s,-.63,z,.042,.162,.9,GOLD)
            for t in 4:
                box(1.251*s,.423,z+.4-t*.205,.05,.056,.148,INK)
    # Route display with enamel numerals.
    box(0,.711,.095,1.67,.356,.079,OXIDE)
    box(0,.711,.111,1.62,.333,.057,SALT)
    tissue=2.
    box(0,.711,.137,1.544,.281,.034,INK)
    tissue=4.
    for y in [.612,.806]: box(-.43,y,.164,.141,.033,.015,"f0bb6c")
    for x in [-.484,-.376]: box(x,.71,.164,.033,.18,.015,"f0bb6c")
    box(-.244,.804,.164,.146,.036,.015,"f0bb6c")
    box(-.22,.702,.164,.042,.204,.015,"f0bb6c",-.381)
    # Last working pixels of a destination blind. Isolated dead lamps.
    var glyphs={
        "H":[17,17,17,31,17,17,17],"A":[14,17,17,31,17,17,17],
        "R":[30,17,17,30,20,18,17],"B":[30,17,17,30,17,17,30],
        "O":[14,17,17,17,17,17,14]
    }
    var destination="HARBOR"
    for i in destination.length():
        for j in 5:
            for k in 7:
                if (glyphs[destination[i]][k] & (16 >> j)) and rng.randf()>.047:
                    box(-.104+(i*6+j)*.022,.78-k*.023,.162,.017,.018,.009,"dda55c" if i!=4 else "976239")
    tissue=0.
    box(.0,-.797,.115,.856,.212,.036,INK)
    for i in 5: box(0,-.729-i*.036,.141,.816,.014,.028,STEEL)
    for j in 3:
        box(-.61+j*.067,-.738,.134,.035,.131,.03,GOLD,-.37)
    # Auxiliary housings, battered current collector, slack wire.
    box(.06,1.213,-1.68,1.37,.228,1.56,STEEL)
    for j in 12: box(.0,1.32,-1.08-j*.113,1.22,.067,.057,SALT)
    for s in [-1,1]:
        bar(Vector3(.36*s,1.1,-3.83),Vector3(.36*s,1.7,-2.52),.042,OXIDE)
        bar(Vector3(.36*s,1.7,-2.52),Vector3(.35*s-.15,1.74,-3.36),.041,RUBBER)
    box(-.19,1.749,-3.372,1.853,.086,.089,RUST,.147)
    var wire := Vector3(-1.111,.903,.112)
    for j in range(1,19):
        var t := j/18.0
        var tip := Vector3(-1.111+1.804*t,.903-.654*sin(t*PI)-.347*t,.17+.082*sin(t*PI))
        bar(wire,tip,.012,RUBBER)
        wire=tip
    tissue=3.
    for j in 15:
        ivy(Vector3(-1.05+j*.029,1.052,.17),rng.randi_range(5,26))
    for j in 9:
        ivy(Vector3(.754+j*.04,.954,.192),rng.randi_range(4,19))
    for j in 43:
        ivy(Vector3(1.291,1.059,-.056-j*.14),rng.randi_range(2,13) if j%11>5 else rng.randi_range(8,32),true)
    for j in 20:
        ivy(Vector3(rng.randf_range(-.85,.84),1.239,rng.randf_range(-3.8,-.22)),3)
    var mat=weathered()
    st.set_material(mat)
    st.generate_normals()
    st.index()
    var visual := MeshInstance3D.new()
    visual.mesh=st.commit()
    add_child(visual)
    if OS.get_cmdline_user_args().has("--mesh-stats"): print("wreck: ",maxi(visual.mesh.surface_get_array_len(0), visual.mesh.surface_get_array_index_len(0)) / 3," tri ", visual.mesh.surface_get_array_len(0), " vtx")
