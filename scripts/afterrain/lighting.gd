extends Node3D
# Per-raid lighting, beneath the main HUD.
const CLOUDS = preload("res://scripts/afterrain/overcast.gdshader")
const FILM = preload("res://scripts/afterrain/print.gdshader")
const SHELTER = preload("res://scripts/afterrain/shelter.gd")
const FLOCK = preload("res://scripts/afterrain/flock.gd")
var film := ShaderMaterial.new()
var applied_smaa := false

func _exit_tree():
	if applied_smaa and get_viewport().screen_space_aa == Viewport.SCREEN_SPACE_AA_SMAA:
		get_viewport().screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED

func _ready():
	var vp := get_viewport()
	if vp.screen_space_aa == Viewport.SCREEN_SPACE_AA_DISABLED and RenderingServer.get_current_rendering_method() == "forward_plus":
		vp.screen_space_aa = Viewport.SCREEN_SPACE_AA_SMAA
		applied_smaa = true
	var world := WorldEnvironment.new()
	var e := Environment.new()
	e.sky = Sky.new()
	var clouds := ShaderMaterial.new()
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
	var sun=DirectionalLight3D.new()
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
	add_child(sun)
	var grade := CanvasLayer.new()
	grade.layer = 0
	add_child(grade)
	var rect := ColorRect.new()
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	film.shader = FILM
	rect.material = film
	grade.add_child(rect)
	rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	process_priority = 90

func _process(_delta):
	var cam := get_viewport().get_camera_3d()
	if not cam:
		return
	var target := cam.global_position + Vector3(.172,.56,.81) * 200.
	var uv := Vector2(-4.,-4.)
	if not cam.is_position_behind(target):
		uv = cam.unproject_position(target) / get_viewport().get_visible_rect().size
	film.set_shader_parameter("gap", uv)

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
		shaft.size = Vector3(12., 13., 21.)
		shaft.position = Vector3(.45, 4.4, -11.)
		var haze := FogMaterial.new()
		haze.density = .004
		haze.albedo = Color("edeed9")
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

