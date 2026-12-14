extends Node3D
# Each spray inherits a mix of the terminal volume normal and the whole
# canopy gradient. The contact term is baked once, independent of camera.
const CANOPY = """
shader_type spatial;
render_mode cull_disabled,unshaded;
uniform sampler2D atlas : filter_linear_mipmap, repeat_disable;
uniform bool painted;
varying vec3 shade;
varying vec2 quadrant;
void vertex(){
    vec3 root=MODEL_MATRIX[3].xyz;
    float phase=dot(root.xz,vec2(1.22,.72))+root.y*.81;
    float time=TIME*1.58;
    float wave=sin(phase-time)+.39*sin(time*2.7+root.x*3.5);
    VERTEX.x+=wave*.046*UV.y*UV.y;
    VERTEX.z+=.023*cos(time*2.1+root.z*2.5)*UV.y;
    float slot=floor(COLOR.a*3.+.5);
    quadrant=vec2(mod(slot,2.),floor(slot/2.));
    shade=vec3(COLOR.r+.068*UV.y+.018*wave,COLOR.gb);
}
void fragment(){
    float value=.51;
    vec3 tint=vec3(1.);
    if(painted){
        vec3 texel=texture(atlas,(vec2(UV.x,1.-UV.y)*.965+.0175+quadrant)*.5,-.26).rgb;
        float coverage=max(texel.r,max(texel.g,texel.b));
        if(coverage<.217){discard;}
        value=smoothstep(.18,.91,coverage);
        tint=mix(vec3(1.),texel/max(.21,coverage),.23);
    }else{
        vec2 p=vec2(abs(UV.x-.5),UV.y);
        float d=length((p-vec2(0.,.716))*vec2(2.1,1.));
        p.x=abs(p.x-.216);
        p.y=abs(fract(p.y*3.+.18)-.5);
        if(d>.209 && length(p*vec2(1.,.58))>.17){discard;}
    }
    float l=shade.x+.21*(value-.48)-.028*abs(UV.x-.5);
    vec3 dark=vec3(.011,.036,.036);
    vec3 cool=vec3(.032,.109,.072);
    vec3 olive=vec3(.128,.226,.078);
    vec3 gold=vec3(.339,.416,.105);
    vec3 light=vec3(.623,.59,.207);
    vec3 c=mix(dark,cool,smoothstep(.04,.34,l));
    c=mix(c,olive,smoothstep(.26,.55,l));
    c=mix(c,gold,smoothstep(.50,.77,l));
    c=mix(c,light,smoothstep(.73,1.03,l));
    c=mix(c,c*vec3(1.45,.80,.55),shade.y*.69);
    c*=mix(.64,1.01,shade.z)*(.77+.43*value);
    ALBEDO=c*tint;
}
"""

var r:=RandomNumberGenerator.new()
var foliage:=[]
var templates:Array=[]
var sun_dir:=Vector3(.30,.83,-.43).normalized()
var bark:=SurfaceTool.new()
var has_atlas:=false
var lean:float
var sweep:float

func vec(a:Array,i:int)->Vector3:
    return Vector3(a[i],a[i+1],a[i+2])

func drift(q:Vector3)->Vector3:
    var h:=maxf(0.,q.y-1.8)
    return q+Vector3(lean*h*.21+q.x*.24, (.26*q.x*sweep+.07*q.z)*minf(1.,h)-.16*h,.12*h*sweep)

# Resample only the thicker continuous centreline as a smooth tube.
# A tapered double-sided strip suffices for forks and roots at this scale.
func limb_sections(source:Array,root:Vector3,yaw:Basis,scale_k:float,phase:float):
    var rows:=[]
    var near:=root.z> -18. and scale_k>.5
    var i:=0
    while i<source.size():
        var end:=i+1
        while end<source.size() and vec(source[end-1],3)==vec(source[end],0):
            end+=1
        var trunk:bool=source[i][6]>.155
        var stride:=(2 if near else 4) if trunk else (2 if near else 5)
        while i<end:
            var j:=mini(end,i+stride)
            var row:Array=source[i].slice(0,3)+source[j-1].slice(3,6)+[source[i][6],source[j-1][7]]
            if trunk: rows.append(row)
            else:
                var a:=root+drift(yaw*vec(row,0))*scale_k
                var b:=root+drift(yaw*vec(row,3))*scale_k
                twig(a,b,row[6]*scale_k,row[7]*scale_k)
            i=j
    trunk_mesh(rows,root,yaw,scale_k,phase,7 if near else 4)

func trunk_mesh(rows:Array,root:Vector3,yaw:Basis,scale_k:float,phase:float,count:int):
    var last:=Vector3.INF
    var rim:Array[Vector3]=[]
    var axis:=Vector3.UP
    for i in rows.size():
        var row:Array=rows[i]
        var a:=root+drift(yaw*vec(row,0))*scale_k
        var b:=root+drift(yaw*vec(row,3))*scale_k
        var w:=float(row[6])*scale_k
        var v:=float(row[7])*scale_k
        var tangent:=(b-a).normalized()
        if last!=a:
            axis=tangent
            rim.clear()
            var initial:=axis.cross(Vector3.BACK if absf(axis.z)<.9 else Vector3.UP).normalized()
            for j in count: rim.append(initial.rotated(axis,TAU*j/count))
            a-=tangent*w*.49
        var next:=tangent
        if i+1<rows.size() and vec(rows[i+1],0)==vec(row,3):
            var c:=root+drift(yaw*vec(rows[i+1],3))*scale_k
            next=(tangent+(c-b).normalized()).normalized()
        var rotate_ring:=Basis(Quaternion(axis,next))
        var newer:Array[Vector3]=[]
        for n in rim: newer.append(rotate_ring*n)
        for j in count:
            var shade:=Color("635344").srgb_to_linear()*(.83+.15*sin(4.*TAU*j/count+phase)+.11*cos(3.*TAU*j/count))
            bark.set_color(shade)
            for k in [0,1,2,2,3,0]:
                var m:int=j-1 if k==0 or k==1 else j
                var tail:bool=k==0 or k==3
                var n:=rim[m] if tail else newer[m]
                bark.set_normal(n)
                bark.add_vertex(a+n*w if tail else b+n*v)
        axis=next
        rim=newer
        last=b

func twig(a:Vector3,b:Vector3,w:float,v:float):
    var dir:=(b-a).normalized()
    var side:=dir.cross(Vector3.BACK if absf(dir.z)<.94 else Vector3.UP).normalized()
    bark.set_color(Color("564439").srgb_to_linear())
    bark.set_normal(Vector3(.21,.64,.74))
    var p:=a-dir*w*.6
    for pt in [p-side*w,p+side*w,b+side*v,b+side*v,b-side*v,p-side*w]:
        bark.add_vertex(pt)

func plant(index:int,x:float,z:float,scale_k:float):
    var root:=Vector3(x,-.036,z)
    var yaw:=Basis(Vector3.UP,r.randf()*TAU)
    var tree:Dictionary=templates[index%3]
    var age:=r.randf_range(.035,.63)
    lean=r.randf_range(-1.28,1.28)
    sweep=r.randf_range(-.9,.9)
    var phase:=r.randf()*TAU
    var lod:=z< -24.
    var close:=z> -16. and scale_k>.51
    limb_sections(tree.limbs,root,yaw,scale_k,phase)
    var centers:Array[Vector3]=[]
    var scales:Array[Vector3]=[]
    for row in tree.clumps:
        centers.append(drift(yaw*vec(row,0)))
        scales.append(vec(row,3).abs()*Vector3(r.randf_range(.79,1.23),r.randf_range(.49,.88),r.randf_range(.72,1.03)))
    for k in centers.size():
        var center:=centers[k]
        var size:=scales[k]
        var local_age:=age+r.randf_range(-.03,.35)
        var occluders:=[]
        for i in centers.size():
            if i!=k and center.distance_squared_to(centers[i])<6.2:
                occluders.append(i)
        var count:=7 if lod else (16 if close else 11)
        for i in count:
            var h:=(i+.5)/count*2.-1.
            var spin:=2.39996*i+phase
            var normal:=Vector3(cos(spin)*sqrt(1.-h*h),h,sin(spin)*sqrt(1.-h*h))
            var dir:=normal.rotated(Vector3.BACK,sweep*.31)
            var q:=center+dir*size*r.randf_range(.49,1.08)
            var body:=(q-Vector3(0,4.67,0)).normalized()
            var light:=.41+normal.dot(sun_dir)*.24+body.dot(sun_dir)*.19+(q.y-4.7)*.076
            for j in occluders:
                var delta:Vector3=(q+sun_dir*.48-centers[j])/scales[j]
                light-=.125*maxf(0.,1.33-delta.length_squared())
            light+=r.randf_range(-.081,.075)
            var local:=root+q*scale_k
            var span:=scale_k*r.randf_range(1.15,1.75)*(1.39 if lod else (1. if close else 1.19))
            if not has_atlas: span*=.79
            var pitch:=r.randf_range(-.95,.95)
            var angle:=r.randf_range(-1.02,1.02)
            var roll:=-atan2(dir.x,dir.y)+r.randf_range(-.85,.85)
            var turn:=Basis.from_euler(Vector3(pitch,angle,roll))
            var cell:=r.randi_range(0,3) if i%3==0 else (3 if i%2==0 else 0)
            var tint:=Color(clampf(light,.008,.96),local_age,r.randf_range(.41,.99),cell/3.)
            foliage.append([Transform3D(turn*span,local),tint])
        if k%3==1 and not lod:
            var start:=root+center*scale_k
            var droop:=Vector3(.24,-.39,.03)*scale_k
            for j in 3:
                twig(start,start+droop,.015*scale_k,.008*scale_k)
                start+=droop
                droop.x*=.53
                var turn:=Basis.from_euler(Vector3(.41,phase*.91,PI+.21*j))
                foliage.append([Transform3D(turn*scale_k*(.71-j*.134),start),Color(.19,age,.71,.33)])

func card()->ArrayMesh:
    var st:=SurfaceTool.new()
    st.begin(Mesh.PRIMITIVE_TRIANGLES)
    for uv in [Vector2.ZERO,Vector2.DOWN,Vector2.ONE,Vector2.ONE,Vector2.RIGHT,Vector2.ZERO]:
        st.set_uv(uv)
        st.set_normal(Vector3.BACK)
        st.add_vertex(Vector3(uv.x-.5,uv.y-.46,-.12*uv.y))
    return st.commit()

func submit(data:Array,mesh:Mesh,material:Material):
    var mm:=MultiMesh.new()
    mm.transform_format=MultiMesh.TRANSFORM_3D
    mm.use_colors=true
    mm.mesh=mesh
    mm.instance_count=data.size()
    for i in data.size():
        mm.set_instance_transform(i,data[i][0])
        mm.set_instance_color(i,data[i][1])
    var node:=MultiMeshInstance3D.new()
    node.multimesh=mm
    node.material_override=material
    node.extra_cull_margin=.25
    add_child(node)
    data.clear()

func build():
    r.seed=733
    bark.begin(Mesh.PRIMITIVE_TRIANGLES)
    var tex:ImageTexture
    if FileAccess.file_exists("res://demos/afterrain/art/leaves.png"):
        var img:=Image.load_from_file("res://demos/afterrain/art/leaves.png")
        if img and not img.is_empty():
            img.generate_mipmaps()
            tex=ImageTexture.create_from_image(img)
            has_atlas=true
    templates=JSON.parse_string(FileAccess.get_file_as_string("res://demos/afterrain/art/crowns.json"))
    var clusters:={}
    for item in [[0,8.96,-5.73,.98],[1,-7.72,-6.45,1.25],[2,-7.58,-16.4,.77],[1,9.56,-10.1,.63],[0,-10.55,-23.,.91],[2,14.86,-21.,.84],[1,-7.89,-37.,.76],[0,18.9,-33.,1.03],[2,-8.5,-46.,1.44],[1,24.3,-46.,1.01],[1,-7.6,-12.9,.38],[2,6.14,-15.2,.58],[2,-8.4,-5.4,.47],[2,10.6,-6.2,.36],[0,-6.7,-2.1,.26]]:
        var tile:=Vector2i(signi(int(item[1])),floori(-item[2]/16.))
        if not clusters.has(tile): clusters[tile]=[]
        foliage=clusters[tile]
        plant(item[0],item[1],item[2],item[3])
    var solid:=StandardMaterial3D.new()
    solid.vertex_color_use_as_albedo=true
    solid.roughness=.96
    solid.cull_mode=BaseMaterial3D.CULL_DISABLED
    bark.set_material(solid)
    var wood:=MeshInstance3D.new()
    wood.mesh=bark.commit()
    add_child(wood)
    var shader:=Shader.new()
    shader.code=CANOPY
    var leaves:=ShaderMaterial.new()
    leaves.shader=shader
    leaves.set_shader_parameter("painted",has_atlas)
    if has_atlas: leaves.set_shader_parameter("atlas",tex)
    var spray:=card()
    for tile in clusters: submit(clusters[tile],spray,leaves)
    templates.clear()
    if OS.get_cmdline_user_args().has("--botany-stats"):
        var triangles:=0
        for child in get_children():
            if child is MeshInstance3D:
                triangles+=child.mesh.surface_get_array_len(0)/3
            if child is MultiMeshInstance3D:
                triangles+=child.multimesh.instance_count*child.multimesh.mesh.surface_get_array_len(0)/3
        print("trees triangles ",triangles)
