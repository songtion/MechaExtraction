@tool
extends RefCounted

# This file runs on the build host. Nothing in the gameplay scripts
# depends on SurfaceTool, triangulation or polygon clipping for breakage.
const PATH="res://scripts/afterrain/collapse.bin"
const GlassBreak=preload("res://scripts/afterrain/fx/glass_break.gd")
const STEP=3.47
const HALF=5.38
const COLUMN_LENGTH=1.29
var mesh_cache:Dictionary={}
var fracture_mesh:=false
var profile:=-1
var component:=0.
var rng:=RandomNumberGenerator.new()

func compile_library() -> PackedByteArray:
	if not ClassDB.class_has_method(&"AfterRainBuildings",&"bake"):
		push_error("Use the DeepBlue editor to bake AfterRain structures.")
		return PackedByteArray()
	var data:Dictionary=ClassDB.class_call_static(&"AfterRainBuildings",&"bake")
	if not data.has_all(["fractures","rims","contours"]) or data.version!=7:
		push_error("Incomplete fracture bake or old editor. Rebuild the DeepBlue engine.")
		return PackedByteArray()
	var modules:Dictionary={}
	for kind in [0,2,3,4]:
		for variation in (1 if kind in [0,3] else 9):
			modules[Vector2i(kind,variation)]=module_mesh(kind,variation).surface_get_arrays(0)
	data.modules=modules
	data.shards=[]
	for coarse in [false,true]:
		var shards:=[]
		for polygon in GlassBreak.fragments(Vector3.ZERO,Rect2(-1.,-1.,2.,2.),0.,1.,coarse):
			var fragment:=GlassBreak.piece(polygon,null)
			if not fragment: continue
			var surface:Array=fragment.get_child(0).mesh.surface_get_arrays(0)
			var points:PackedVector3Array=fragment.get_child(1).shape.points
			shards.append([surface,points,fragment.position,fragment.mass])
			fragment.free()
		data.shards.append(shards)
	data.chips=[]
	data.pits=[]
	rng.seed=311
	for i in 6: data.chips.append(broken_stone().surface_get_arrays(0))
	for i in 4:
		var pit:=bowl(1.,i%2==1)
		data.pits.append([pit.surface_get_arrays(0),pit.get_faces()])
	data.steel=[]
	rng.seed=423
	for i in 9:
		var theta:=TAU*i/9.+rng.randf_range(-.16,.16)
		var radial:=Vector3(cos(theta),0.,sin(theta))
		var root:=radial*.966-Vector3.UP*.086
		var elbow:=root-radial*rng.randf_range(.13,.39)+Vector3.UP*.048
		var tip:=elbow-radial*.13+Vector3(rng.randf_range(-.14,.11),rng.randf_range(-.21,.17),.16)
		for j in 2:
			var a:=root if j==0 else elbow
			var b:=elbow if j==0 else tip
			var rot:=Basis(Quaternion(Vector3.UP,(b-a).normalized()))
			data.steel.append(Transform3D(rot*Basis.from_scale(Vector3(1.,a.distance_to(b),1.)),(a+b)*.5))
	# Same framing as FileAccess.store_var, without any Object references.
	var bytes:=var_to_bytes(data)
	var out:=PackedByteArray()
	out.resize(4)
	out.encode_u32(0,bytes.size())
	out.append_array(bytes)
	print("AFTER_RAIN_BAKED plans=",data.plans.size()," modules=",modules.size()," shards=",data.shards[0].size()+data.shards[1].size()," bytes=",out.size())
	return out

func module_mesh(kind:int,variant:=0) -> ArrayMesh:
	var key:=Vector2i(kind,variant)
	if mesh_cache.has(key): return mesh_cache[key]
	var st:=SurfaceTool.new()
	fracture_mesh=kind!=0
	profile=variant if kind in [2,4] else -1
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var h:=HALF*.5
	if kind in [0,3]:
		component=-1.
		part(st,Vector3(0.,STEP-.175,0.),Vector3(HALF-.012,.342,HALF-.012),0)
		for i in 5:
			part(st,Vector3(i*1.14-2.31,STEP-.408,0.),Vector3(.144,.166,HALF-.026),1)
		component=0.
		for x in [-2.37,2.37]:
			for z in [-2.37,2.37]:
				var length_y:=3.12 if kind==0 else .46+.18*sin(x+z)
				part(st,Vector3(x,3.12-length_y*.5,z),Vector3(.44,length_y,.44),0)
		if kind==3:
			for i in 2:
				component=-2.-i
				part(st,Vector3(0.,2.95,h-.126),Vector3(HALF-.04,.33,.24),0,Basis(Vector3.UP,i*PI*.5))
	if kind in [0,2]:
		for side in (2 if kind==0 else 1):
			component=-2.-side
			var turn:=Basis(Vector3.UP,PI*.5*side)
			var shift:=Vector3.ZERO if kind==0 else Vector3(0.,-.61,-h+.13)
			part(st,Vector3(0.,.58,h-.19)+shift,Vector3(HALF-.02,1.14,.29),0,turn)
			part(st,Vector3(0.,1.16,h-.13)+shift,Vector3(HALF-.02,.12,.43),0,turn)
			part(st,Vector3(0.,.18,h-.022)+shift,Vector3(HALF-.02,.09,.075),1,turn)
			if kind==2:
				# Folded frames stay attached to one edge of the parapet.
				for j in 6:
					if (j+variant)%3==0: continue
					var start:=Vector3(-2.36+j*.786,.53,-.1)
					var knee:=start+Vector3.UP*(.16+.1*absf(sin(variant+j)))
					tie(st,start,knee)
					tie(st,knee,knee+Vector3(.21*cos(j),.12+.31*absf(sin(j)),.24*sin(variant+j)))
				continue
			part(st,Vector3(0.,2.95,h-.126),Vector3(HALF-.04,.33,.24),0,turn)
			part(st,Vector3(0.,2.01,h-.38),Vector3(HALF-.43,1.61,.046),2,turn)
			for j in 7:
				part(st,Vector3(-2.36+j*.786,2.,h-.248),Vector3(.069,1.59,.22),1,turn)
			part(st,Vector3(0.,2.43,h-.305),Vector3(4.76,.063,.114),1,turn)
			part(st,Vector3(-2.34,1.66,h+.027),Vector3(.14,3.32,.177),1,turn)
	if kind==4:
		part(st,Vector3.ZERO,Vector3(.43,COLUMN_LENGTH,.43),0)
		for x in [-.14,.14]:
			for z in [-.14,.14]:
				var root:=Vector3(x,COLUMN_LENGTH*.5,z)
				tie(st,root,root+Vector3(.08*sin(variant+z),.17+.13*cos(variant+x),.12*sin(x)))
	st.index()
	var mesh:=st.commit()
	mesh_cache[key]=mesh
	return mesh

# Exposed column ends and spandrels keep their original steelwork.
# The broken concrete tapers to two separately spalled end rings.
func broken_run(st:SurfaceTool,center:Vector3,size:Vector3):
	var length:=size.max_axis_index()
	var axis:=Vector3.ZERO
	axis[length]=1.
	var across:=Vector3.RIGHT if length==1 else Vector3.UP
	var depth:=axis.cross(across)
	var a:=size.dot(across.abs())*.5
	var b:=size.dot(depth.abs())*.5
	var half:=size[length]*.5
	var rings:=[]
	const SAMPLES=24
	for side:float in [-1.,1.]:
		var ring:=PackedVector3Array()
		for j in SAMPLES:
			var angle:=TAU*j/SAMPLES
			var radial:=Vector2.from_angle(angle)
			var edges:=radial/maxf(absf(radial.x),absf(radial.y))
			var seed:=float(profile*41+j*7)+side*33.
			var inset:=.094+.062*sin(seed*2.37)+.026*cos(seed)
			var reach:=half*(1.-inset)+edges.x*half*.06*side
			var lip:=(across*edges.x*a+depth*edges.y*b)*(.882+.097*cos(seed*3.14))
			ring.append(center+axis*reach*side+lip)
		rings.append(ring)
		var tip:Vector3=center+axis*half*.89*side
		for i in SAMPLES:
			var j:=(i+1)%SAMPLES
			if side>0.: facet(st,tip,ring[j],ring[i])
			else: facet(st,tip,ring[i],ring[j])
	# Chip the long arrises as well as the snapped ends. Sample around a
	# cylinder so the last panel meets the first with no discontinuity.
	var stone:=FastNoiseLite.new()
	stone.seed=937+profile*59+length*17
	stone.frequency=1.6
	stone.fractal_octaves=3
	var segments:=clampi(ceili(half*8.),5,23)
	var previous:PackedVector3Array=rings[0]
	for s in range(1,segments+1):
		var next:PackedVector3Array=rings[1] if s==segments else PackedVector3Array()
		if s<segments:
			var t:=float(s)/segments
			for j in SAMPLES:
				var radial:=Vector2.from_angle(TAU*j/SAMPLES)
				var point:Vector3=rings[0][j].lerp(rings[1][j],t)
				var along:=axis.dot(point-center)
				var gauge:=point-center-axis*along
				var grain:=stone.get_noise_3d(radial.x,radial.y,along)
				var loss:=clampf(.045-grain*.28,0.,.28)
				next.append(point-gauge*loss)
		for i in SAMPLES:
			var j:=(i+1)%SAMPLES
			facet(st,previous[i],next[i],next[j])
			facet(st,previous[i],next[j],previous[j])
		previous=next

func facet(st:SurfaceTool,a:Vector3,b:Vector3,c:Vector3):
	var normal:=(c-a).cross(b-a).normalized()
	for v in [a,b,c]:
		st.set_normal(normal)
		st.set_uv(Vector2(v.x,v.z)/HALF+Vector2.ONE*.5)
		st.set_uv2(Vector2(0.,1.))
		st.add_vertex(v)

func tie(st:SurfaceTool,a:Vector3,b:Vector3):
	var basis:=Basis(Quaternion(Vector3.UP,(b-a).normalized()))
	part(st,basis.transposed()*((a+b)*.5),Vector3(.027,a.distance_to(b),.027),1,basis)

func part(st:SurfaceTool,center:Vector3,size:Vector3,kind:int,turn:=Basis.IDENTITY):
	if kind==0 and profile>=0:
		broken_run(st,center,size)
		return
	var corners:=[Vector2(-1.,-1.),Vector2(-1.,1.),Vector2(1.,1.),Vector2(1.,-1.)]
	for axis in [Vector3.RIGHT,Vector3.UP,Vector3.BACK,Vector3.LEFT,Vector3.DOWN,Vector3.FORWARD]:
		var u:=Vector3.UP.cross(axis) if absf(axis.y)<.9 else Vector3.RIGHT
		var v:Vector3=axis.cross(u)
		for k in [0,1,2,0,2,3]:
			var c:Vector2=corners[k]
			st.set_normal(turn*axis)
			st.set_uv(c*.5+Vector2.ONE*.5)
			st.set_uv2(Vector2(kind,component if profile<0 else 1.))
			st.add_vertex(turn*(center+(axis+u*c.x+v*c.y)*size*.5))

func bowl(radius:float,wall:bool) -> ArrayMesh:
	var points:=PackedVector2Array()
	var heights:=PackedFloat32Array()
	var colors:=PackedColorArray()
	for i in 480:
		var angle:=TAU*i*.618034
		var r:=sqrt(rng.randf())*.868
		if i>=300:
			angle=TAU*(i%60+rng.randf_range(-.23,.23))/60.
			r=[.864,.948,1.13][(i-300)/60]
		var jagged:=.096*sin(3.*angle+.8)+.058*cos(7.*angle)+.03*sin(13.*angle)
		var radial:=r*(1.+jagged)+rng.randf_range(-.016,.016)
		var uv:=Vector2.from_angle(angle)*radial
		var inner:=smoothstep(.34,.91,r+.38*jagged)
		var chip:=rng.randf_range(-.025,.027)
		var y:=lerpf(-.296,-.018,inner)+chip*(.43+inner)
		if i>=360: y=rng.randf_range(.013,.077) if i<420 else -.018
		if wall: y=clampf(y*radius*1.26,-.42,.054)/radius
		points.append(uv)
		heights.append(y)
		var tone:=lerpf(.24,1.,inner)*rng.randf_range(.74,1.21)
		if wall: tone*=lerpf(.56,1.23,smoothstep(.54,.95,r))
		colors.append(Color(.98*tone,.96*tone,.89*tone))
	var faces:=Geometry2D.triangulate_delaunay(points)
	var tool:=SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_smooth_group(-1)
	for i in range(0,faces.size(),3):
		var a:=faces[i]
		var b:=faces[i+1]
		var c:=faces[i+2]
		if (points[b]-points[a]).cross(points[c]-points[a])<0.:
			b=faces[i+2]
			c=faces[i+1]
		for index in [a,b,c]:
			var point:=points[index]
			tool.set_uv(point*radius*.85)
			tool.set_color(colors[index])
			tool.add_vertex(Vector3(point.x,heights[index],point.y)*radius)
	tool.generate_normals()
	tool.generate_tangents()
	return tool.commit()

func broken_stone() -> ArrayMesh:
	var tool:=SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_smooth_group(-1)
	var edge:=PackedVector3Array()
	for i in 7:
		var a:=i*TAU/7.
		edge.append(Vector3(cos(a)*.72,rng.randf_range(-.15,.18),sin(a)*.58)*rng.randf_range(.73,1.23))
	for end in [-1.,1.]:
		var tip:=Vector3(rng.randf_range(-.25,.26),end*.46,rng.randf_range(-.26,.19))
		for i in 7:
			var left:=edge[i]
			var right:=edge[(i+1)%7]
			var shade:=rng.randf_range(.43,1.08)
			for p in ([tip,left,right] if end>0. else [tip,right,left]):
				tool.set_color(Color(shade,shade*.93,shade*.83))
				tool.set_uv(Vector2(p.x,p.z)*.36)
				tool.add_vertex(p)
	tool.generate_normals()
	tool.generate_tangents()
	return tool.commit()
