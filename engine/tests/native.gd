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
	print("AFTER_RAIN_NATIVE failures=", failures)
	quit(1 if failures else 0)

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
