extends Node3D

# The same event can start several layers, each with its own delay and lifetime.
# No timers, meshes or lights are allocated when a burst is played.
const MOTION = preload("res://scripts/afterrain/fx/motion.gdshader")
const HAZE = preload("res://scripts/afterrain/fx/haze.gdshader")
const GLOW = preload("res://scripts/afterrain/fx/radiance.gdshader")
const REFRACTION = preload("res://scripts/afterrain/fx/refraction.gdshader")
const LIBRARY = preload("res://scripts/afterrain/fx/city.tres")
const FLAGS = GPUParticles3D.EMIT_FLAG_POSITION | GPUParticles3D.EMIT_FLAG_ROTATION_SCALE | GPUParticles3D.EMIT_FLAG_VELOCITY | GPUParticles3D.EMIT_FLAG_COLOR | GPUParticles3D.EMIT_FLAG_CUSTOM
const EVENTS = [&"landing", &"step", &"boost", &"impact", &"spark", &"burst", &"flare", &"furnace"]
var curves: ImageTexture
var turbulence: ImageTexture
var row_by_layer: Dictionary = {}
var sources: Dictionary = {}
var furnace := false
const MAX_PACKET = 192
const LIGHT_CAP = 4
var elapsed := PackedFloat32Array()
var lifetime := PackedFloat32Array()
var intensity := PackedFloat32Array()
var warm := PackedColorArray()

var layers: Dictionary = {}
var rng := RandomNumberGenerator.new()
var fog_pool: GPUParticles3D
var hot_pool: GPUParticles3D
var distortion: GPUParticles3D
var refraction_time := 0.
var refracted := 0
var lights: Array[OmniLight3D] = []
var available := MAX_PACKET
var sent := 0
var dropped := 0
var triggers := 0

func _ready() -> void:
	rng.seed = 90361
	furnace = get_parent().has_node("Foundry")
	var ramp := Image.create(128,2*LIBRARY.emitters.size(),false,Image.FORMAT_RGBAH)
	for row in LIBRARY.emitters.size():
		var layer = LIBRARY.emitters[row]
		row_by_layer[layer] = row
		for i in 128:
			var t := i/127.
			var col: Color = layer.color_over_life.sample(t) if layer.color_over_life else Color.WHITE
			var scale: float = layer.size_over_life.sample(t) if layer.size_over_life else 1.
			ramp.set_pixel(i,row*2,col)
			ramp.set_pixel(i,row*2+1,Color(scale,layer.turbulence,0.,1.))
	curves = ImageTexture.create_from_image(ramp)
	for bit in EVENTS.size():
		var stack := []
		for layer in LIBRARY.emitters:
			if layer.events & (1 << bit):
				stack.append(layer)
		layers[EVENTS[bit]] = stack
	# One tile of five octaves, shared across smoke, combustion and refraction.
	# Offsetting a second lookup decorrelates the two flow components.
	var field := FastNoiseLite.new()
	field.seed = 51243
	field.frequency = .034
	field.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	field.fractal_type = FastNoiseLite.FRACTAL_FBM
	field.fractal_octaves = 5
	field.fractal_gain = .54
	var tile := field.get_seamless_image(256,256,false,false,.15)
	tile.generate_mipmaps()
	turbulence = ImageTexture.create_from_image(tile)
	fog_pool = pool("Dust", 768, HAZE)
	hot_pool = pool("Sparks", 1536, GLOW)
	if not OS.get_cmdline_user_args().has("--no-rain-distortion"):
		distortion = pool("Refraction", 96, REFRACTION)
		distortion.visible = false
	elapsed.resize(LIGHT_CAP)
	lifetime.resize(LIGHT_CAP)
	intensity.resize(LIGHT_CAP)
	warm.resize(LIGHT_CAP)
	for i in LIGHT_CAP:
		var light := OmniLight3D.new()
		light.visible = false
		light.light_energy = 0.
		light.light_bake_mode = Light3D.BAKE_DISABLED
		light.light_volumetric_fog_energy = .48
		light.light_size = .21
		add_child(light)
		lights.append(light)

func pool(label: String, count: int, shader: Shader) -> GPUParticles3D:
	var node := GPUParticles3D.new()
	node.name = label
	node.emitting = false
	node.amount = count
	node.lifetime = 3.
	node.fixed_fps = 60
	node.local_coords = false
	node.visibility_aabb = AABB(Vector3(-600,-96,-600), Vector3(1200,300,1200))
	node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	node.gi_mode = GeometryInstance3D.GI_MODE_DISABLED
	var simulation := ShaderMaterial.new()
	simulation.shader = MOTION
	simulation.set_shader_parameter("life_data",curves)
	node.process_material = simulation
	var surface := ShaderMaterial.new()
	surface.shader = shader
	surface.set_shader_parameter("life_data",curves)
	if shader != GLOW:
		surface.set_shader_parameter("flow_tile",turbulence)
	# Alpha-sort flame, smoke and char together. Only light streaks and glints add.
	# Both retain the opaque depth test and soften intersections in view space.
	surface.render_priority = -2 if shader == HAZE else 2
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE
	quad.material = surface
	node.draw_pass_1 = quad
	if shader == REFRACTION:
		surface.render_priority = -24
	if shader != GLOW:
		node.draw_order = GPUParticles3D.DRAW_ORDER_VIEW_DEPTH
	add_child(node)
	return node

func attach_source(anchor: Node3D, event: StringName, strength: float) -> void:
	sources[anchor] = {"event":event,"strength":strength,"remaining":{}}

func detach_source(anchor: Node3D) -> void:
	sources.erase(anchor)

func _process(delta: float) -> void:
	available = MAX_PACKET
	for anchor in sources.keys():
		if not is_instance_valid(anchor):
			sources.erase(anchor)
			continue
		if anchor.is_visible_in_tree():
			var source: Dictionary = sources[anchor]
			# The same varying radiance drives source brightness and emission.
			var power := 1.
			if anchor is OmniLight3D:
				power = clampf(anchor.light_energy/3.42,0.,1.6)
			if power > .001:
				var up: Vector3 = anchor.global_basis.y
				var pos: Vector3 = anchor.global_position
				if source.event == &"furnace": pos -= up*.41
				play(source.event,pos,up,source.strength*(.72+.28*power),
					Color.WHITE,power,source.remaining,minf(delta,.1))
	if distortion and distortion.visible:
		refraction_time -= delta
		if refraction_time <= 0.:
			distortion.visible = false
	for i in LIGHT_CAP:
		var light := lights[i]
		if light.visible:
			elapsed[i] += delta
			var t := minf(elapsed[i]/lifetime[i],1.)
			var sustained := lifetime[i] > .5
			var decay := 1.-smoothstep(.06 if sustained else .0,1.,t)
			light.light_energy = intensity[i]*decay*lerpf(1.,.34,t)
			if sustained:
				light.light_color = warm[i].lerp(Color("fa5521"),smoothstep(.15,.84,t))
			if t>=1.:
				light.visible = false

func pulse(at: Vector3, color: Color, energy: float, scale_m: float, seconds: float) -> void:
	var slot := 0
	for i in LIGHT_CAP:
		if not lights[i].visible:
			slot = i
			break
		if lights[i].light_energy < lights[slot].light_energy:
			slot = i
	var best := lights[slot]
	var peak := energy*sqrt(scale_m)
	if best.visible and best.light_energy > peak:
		return
	elapsed[slot] = 0.
	lifetime[slot] = seconds
	intensity[slot] = peak
	warm[slot] = color
	best.global_position = at + Vector3.UP*.24
	best.light_color = color
	best.light_energy = peak
	best.omni_range = clampf(energy*2.3*scale_m, 2., 17.)
	best.visible = true

func play(event: StringName, at: Vector3, axis: Vector3, strength: float, tint: Color, density: float, remainder: Dictionary = {}, dt := 0.) -> void:
	if not layers.has(event):
		return
	var camera := get_viewport().get_camera_3d()
	var distance := camera.global_position.distance_to(at) if camera else 0.
	if distance > 142. or (event == &"step" and distance > 44.):
		return
	triggers += 1
	var lod := 1.-.77*smoothstep(24.,124.,distance)
	var scale_m := clampf(strength,.28,2.75)
	var direction := axis.normalized() if axis.length_squared() > .0001 else Vector3.UP
	var across := direction.cross(Vector3.RIGHT if absf(direction.y) > .96 else Vector3.UP).normalized()
	var side := across.cross(direction)
	for layer in layers[event]:
		var shape: int = layer.shape
		var destination := fog_pool if shape < 2 or shape in [8,9] else hot_pool
		var refracts := shape == 6 or shape == 7
		if refracts:
			if not distortion or distance > 45.:
				continue
			destination = distortion
		var rgb: Color = layer.tint.lerp(tint,layer.inherit_color)
		if furnace and event == &"boost" and shape in [3,4]:
			rgb = Color(1.,.44,.13)
		rgb.a = layer.tint.a
		var amount := maxi(1,roundi(layer.count*density*lod))
		if dt>0.:
			var requested: float = remainder.get(layer,0.)+dt*layer.rate*density*lod
			amount = floori(requested)
			remainder[layer] = requested-amount
		if amount > available:
			dropped += amount-available
			amount = available
		if amount <= 0:
			continue
		available -= amount
		sent += amount
		if refracts:
			distortion.visible = true
			refracted += amount
			refraction_time = maxf(refraction_time,layer.life*1.15+layer.delay+.1)
		if layer.light_energy > 0. and distance < 38.:
			pulse(at,rgb,layer.light_energy,scale_m,layer.light_life)
		var spawn := Transform3D(Basis.from_scale(Vector3(1.+layer.drag,1.,1.+layer.lift/32.)),at)
		var cone := cos(deg_to_rad(layer.cone))
		for i in amount:
			var phi := rng.randf()*TAU
			var z := rng.randf_range(cone,1.)
			var radial := (across*cos(phi)+side*sin(phi))*sqrt(maxf(0.,1.-z*z))
			var speed: float = layer.speed*sqrt(scale_m)*rng.randf_range(.54,1.16)
			var velocity := (direction*z+radial)*speed
			var diameter: float = layer.diameter*scale_m*rng.randf_range(.78,1.22)
			var duration: float = layer.life*rng.randf_range(.78,1.15)
			var code: float = 16.*row_by_layer[layer]+shape+rng.randf()*.98
			var packet := Color(-layer.delay,duration,diameter,code)
			if layer.radius>0.:
				spawn.origin = at + (across*cos(phi)+side*sin(phi))*sqrt(rng.randf())*layer.radius*scale_m
			destination.emit_particle(spawn,velocity,rgb,packet,FLAGS)

func stats() -> Dictionary:
	var active_lights := 0
	for light in lights:
		if light.visible:
			active_lights += 1
	return {"events": triggers, "particles": sent, "refraction": refracted, "budget_drops": dropped, "lights": active_lights, "layers": LIBRARY.emitters.size(), "sources":sources.size()}
