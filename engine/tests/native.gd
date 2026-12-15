extends SceneTree

# Run with the fork's console executable and --headless --script.
var failures := 0

func check(ok: bool, message: String) -> void:
	if not ok:
		failures += 1
		push_error(message)

func _initialize() -> void:
	if not ClassDB.class_exists(&"AfterRainField") or not ClassDB.class_exists(&"AfterRainPage"):
		push_error("Missing AfterRain module")
		quit(1)
		return
	call_deferred("run")

func run() -> void:
	test_field()
	test_fracture_bake()
	# Includes share the global namespace of the parent shader. Compile
	# every receiver here, including glass, before starting a long capture.
	for receiver in ["architecture","facade","skyline","sprig","bark","regional","outcrop","envelope","foundry","pane","recess","sash","street","fx/structure","works","fx/breach"]:
		var program:Shader=load("res://scripts/afterrain/"+receiver+".gdshader")
		check(program!=null and not program.get_shader_uniform_list().is_empty(),"Invalid fracture shader "+receiver)
	test_geometry()
	test_detail()
	test_atmosphere()
	test_damage()
	await test_buildings()
	await test_load_paths()
	await test_local_seats()
	await test_view()
	await test_landings()
	print("AFTER_RAIN_NATIVE failures=", failures)
	quit(1 if failures else 0)

func test_atmosphere():
	var control: RefCounted = ClassDB.instantiate(&"AfterRainAtmosphere")
	var shared := Environment.new()
	var key := DirectionalLight3D.new()
	var preset := {"density":.001,"direct":2.,"shadows":155.}
	control.call("configure",shared,key,preset,true,true)
	check(shared.ssr_enabled and shared.volumetric_fog_enabled and is_equal_approx(key.directional_shadow_max_distance,155.),"Missing shared atmosphere")
	control.call("weather",Vector4(1,0,.4,0),0.)
	check(shared.fog_density>.005 and key.light_energy<1.,"Rain did not attenuate daylight")
	preset.sheltered=true
	control.call("configure",shared,key,preset,false,false)
	control.call("weather",Vector4.ONE,3.)
	check(is_equal_approx(shared.fog_density,.001) and is_equal_approx(key.light_energy,2.),"Indoor sunlight followed outdoor weather")
	check(not shared.ssr_enabled and not shared.sdfgi_enabled and not shared.volumetric_fog_enabled,"Unsupported renderer enabled Forward+")
	key.free()

func test_detail() -> void:
	var builder:RefCounted=ClassDB.instantiate(&"AfterRainDetail")
	if not builder:
		check(false,"Missing detail builder")
		return
	var path:=PackedVector4Array([Vector4(3,11,.05,0),Vector4(0,0,0,.29),Vector4(.1,1,.1,.17),Vector4(0,2,.3,.07)])
	var trees:Array=builder.call("forest",[path,PackedVector4Array(),path])
	check(trees.size()==3 and trees[1]==null,"Empty forest cell lost its slot")
	var a:Array=trees[0].surface_get_arrays(0)
	var b:Array=trees[2].surface_get_arrays(0)
	var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX]
	check(vertices==b[Mesh.ARRAY_VERTEX] and a[Mesh.ARRAY_INDEX]==b[Mesh.ARRAY_INDEX],"Tree workers produced inconsistent meshes")
	check(vertices.size()==9*21 and trees[0].surface_get_array_index_len(0)==8*20*6,"Unexpected trunk tessellation")
	for i in range(0,vertices.size(),21):
		check(vertices[i].is_equal_approx(vertices[i+20]),"Open tree bark UV seam")
	var twig:ArrayMesh=builder.call("sprig")
	check(twig.surface_get_array_index_len(0)>500,"Folded leaves missing")
	var stamp:Image=builder.call("ground_contacts",PackedVector4Array([Vector4(.125,.125,.25,1.3),Vector4(0,1,.6,.9)]))
	check(stamp.get_pixel(2051,2048).r>.7 and stamp.get_pixel(2048,2051).r<.01,"Street contact orientation")
	print("DETAIL_GEOMETRY_OK rings=9 sprig_triangles=",twig.surface_get_array_index_len(0)/3)

func test_buildings() -> void:
	var world:RefCounted=ClassDB.instantiate(&"AfterRainBuildings")
	var grid:RefCounted=ClassDB.instantiate(&"AfterRainPlumeGrid")
	if not world or not grid:
		check(false,"Missing building or plume module")
		return
	var size:=Vector3(8.,7.,8.)
	var first:Dictionary=world.call("support",Vector3(4.,0.,4.),size,1.1)
	check(not first.failed and first.lean.x>0 and first.lean.z>0,"Lost corner should produce a moment")
	var second:Dictionary=world.call("support",Vector3(4.,0.,-4.),size,1.1)
	check(second.failed and second.lean.x>0 and absf(second.lean.z)<.01,"Lost edge should tilt the core")
	var podium:RefCounted=ClassDB.instantiate(&"AfterRainBuildings")
	var heavy:Dictionary
	for i in 4:
		heavy=podium.call("support",Vector3(32.,.8,150.),Vector3(300.,15.,300.),2.38)
	check(not heavy.failed,"Localized hits at one bay demolished the entire podium")
	var test_root:=Node3D.new()
	root.add_child(test_root)
	var body:=StaticBody3D.new()
	test_root.add_child(body)
	var shape:=CollisionShape3D.new()
	shape.set_meta("map_member",true)
	shape.shape=BoxShape3D.new()
	shape.shape.size=size
	body.add_child(shape)
	body.rotate_y(.5)
	check(world.call("build",test_root)==1,"Rotated member not registered")
	var initial:Image=grid.call("bake",test_root)
	var center:=136*272+136
	check(initial.get_pixel(center%1024,center/1024).g==1.,"Cold smoke grid")
	var hit:=body.global_transform*Vector3(0.,-2.,4.)
	for i in 3: world.call("submit",hit,body.global_basis.z,1.,-1,false,false)
	var changes:Array=[]
	for frame in 120:
		await process_frame
		changes.append_array(world.call("poll"))
		if world.call("idle"): break
	check(changes.size()==1 and shape.disabled,"Repeated hits failed to open a single hole")
	if changes.size()==1:
		var change:Dictionary=changes[0]
		check(not change.gone and not change.parts.is_empty(),"Entire wall removed on first cut")
		check(change.plume==0,"Plume index mismatch")
		grid.call("replace",change.plume,change.pose,change.parts)
		grid.call("poll")
		grid.call("replace",change.plume,change.pose,PackedVector3Array())
		var refresh:=0
		for frame in 120:
			await process_frame
			var next:Image=grid.call("poll")
			if not next: continue
			refresh+=1
			var count:=next.get_pixel(center%1024,center/1024).g
			if refresh==1: check(count>0,"Partial shell missing from grid")
			if refresh==2:
				check(count==0.,"Removed structure still blocks smoke")
				break
		check(refresh==2,"Lost a smoke update during a worker job")
	test_root.free()

func test_damage():
	if not ClassDB.class_exists(&"AfterRainDamage"):
		check(false,"Missing AfterRainDamage")
		return
	var field:RefCounted=ClassDB.instantiate(&"AfterRainDamage")
	var bays:RefCounted=ClassDB.instantiate(&"AfterRainDamage")
	check(bays.call("impact",Vector3.ZERO,Vector3.BACK,1,2.,7)==0,"Missing first lite")
	check(bays.call("impact",Vector3.RIGHT*.12,Vector3.BACK,1,1.,8)==1,"Broken through a mullion")
	check(bays.call("impact",Vector3.RIGHT*.16,Vector3.BACK,1,1.,8)==1,"Failed to accumulate within a lite")
	check(field.call("impact",Vector3.ZERO,Vector3.ZERO,1,1.)==-1,"Invalid impact accepted")
	check(field.call("impact",Vector3.ZERO,Vector3.BACK,1,.8)==0,"No pane")
	var image:Image=field.call("atlas")
	var radius:=image.get_pixel(0,128).a
	check(image.get_pixel(63,63).g==1. and image.get_pixel(64,64).g==1.,"Gap across cells")
	check(field.call("impact",Vector3.RIGHT*.02,Vector3.BACK,1,2.)==0,"Failed merge")
	image=field.call("atlas")
	check(image.get_pixel(0,129).a==1. and image.get_pixel(0,128).a>radius,"Pane became a wall")
	check(field.call("impact",Vector3.ZERO,Vector3.FORWARD,1,.8)==1,"Opposite wall merged")
	check(field.call("impact",Vector3.ZERO,Vector3.BACK,2,1.)==2,"Different materials merged")
	for i in range(3,128):
		field.call("impact",Vector3(i*2.,0.,0.),Vector3.UP,4,1.)
	image=field.call("atlas")
	check(field.call("size")==128 and field.call("impact",Vector3(-128.,0.,0.),Vector3.UP,4,1.)==-1,"Capacity overrun")
	check(image.get_pixel(0,129).a==1.,"Old pane restored")

func test_field() -> void:
	var field: RefCounted = ClassDB.instantiate(&"AfterRainField")
	var bounds := PackedVector3Array([Vector3(-4, 0, -4), Vector3(4, 12, 4)])
	var colors := PackedColorArray([Color(.9, .2, .15)])
	check(not field.call("build", PackedVector3Array(), colors), "Bad input accepted")
	check(field.call("build", bounds, colors), "Field setup failed")
	var eye := Vector3(0, 2, 0)
	var sun := Vector3(-.6, .8, 0)
	var power := Vector3.ONE * 3.
	var sky := Vector3.ONE * .25
	var first: Image = field.call("update", eye, sun, power, sky)
	check(first.get_size() == Vector2i(32, 192), "Atlas dimensions")
	check(first.get_pixel(16, 16).a == 0., "A solid voxel received a probe")
	var lit := first.get_pixel(13, 16)
	check(lit.a == 1. and lit.r > lit.g, "No red bounce outside the west wall")
	check(field.call("update", eye, sun, power, sky) == null, "Rebuilt at rest")
	var opposite := Vector3(-sun.x, sun.y, 0.)
	var shadow: Image = field.call("update", eye, opposite, power, sky)
	check(shadow.get_pixel(13, 16).r < lit.r, "Moving the sun did not relight the wall")
	var shifted: Image = field.call("update", eye + Vector3(2, 0, 0), opposite, power, sky)
	var counters: Dictionary = field.call("stats")
	check(counters.updated_probes == 32 * 6, "A one-cell move should refresh one slab")
	check(shifted.get_pixel(12, 16) == shadow.get_pixel(13, 16), "Cache drift on scroll")
	var back: Image = field.call("update", eye, sun, power, sky)
	check(first.get_data() == back.get_data(), "Field changed after a round trip")
	print("FIELD ", counters, " lit=", lit, " shadow=", shadow.get_pixel(13, 16))

func test_geometry() -> void:
	var page: RefCounted = ClassDB.instantiate(&"AfterRainPage")
	var target := MeshInstance3D.new()
	var camera := Camera3D.new()
	root.add_child(camera)
	root.add_child(target)
	var vertices := PackedVector3Array()
	var normals := PackedVector3Array()
	var tangents := PackedFloat32Array()
	var colors := PackedColorArray()
	for i in 96:
		var x := float(i % 12) * .25
		var y := float(i / 12) * .25
		var width := .04 if i % 2 else .25
		for p in [Vector3(x,y,0),Vector3(x,y+.25,0),Vector3(x+width,y+.25,0),Vector3(x+width,y,0)]:
			vertices.append(p)
			normals.append(Vector3.BACK)
			tangents.append_array(PackedFloat32Array([1,0,0,1]))
			colors.append(Color.WHITE)
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vertices
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TANGENT] = tangents
	arrays[Mesh.ARRAY_COLOR] = colors
	check(not page.call("build", []), "Invalid mesh accepted")
	check(page.call("build", arrays), "Page setup failed")
	for distance in [10., 10., 90., 210., 10.]:
		camera.position = Vector3(1, 1, distance)
		page.call("refresh", target, camera.position, camera.get_frustum(), 700.)
		var stats: Dictionary = page.call("stats")
		var expected := 192 if distance == 10. else (96 if distance == 90. else 0)
		check(stats.resident_triangles == expected, "Wrong cut at " + str(distance))
		check((target.mesh == null) == (expected == 0), "GPU residency mismatch")
	var result: Dictionary = page.call("stats")
	check(result.uploads == 3 and result.clusters >= 2, "Unnecessary upload or missing hierarchy")
	camera.position.z = 30.
	camera.rotation.y = PI
	page.call("refresh", target, camera.position, camera.get_frustum(), 700.)
	check(target.mesh == null, "Frustum rejected no geometry")
	print("GEOMETRY ", result)
	target.free()
	camera.free()

func test_load_paths() -> void:
	for mode in ["left","right","upper","base"]:
		var world:RefCounted=ClassDB.instantiate(&"AfterRainBuildings")
		var body:=StaticBody3D.new()
		var shape:=CollisionShape3D.new()
		root.add_child(body)
		body.rotate_y(.61)
		body.position=Vector3(12.,7.4,-9.)
		shape.set_meta("map_member",true)
		shape.shape=BoxShape3D.new()
		shape.shape.size=Vector3(12.,14.8,10.)
		body.add_child(shape)
		check(world.call("build",body)==1,"Missing test member")
		var impact:=Vector3(0.,-6.5,5.)
		var side:=1. if mode=="right" else -1.
		if mode=="base":
			for i in 3:
				world.call("submit",body.global_transform*impact,body.global_basis.z,1.,-1,false,false)
		if mode in ["right","left"]:
			impact.x=5.8*side
			for i in 2:
				world.call("submit",body.global_transform*impact,body.global_basis.z,1.66,-1,false,true)
		else:
			for x in [-1.2,1.2]:
				var point:=Vector3(x,-3. if mode=="upper" else -6.5,5.)
				world.call("submit",body.global_transform*point,body.global_basis.z,1.66,-1,false,true)
		var changes:Array=[]
		for i in 120:
			await process_frame
			changes.append_array(world.call("poll"))
			if world.call("idle"): break
		check(world.call("idle") and changes.size()==(2 if mode=="base" else 1),"Wrong number of changes for "+mode)
		body.free()
		if changes.is_empty(): continue
		var last:Dictionary=changes.back()
		check(not last.motion.is_empty() and last.motion.motion.size()==last.motion.lower.size()*2,"Missing native motion")
		check(last.detached and last.gone==(mode=="base") and last.lean.z>0.,"Invalid extent or tilt for "+mode)
		if mode in ["left","right"]:
			check(last.corner==(0 if side>0. else 3) and last.lean.x*side>0.,"Mirrored load did not reverse lean")
		elif mode=="upper":
			check(last.level==1 and last.corner==-1,"Damaged the wrong storey")
			for i in range(0,last.parts.size(),2):
				check(last.parts[i].y+last.parts[i+1].y*.5<=-3.699,"Upper floor still registered")
		var volume:=0.
		for piece in last.pieces:
			volume+=piece.volume
			if mode=="upper": check(piece.bounds.position.y>=-3.701,"Lower floor detached")
			if mode in ["left","right"]: check(piece.bounds.get_center().x*side>0.,"Opposite corner detached")
			if mode=="base":
				for k in range(0,piece.boxes.size(),2):
					var dim:Vector3=piece.boxes[k+1]
					var box:=AABB(piece.bounds.get_center()+piece.boxes[k]-dim*.5,dim)
					check(not box.has_point(impact-Vector3.BACK*.2),"A previous hole was filled in")
		check(volume>0.,"Empty collapse")
		if mode=="base" and changes.size()==2:
			var before:=0.
			for i in range(1,changes[0].parts.size(),2):
				var dim:Vector3=changes[0].parts[i]
				before+=dim.x*dim.y*dim.z
			check(absf(volume-before)<.02,"Detached mass did not match surviving shell")
		print("LOAD_PATH ",mode," level=",last.level," lean=",last.lean," volume=",volume)

func test_view() -> void:
	for component in ["AfterRainCamera","AfterRainLens","AfterRainScreenEffects","AfterRainEffectLights","AfterRainCollapse"]:
		if not ClassDB.class_exists(component):
			check(false,"Missing "+component)
			return
	var rig:RefCounted=ClassDB.instantiate(&"AfterRainCamera")
	var lens:RefCounted=ClassDB.instantiate(&"AfterRainLens")
	var lights:RefCounted=ClassDB.instantiate(&"AfterRainEffectLights")
	var scene:=Node3D.new()
	root.add_child(scene)
	var camera:=Camera3D.new()
	scene.add_child(camera)
	var wall:=StaticBody3D.new()
	scene.add_child(wall)
	wall.position=Vector3(0.,1.3,2.)
	var slab:=CollisionShape3D.new()
	slab.shape=BoxShape3D.new()
	slab.shape.size=Vector3(6.,4.,.1)
	wall.add_child(slab)
	await physics_frame
	await physics_frame
	rig.call("configure",Vector3(1.31,1.29,4.06),57.,1)
	rig.call("follow",camera,Vector3.ZERO,Vector3.ZERO,Basis.IDENTITY,.016,0.,0)
	var wall_stop:=camera.global_position.z
	check(wall_stop>1. and wall_stop<1.91,"Camera clipped through a wall")
	rig.call("follow",camera,Vector3.RIGHT*12.,Vector3.ZERO,Basis.IDENTITY,.016,1.,0)
	check(absf(camera.fov-68.)<.01 and absf(camera.global_position.z-4.38)<.01,"Cut did not reset spring arm")
	var fovs:=[]
	for hz in [30,120]:
		rig.call("reset")
		rig.call("follow",camera,Vector3.RIGHT*12.,Vector3.ZERO,Basis.IDENTITY,.01,0.,0)
		for i in int(hz/10):
			rig.call("follow",camera,Vector3.RIGHT*12.,Vector3.ZERO,Basis.IDENTITY,1./hz,0.,1)
		fovs.append(camera.fov)
	check(absf(fovs[0]-fovs[1])<.002,"FOV depends on frame rate")
	lens.call("sample",camera,.016,true,1)
	var depth:float=lens.call("update",camera,camera.global_position-Vector3.BACK*3.,.016,true,true,1080.)
	check(absf(depth-3.)<.01 and camera.attributes.dof_blur_far_enabled and camera.attributes.dof_blur_amount>.1,"Framed autofocus failed")
	var lamp:=OmniLight3D.new()
	scene.add_child(lamp)
	lights.call("bind_lights",[lamp])
	check(lights.call("pulse",Vector3.ZERO,Color.WHITE,2.,1.,.8),"No impact light")
	check(not lights.call("pulse",Vector3.ZERO,Color.WHITE,1.,1.,.1),"Weaker flash stole the light")
	lights.call("advance",.4)
	check(lamp.visible and lamp.light_energy>0. and lamp.light_energy<2. and lamp.light_color.b<1.,"Missing light falloff")
	lights.call("advance",.42)
	check(not lamp.visible,"Light did not return to pool")
	var transfer:Vector3=ClassDB.class_call_static(&"AfterRainCollapse",&"transfer",4.,2000.)
	check(transfer.x==16000. and transfer.z<transfer.y,"Incorrect impact work")
	print("VIEW_NATIVE wall_stop=",wall_stop," fov30_120=",fovs," focus=",depth," pulse_expired=",not lamp.visible)
	scene.free()

func test_landings() -> void:
	var world:RefCounted=ClassDB.instantiate(&"AfterRainBuildings")
	var body:=StaticBody3D.new()
	root.add_child(body)
	var wall:=CollisionShape3D.new()
	wall.shape=BoxShape3D.new()
	wall.shape.size=Vector3(12.,7.4,10.)
	wall.set_meta("map_member",true)
	wall.position=Vector3.UP*3.7
	body.add_child(wall)
	var run:=Vector3(0.,7.45,8.)
	var ramps:Array[CollisionShape3D]=[]
	for x in [7.1,-7.1]:
		var ramp:=CollisionShape3D.new()
		ramp.shape=BoxShape3D.new()
		ramp.shape.size=Vector3(2.,.6,run.length())
		ramp.set_meta("map_member",true)
		ramp.basis=Basis.looking_at(run.normalized(),Vector3.UP)
		ramp.position=Vector3(x,7.45,4.)-run*.5-ramp.basis.y*.3
		body.add_child(ramp)
		ramps.append(ramp)
	check(world.call("build",body)==3,"Missing sloped deck")
	world.call("submit",Vector3(5.85,.7,5.),Vector3.BACK,1.66,-1,false,true)
	for i in 120:
		await process_frame
		world.call("poll")
		if world.call("idle"): break
	check(ramps[0].disabled and not ramps[1].disabled,"Release only the ramp with a severed roof connection")
	print("LANDING fallen=",ramps[0].disabled," other_retained=",not ramps[1].disabled)
	body.free()

# Every exposed edge of a front face must meet the next fragment
# or the baked wall lining. Interior triangulation edges cancel too.
func seam_vertex(points:Dictionary,v:Vector3) -> Vector2i:
	# Subtracting the local centre at bake time and adding it back can
	# round a shared vertex to opposite sides of the same grid boundary.
	var xy:=Vector2(v.x,v.y)
	var bucket:=Vector2i((xy*500000.).round())
	for dx in range(-1,2):
		for dy in range(-1,2):
			var key:=bucket+Vector2i(dx,dy)
			if points.has(key) and xy.distance_to(points[key])<.000003: return key
	points[bucket]=xy
	return bucket

func count_edge(edges:Dictionary,points:Dictionary,a:Vector3,b:Vector3):
	var p:=seam_vertex(points,a)
	var q:=seam_vertex(points,b)
	if p==q: return
	var key:=Vector4i(p.x,p.y,q.x,q.y) if p<q else Vector4i(q.x,q.y,p.x,p.y)
	edges[key]=edges.get(key,0)+1

func test_fracture_bake():
	var src:=FileAccess.open("res://scripts/afterrain/collapse.bin",FileAccess.READ)
	check(src!=null,"Missing build-time fracture pack")
	if not src: return
	var data:Dictionary=src.get_var(false)
	var total:=0
	var profiles:Dictionary={}
	check(data.version==7 and data.fractures.size()==12 and data.rims.size()==12,"Incomplete noisy fracture library")
	for k in data.fractures.size():
		var layout:Array=data.fractures[k]
		var edges:Dictionary={}
		var points:Dictionary={}
		var rim:PackedVector3Array=data.rims[k][Mesh.ARRAY_VERTEX]
		for i in range(0,rim.size(),24):
			count_edge(edges,points,rim[i+6],rim[i+7])
		var curve:PackedColorArray=data.contours.slice(k*256,(k+1)*256)
		profiles[hash(curve)]=true
		for side in 4:
			var low:=1.
			var high:=0.
			for sample in curve:
				low=minf(low,sample[side])
				high=maxf(high,sample[side])
			check(low>.4 and high<=1. and high-low>.09,"Flat or incomplete fracture edge %d/%d"%[k,side])
		var area:=0.
		var centroid:=Vector3.ZERO
		for shard in layout:
			area+=shard.fraction
			centroid+=shard.fraction*shard.center
			var hull:PackedVector3Array=shard.hull
			var diagonal:=false
			for i in range(0,hull.size(),2):
				var edge:=hull[i]-hull[(i+2)%hull.size()]
				if minf(absf(edge.x),absf(edge.y))>.012: diagonal=true
			check(diagonal and hull.size()>=6 and shard.fraction>.01,"Box or degenerate cell baked")
			var skin:PackedVector3Array=shard.skin[Mesh.ARRAY_VERTEX]
			check(skin.size()>=9 and skin.size()*6+24==shard.mesh[Mesh.ARRAY_VERTEX].size(),"Missing fracture edge or facade")
			for i in range(0,skin.size(),3):
				for j in 3:
					count_edge(edges,points,skin[i+j]+shard.center,skin[i+(j+1)%3]+shard.center)
			total+=1
		check(absf(area-1.)<.0001 and centroid.length()<.0001,"Fracture changed area or centre of mass")
		var unmatched:=0
		for value in edges.values():
			if value!=2: unmatched+=1
		check(unmatched==0,"Unpaired fracture edges %d/%d"%[k,unmatched])
	check(total==48 and profiles.size()==12,"Missing or repeating concrete profiles")
	print("FRACTURE_BAKE cells=",total," profiles=",data.fractures.size())


func test_local_seats():
	for axis in [0,2]:
		var world:RefCounted=ClassDB.instantiate(&"AfterRainBuildings")
		var body:=StaticBody3D.new()
		root.add_child(body)
		body.rotate_y(.62)
		var shape:=CollisionShape3D.new()
		shape.set_meta("map_member",true)
		shape.shape=BoxShape3D.new()
		shape.shape.size=Vector3(12.,14.8,12.)
		body.add_child(shape)
		check(world.call("build",body)==1,"Could not bind bay")
		var face:=Vector3.BACK if axis==2 else Vector3.LEFT
		# Exercise both a joint impact and repeated wear at mid-height.
		# The last hit in each series is on the already missing wall.
		var joint:bool=axis==2
		var at:=body.global_transform*(face*6.-Vector3.UP*(3.4 if joint else 1.85))
		for i in (2 if joint else 4):
			world.call("submit",at,body.global_basis*face,1.61 if joint else 1.,-1,false,joint)
		var changes:Array=[]
		for tick in 120:
			await process_frame
			changes.append_array(world.call("poll"))
			if world.call("idle"): break
		check(changes.size()==1,"Broken bay released twice")
		if changes.is_empty():
			body.free()
			continue
		var change:Dictionary=changes[0]
		check(change.bay and change.level==1 and not change.gone and change.pieces.size()==3,"Expected one wall and two local deck seats")
		var removed:=[]
		var kept:=0
		var intact_volume:=0.
		for piece in change.pieces: removed.append(piece.slot)
		for k in range(0,change.parts.size(),2):
			var size:Vector3=change.parts[k+1]
			var box:=AABB(change.parts[k]-size*.5,size)
			intact_volume+=box.get_volume()
			for y in [-3.8,-.1]:
				check(not box.has_point(face*5.+Vector3.UP*y),"Deck still covers aperture")
				if box.has_point(face*5.+Vector3.UP*y+Vector3.UP.cross(face)*2.): kept+=1
			for y in [-5.,1.]:
				if box.has_point(face*5.8+Vector3.UP*y): kept+=1
		check(kept==4,"Adjacent floor, upper or lower wall removed")
		var lower:=body.global_transform*(face*6.-Vector3.UP*6.5)
		world.call("submit",lower,body.global_basis*face,8.,-1,false,true)
		changes.clear()
		for tick in 120:
			await process_frame
			changes.append_array(world.call("poll"))
			if world.call("idle"): break
		check(changes.size()==1 and changes[0].gone,"Subsequent support loss did not release remainder")
		if not changes.is_empty():
			for piece in changes[0].pieces:
				check(not removed.has(piece.slot),"Duplicate rubble from missing seat")
				intact_volume-=piece.volume
			check(absf(intact_volume)<.025,"Mass changed after local failure")
		print("BAY_SEATS axis=",axis," pieces=",removed," retained=",kept)
		body.free()
