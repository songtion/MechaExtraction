extends Node3D
# Per-raid lighting, beneath the main HUD.
const CLOUDS = preload("res://scripts/afterrain/overcast.gdshader")
const FILM = preload("res://scripts/afterrain/print.gdshader")
const SHELTER = preload("res://scripts/afterrain/shelter.gd")
const FLOCK = preload("res://scripts/afterrain/flock.gd")
var film := ShaderMaterial.new()
var detail_builder: RefCounted = ClassDB.instantiate(&"AfterRainDetail") if ClassDB.class_exists(&"AfterRainDetail") else null
var renderer = preload("res://scripts/afterrain/renderer.gd").new()
var sun := DirectionalLight3D.new()
var environment := Environment.new()
var clouds := ShaderMaterial.new()
var sky_direction := Vector3(.172,.56,.81)
const MaterialGlow = preload("res://scripts/afterrain/material_glow.gd")
var haze_glow: MaterialGlow
const AIR = preload("res://scripts/afterrain/air.gd")
var air: AIR
var damage_surfaces: Array[ShaderMaterial]=[]
var architectural_surfaces: Array[ShaderMaterial]=[]
var weather_time := 0.
var weather := false
var climate = preload("res://scripts/afterrain/weather.gd").new()

func wants_weather() -> bool:
	return not renderer.legacy and RenderingServer.get_current_rendering_method() == "forward_plus" and RenderingServer.get_rendering_device() != null

func bind_weather(surface: ShaderMaterial):
	if surface.has_meta("building_plants") or surface.shader.resource_path.get_file() in ["street.gdshader","facade.gdshader","pane.gdshader","recess.gdshader","sash.gdshader"]:
		architectural_surfaces.append(surface)
	if surface.shader.resource_path.get_file() in ["street.gdshader","facade.gdshader","pane.gdshader"]:
		damage_surfaces.append(surface)
	if wants_weather():
		climate.bind(surface)

func start_weather(roof: Texture2D, street: ShaderMaterial):
	bind_weather(street)
	climate.start(self,roof)

func set_weather(mode: String):
	climate.select(mode)

func bind_actor(model: Node3D, surfaces: Array):
	if climate.active:
		climate.actors[model] = {"water":0.,"last":Vector2.ZERO,"materials":surfaces}
		model.tree_exiting.connect(unbind_actor.bind(model),CONNECT_ONE_SHOT)

func unbind_actor(model: Node3D):
	climate.actors.erase(model)

func apply_weather():
	var state: Vector4 = climate.state
	var storm := clampf(state.x+state.y,0.,1.)
	var overcast := maxf(storm,state.w*.34)
	if not renderer.legacy:
		var sunlight := 3.02 + .17*sin(.19*weather_time) + .074*sin(.43*weather_time)
		sun.light_energy = sunlight * (1.-.64*overcast)
		weather_light(state,storm,overcast)
	else:
		environment.fog_density = .0041 + .004*state.x + .009*state.y
		environment.volumetric_fog_density = .0036 + .0014*storm
		environment.fog_light_color = Color("b1c9be").lerp(Color("c1ced7"),state.y)
	if air: air.weather(storm)
	clouds.set_shader_parameter("overcast",overcast)
	film.set_shader_parameter("overcast",overcast)

# Keep skylight cooler than direct light. Storms broaden the penumbra
# and increase diffuse fill as the direct beam dies away.
func weather_light(state:Vector4,storm:float,overcast:float):
	environment.fog_density=.00255+.0048*state.x+.0095*state.y
	environment.volumetric_fog_density=.00248+.00192*storm
	environment.fog_light_color=Color("a9c8c0").lerp(Color("bdccda"),state.y)
	environment.ambient_light_color=Color("afc5dc").lerp(Color("b9c8cf"),overcast)
	environment.ambient_light_energy=.445+.115*overcast
	sun.light_color=Color("ffe6ba").lerp(Color("e1ecf6"),overcast)
	sun.shadow_blur=1.10+.76*overcast

# The stock .NET assembly has no wrapper for module-specific RefCounteds.
# Only built-in containers and meshes cross the game/engine boundary.
func tree_meshes(paths: Array) -> Array:
	return detail_builder.call("forest",paths)

func leaf_mesh() -> Mesh:
	return detail_builder.call("sprig")

func prop_mesh(data: Array, boxes: PackedInt32Array, reduced: PackedInt32Array) -> Mesh:
	return detail_builder.call("prop",data,boxes,reduced)

func bind_ground_contacts(material: ShaderMaterial, shapes: PackedVector4Array) -> void:
	var field: Image = detail_builder.call("ground_contacts",shapes)
	material.set_shader_parameter("ground_contacts",ImageTexture.create_from_image(field))
	if "--rain-detail" in OS.get_cmdline_user_args():
		print("GROUND_CONTACTS shapes=",shapes.size() >> 1," size=",field.get_size())

func wants_pages() -> bool:
	return renderer.stream

func attach_page(instance: MeshInstance3D, data: Array) -> bool:
	return renderer.attach_page(instance, data)

func wants_field() -> bool:
	return renderer.field != null

func seed_field(bounds: PackedVector3Array, colors: PackedColorArray, street: ShaderMaterial):
	renderer.seed_field(bounds, colors, street)
	if not renderer.field:
		environment.sdfgi_energy = .99

func bind_field(material: ShaderMaterial):
	if material.shader.resource_path.get_file()=="works.gdshader": architectural_surfaces.append(material)
	bind_weather(material)
	if renderer.field:
		renderer.receivers.append(material)

func _ready():
	var world := WorldEnvironment.new()
	var e := environment
	e.sky = Sky.new()
	clouds.shader = CLOUDS
	e.sky.sky_material = clouds
	e.background_mode=Environment.BG_SKY
	e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color=Color("c7c9db")
	e.ambient_light_energy=.98
	# Multi-bounce diffuse lighting tracks this raid's procedural city layout.
	e.sdfgi_enabled=RenderingServer.get_current_rendering_method()=="forward_plus"
	e.sdfgi_cascades=3
	e.sdfgi_min_cell_size=1.0
	e.sdfgi_use_occlusion=true
	e.sdfgi_bounce_feedback=.46
	e.sdfgi_energy=.92
	e.sdfgi_read_sky_light=true
	e.tonemap_mode=Environment.TONE_MAPPER_ACES
	e.tonemap_exposure=.994
	e.tonemap_white=3.26
	e.fog_enabled=true
	e.fog_density=.0053
	e.volumetric_fog_enabled=RenderingServer.get_current_rendering_method()=="forward_plus"
	e.volumetric_fog_density=.0031
	e.volumetric_fog_length=104.
	e.volumetric_fog_albedo=Color("d3dddb")
	e.volumetric_fog_anisotropy=.46
	e.volumetric_fog_ambient_inject=.49
	e.volumetric_fog_sky_affect=.05
	e.fog_light_color=Color("bbc9cb")
	e.fog_light_energy=.626
	e.fog_sky_affect=.04
	e.fog_sun_scatter=.055
	e.glow_enabled=true
	e.glow_intensity=.77
	e.glow_hdr_threshold=1.15
	e.ssao_enabled=true
	e.ssao_radius=.62
	e.ssao_intensity=1.58
	e.ssr_enabled=e.volumetric_fog_enabled
	e.ssr_max_steps=48
	e.ssil_enabled=e.volumetric_fog_enabled
	e.ssil_intensity=.39
	e.adjustment_enabled=true
	e.adjustment_contrast=1.0
	e.adjustment_saturation=.78
	world.environment=e
	add_child(world)
	sun.light_color=Color("fff0cd")
	sun.light_energy=2.28
	sun.light_volumetric_fog_energy=1.25
	sun.light_bake_mode=Light3D.BAKE_DYNAMIC
	sun.shadow_enabled=true
	sun.shadow_opacity=.92
	sun.directional_shadow_max_distance=85
	sun.directional_shadow_split_1=.055
	sun.shadow_bias=.095
	sun.shadow_blur=1.45
	sun.shadow_normal_bias=1.24
	sun.rotation_degrees=Vector3(-34,12,0)
	if not renderer.legacy:
		weather_light(Vector4.ZERO,0.,0.)
		e.tonemap_exposure = 1.015
		e.adjustment_saturation = 1.0
		e.fog_sun_scatter = .065
		e.fog_sky_affect = .08
		e.fog_light_energy = .59
		e.volumetric_fog_albedo = Color("c0daca")
		e.volumetric_fog_anisotropy = .39
		e.volumetric_fog_length = 122.
		e.volumetric_fog_ambient_inject = .215
		e.volumetric_fog_sky_affect = .11
		e.volumetric_fog_temporal_reprojection_amount = .84
		# Small-scale occlusion for grounded props and tight facade joints.
		e.ssao_radius = .86
		e.ssao_intensity = 1.92
		e.ssao_detail = .76
		e.ssao_sharpness = .94
		e.ssao_light_affect = .16
		e.ssr_depth_tolerance = .135
		e.ssr_fade_out = 2.1
		e.glow_intensity = .49
		e.glow_hdr_threshold = 1.82
		e.glow_hdr_luminance_cap = 6.
		if e.volumetric_fog_enabled and RenderingServer.get_rendering_device():
			air=AIR.new(false)
			add_child(air)
			if not OS.get_cmdline_user_args().has("--no-rain-glow"):
				haze_glow = MaterialGlow.new()
				world.compositor = Compositor.new()
				world.compositor.compositor_effects = [haze_glow]
		e.ssil_enabled = false
		e.ssr_max_steps = 36
		# Retain large-scale SDFGI, reducing overlap with the local bounce.
		e.sdfgi_energy = .78 if renderer.field else .99
		sun.light_energy = 3.02
		sun.light_volumetric_fog_energy = 1.21
		sun.shadow_bias = .052
		sun.shadow_normal_bias = .82
		sun.shadow_opacity = .985
		sun.directional_shadow_max_distance = 115.
		sun.directional_shadow_split_1 = .081
		sun.directional_shadow_split_2 = .206
		sun.directional_shadow_split_3 = .486
		sun.directional_shadow_blend_splits = true
		sun.rotation_degrees = Vector3(-34,-24,0)
		weather = not OS.get_cmdline_user_args().has("--rain-fixed-sun")
		sky_direction = sun.basis.z
		clouds.set_shader_parameter(&"sun_direction", sky_direction)
	add_child(sun)
	if air: air.illuminate(sun)
	var grade := CanvasLayer.new()
	grade.layer = 0
	add_child(grade)
	var rect := ColorRect.new()
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	film.shader = FILM
	film.set_shader_parameter(&"limestone", not renderer.legacy)
	rect.material = film
	grade.add_child(rect)
	rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	process_priority = 90

func _process(delta):
	var cam := get_viewport().get_camera_3d()
	if not cam:
		return
	if weather:
		weather_time += delta
	if climate.active:
		climate.advance(delta)
		climate.follow(cam.global_position)
		apply_weather()
	renderer.draw(cam, sun, environment)
	if not renderer.legacy and sky_direction.distance_squared_to(sun.global_basis.z) > .00001:
		sky_direction = sun.global_basis.z
		clouds.set_shader_parameter(&"sun_direction", sky_direction)
	var target := cam.global_position + sky_direction * 200.
	var uv := Vector2(-4.,-4.)
	if not cam.is_position_behind(target):
		uv = cam.unproject_position(target) / get_viewport().get_visible_rect().size
	film.set_shader_parameter("gap", uv)
	if haze_glow:
		haze_glow.aim(uv, sun.light_energy if sun.visible else 0., cam.near, delta)

# Keep the elevator hatch and camera pocket behind the concourse clear.
# Boxes follow the load-bearing parts of the mesh, not the small leaf cards.
func concourse(transform_at:Transform3D):
	var transit := StaticBody3D.new()
	transit.collision_layer = 1
	transit.collision_mask = 0
	transit.transform = transform_at
	add_child(transit)
	var roof := SHELTER.new()
	transit.add_child(roof)
	roof.build()
	for part in roof.get_children():
		bind_weather(part.material_override)
		part.visibility_range_end = 158.
		part.visibility_range_end_margin = 10.
	shape(transit, Vector3(1.,3.35,1.76), Vector3(10.6,.38,5.84))
	shape(transit, Vector3(1.,3.03,-.84), Vector3(10.25,.28,.52))
	for pillar in [Vector3(-2.35,1.52,-1.25),Vector3(4.5,1.52,-.9)]:
		shape(transit,pillar,Vector3(.61,3.12,.7))
	shape(transit,Vector3(3.52,.29,.05),Vector3(2.37,.58,.5),.44)
	# The pale pavement just beyond the canopy throws a warm fill under the lip.
	var bounce := OmniLight3D.new()
	bounce.position = Vector3(.3,2.4,-1.6)
	bounce.omni_range = 6.4
	bounce.light_color = Color("ffe4ba")
	bounce.light_energy = 1.3
	bounce.light_specular = .35
	bounce.distance_fade_enabled = true
	bounce.distance_fade_begin = 20.
	bounce.distance_fade_length = 12.
	transit.add_child(bounce)
	# Keep the lane clear. Only the gap outside the broken roof catches mist.
	if RenderingServer.get_current_rendering_method() == "forward_plus":
		var shaft := FogVolume.new()
		shaft.shape = RenderingServer.FOG_VOLUME_SHAPE_ELLIPSOID
		shaft.size = Vector3(17., 18., 31.)
		shaft.position = Vector3(.45, 6.4, -11.)
		var haze := FogMaterial.new()
		haze.density = .009
		haze.albedo = Color("cfde9d")
		haze.edge_fade = .72
		shaft.material = haze
		transit.add_child(shaft)
	var air := FLOCK.new()
	transit.add_child(air)
	air.flight()
	for item in air.get_children():
		item.visibility_range_end = 140.

func shape(body:StaticBody3D, center:Vector3, size:Vector3, angle:=0.):
	var collider:=CollisionShape3D.new()
	var box:=BoxShape3D.new()
	box.size=size
	collider.shape=box
	collider.position=center
	collider.rotation.y=angle
	body.add_child(collider)

