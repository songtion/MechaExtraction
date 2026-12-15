extends RefCounted

# Native classes are resolved by name so the same project loads on stock
# Godot and on targets where this module has not been built.
var legacy := OS.get_cmdline_user_args().has("--rain-legacy")
var stream := false
var field: RefCounted
var pages: Dictionary[MeshInstance3D, RefCounted] = {}
var receivers: Array[ShaderMaterial] = []
var atlas: ImageTexture
var previous_view := Transform3D.IDENTITY
var previous_focal := 0.0
var previous_tick := 0
var last_gain := -1.

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if legacy or RenderingServer.get_current_rendering_method() != "forward_plus":
		return
	if RenderingServer.get_rendering_device() == null:
		return
	stream = ClassDB.class_exists(&"AfterRainPage") and not args.has("--no-rain-geometry")
	if ClassDB.class_exists(&"AfterRainField") and not args.has("--no-rain-gi"):
		field = ClassDB.instantiate(&"AfterRainField")

func attach_page(instance: MeshInstance3D, data: Array) -> bool:
	if not stream:
		return false
	var page: RefCounted = ClassDB.instantiate(&"AfterRainPage")
	if not page.call("build", data):
		return false
	pages[instance] = page
	return true

func seed_field(bounds: PackedVector3Array, colors: PackedColorArray, street: ShaderMaterial) -> void:
	if field and field.call("build", bounds, colors):
		receivers.append(street)
	else:
		field = null

func draw(cam: Camera3D, sun: DirectionalLight3D, env: Environment) -> void:
	if not pages.is_empty():
		var vp := cam.get_viewport()
		var focal := .5 * vp.get_texture().get_height() * absf(cam.get_camera_projection().y.y) * vp.scaling_3d_scale
		var pose := cam.get_camera_transform()
		# Update immediately on a cut. Skip the tree walk entirely at rest.
		var now := Time.get_ticks_msec()
		var travel := previous_view.origin.distance_squared_to(pose.origin)
		var turn := previous_view.basis.z.dot(pose.basis.z)
		var cut := travel > 4. or turn < .998 or absf(focal - previous_focal) > 1.
		if cut or (now - previous_tick >= 50 and (travel > .04 or turn < .99995)):
			var planes := cam.get_frustum()
			for target in pages:
				pages[target].call("refresh", target, pose.origin, planes, focal)
			previous_view = pose
			previous_tick = now
			previous_focal = focal
	if field and not receivers.is_empty():
		var sunlight := Vector3.ZERO
		var gain := 1.
		if sun.is_visible_in_tree():
			# Small cloud-driven variations scale the cached diffuse component.
			# Rebuild when the direction, colour or lighting regime changes.
			var daylight := sun.light_energy
			if daylight > .1 and daylight < 3.3:
				gain = .45 + .55 * daylight / 2.85
				daylight = 2.85
			sunlight = linear_rgb(sun.light_color) * daylight
		var sky := linear_rgb(env.ambient_light_color) * env.ambient_light_energy
		var image: Image = field.call("update", cam.global_position, sun.global_basis.z, sunlight, sky)
		if image:
			if atlas:
				atlas.update(image)
			else:
				atlas = ImageTexture.create_from_image(image)
				for mat in receivers:
					mat.set_shader_parameter(&"rain_light", atlas)
			var origin: Vector3 = field.call("origin")
			for mat in receivers:
				mat.set_shader_parameter(&"rain_origin", origin)
		if atlas and absf(gain - last_gain) > .002:
			for mat in receivers:
				mat.set_shader_parameter(&"rain_gain", gain)
			last_gain = gain

static func linear_rgb(color: Color) -> Vector3:
	var linear := color.srgb_to_linear()
	return Vector3(linear.r, linear.g, linear.b)

func stats() -> Dictionary:
	var totals := {"pages": pages.size(), "gi": atlas != null}
	for page in pages.values():
		var counters: Dictionary = page.call("stats")
		for key in counters:
			totals[key] = totals.get(key, 0) + counters[key]
	if field:
		totals.merge(field.call("stats"))
	return totals
