extends RefCounted

# x rain rate, y snowfall rate, z surface water, w retained snow.
var state := Vector4.ZERO
var mode := "auto"
var elapsed := 0.
var materials: Array[ShaderMaterial] = []
var showers: Array[MultiMeshInstance3D] = []
var roof: Texture2D
var heights: Image
var actors: Dictionary = {}
var active := false
const PRECIP = preload("res://scripts/afterrain/precipitation.gdshader")

func bind(surface: ShaderMaterial):
	if materials.has(surface): return
	materials.append(surface)
	if roof:
		surface.set_shader_parameter("weather_roof",roof)
		surface.set_shader_parameter("climate",state)

func start(parent: Node3D, height: Texture2D):
	roof = height
	heights = height.get_image()
	active = true
	for m in materials:
		m.set_shader_parameter("weather_roof",roof)
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--rain-weather="):
			select(arg.get_slice("=",1))
	# The same volume is repositioned analytically in world space on the GPU.
	var rng := RandomNumberGenerator.new()
	rng.seed = 7435
	for kind in 3:
		var surface := ShaderMaterial.new()
		surface.shader = PRECIP
		surface.set_shader_parameter("kind",kind)
		surface.render_priority = -5
		bind(surface)
		var cloud := MultiMesh.new()
		cloud.transform_format = MultiMesh.TRANSFORM_3D
		cloud.use_custom_data = true
		cloud.mesh = QuadMesh.new()
		cloud.instance_count = [12300,7400,1450][kind]
		for i in cloud.instance_count:
			cloud.set_instance_transform(i,Transform3D.IDENTITY)
			cloud.set_instance_custom_data(i,Color(rng.randf(),rng.randf(),rng.randf(),rng.randf()))
		var pass_node := MultiMeshInstance3D.new()
		pass_node.name = ["Rain","Snow","Splash"][kind]
		pass_node.multimesh = cloud
		pass_node.material_override = surface
		pass_node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		pass_node.gi_mode = GeometryInstance3D.GI_MODE_DISABLED
		pass_node.custom_aabb = AABB(-Vector3.ONE*32.,Vector3.ONE*64.)
		pass_node.visible = false
		parent.add_child(pass_node)
		showers.append(pass_node)

func select(value: String):
	if value in ["auto","clear","rain","snow"]:
		mode = value
		elapsed = 0.

func advance(dt: float):
	elapsed += dt
	var phase := fmod(elapsed,540.)
	var target := mode
	if mode == "auto":
		target = "clear"
		if phase >= 65. and phase < 188.:
			target = "rain"
		elif phase >= 260. and phase < 409.:
			target = "snow"
	var old := state
	state.x = move_toward(state.x,1. if target == "rain" else 0.,dt*.16)
	state.y = move_toward(state.y,1. if target == "snow" else 0.,dt*.145)
	var melt := minf(state.w,dt*(1.-state.y)*(.008+.027*state.x))
	state.w = clampf(state.w+dt*state.y/94.-melt,0.,1.)
	state.z = clampf(state.z+state.x*dt*.06+melt*.83-dt*(1.-state.x)*.006,0.,1.)
	for actor in actors:
		var item: Dictionary = actors[actor]
		if state.x == 0. and item.water == 0.:
			continue
		var p: Vector3 = actor.global_position + Vector3.UP*1.64
		var cover := heights.get_pixel(clampi(floori(p.x*2.)+1024,0,2047),clampi(floori(p.z*2.)+1024,0,2047)).r
		var rate := state.x if p.y >= cover else 0.
		var water := clampf(item.water+dt*(rate*.102-(1.-rate)*.019),0.,1.)
		var bead := Vector2(water,rate)
		if item.last != bead:
			for surface in item.materials:
				surface.set_shader_parameter("actor_water",bead)
			item.water = water
			item.last = bead
	if old != state:
		for m in materials:
			m.set_shader_parameter("climate",state)
		for i in showers.size():
			var rate := state.y if i == 1 else state.x
			var mm := showers[i].multimesh
			mm.visible_instance_count = int(mm.instance_count*rate)
			showers[i].visible = mm.visible_instance_count > 0

func follow(at: Vector3):
	for node in showers:
		if node.visible:
			node.global_position = at
