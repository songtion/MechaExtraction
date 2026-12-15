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
	test_geometry()
	test_damage()
	await test_buildings()
	print("AFTER_RAIN_NATIVE failures=", failures)
	quit(1 if failures else 0)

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
