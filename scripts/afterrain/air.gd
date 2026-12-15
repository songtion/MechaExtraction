extends Node3D

# One volume for the camera's froxel grid. Advect the density in world space
# so both the sun's shadow cascades and the moving local lights affect it.
var mist := ShaderMaterial.new()
var dust := ShaderMaterial.new()
var capture: ReflectionProbe
var refresh := 0.
var key: DirectionalLight3D
var base_energy := 0.
var storm_cover := 0.
var sample_time := 0.
var edge_goal := 0.
var boundary := 0.
var shafts := not OS.get_cmdline_user_args().has("--no-rain-shafts")
var motes_enabled := true
var grains_node: MultiMeshInstance3D
var last_eye := Vector3.INF
var last_forward := Vector3.ZERO
var query := PhysicsRayQueryParameters3D.new()

func _init(industrial: bool):
	# Recover nearby off-screen architecture when SSR runs off a screen edge.
	# The probe's six faces are refreshed on relocation only.
	if OS.get_cmdline_user_args().has("--no-rain-probe"):
		capture=null
	else:
		capture=ReflectionProbe.new()
		capture.size=Vector3(48.,32.,48.)
		capture.max_distance=82.
		capture.box_projection=true
		capture.intensity=1.19
		capture.ambient_mode=ReflectionProbe.AMBIENT_DISABLED
		capture.blend_distance=8.
		capture.mesh_lod_threshold=1.8
		capture.update_mode=ReflectionProbe.UPDATE_ONCE
		capture.visible=false
		add_child(capture)
	var field := FastNoiseLite.new()
	field.seed=8167
	field.noise_type=FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	field.fractal_octaves=4
	field.frequency=.036
	var tile := field.get_seamless_image(256,256,false,false,.2)
	tile.generate_mipmaps()
	mist.shader=preload("res://scripts/afterrain/ground_mist.gdshader")
	mist.set_shader_parameter("flow",ImageTexture.create_from_image(tile))
	mist.set_shader_parameter("industrial",industrial)
	var volume := FogVolume.new()
	volume.shape=RenderingServer.FOG_VOLUME_SHAPE_WORLD
	volume.material=mist
	add_child(volume)

	# A periodic cell around the eye, drawn once, with no simulation nodes.
	dust.shader=preload("res://scripts/afterrain/motes.gdshader")
	dust.set_shader_parameter("industrial",industrial)
	var grains := MultiMesh.new()
	grains.transform_format=MultiMesh.TRANSFORM_3D
	grains.use_custom_data=true
	grains.mesh=QuadMesh.new()
	grains.custom_aabb=AABB(Vector3.ONE*-1400.,Vector3.ONE*2800.)
	grains.instance_count=1856
	var rng := RandomNumberGenerator.new()
	rng.seed=1344
	for i in grains.instance_count:
		grains.set_instance_transform(i,Transform3D.IDENTITY)
		grains.set_instance_custom_data(i,Color(rng.randf(),rng.randf(),rng.randf(),rng.randf()))
	var cloud := MultiMeshInstance3D.new()
	grains_node=cloud
	cloud.multimesh=grains
	cloud.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	cloud.gi_mode=GeometryInstance3D.GI_MODE_DISABLED
	cloud.material_override=dust
	cloud.ignore_occlusion_culling=true
	add_child(cloud)
	query.collision_mask=1
	query.hit_from_inside=true

func illuminate(light: DirectionalLight3D):
	key=light
	base_energy=light.light_volumetric_fog_energy

# Estimate the local mix of shade and open sky, not a screen-space flare.
# Cascaded shadow maps still gate every illuminated froxel and speck.
func _physics_process(delta):
	if not key or not shafts or not key.visible:
		edge_goal=0.
		return
	sample_time-=delta
	var camera:=get_viewport().get_camera_3d()
	if not camera: return
	var eye:=camera.global_position
	var facing:=-camera.global_basis.z
	if sample_time>0. and last_eye.distance_squared_to(eye)<2.25 and last_forward.dot(facing)>.94: return
	last_eye=eye
	last_forward=facing
	sample_time=.135
	var space:=get_world_3d().direct_space_state
	var sunlight:=key.global_basis.z*key.directional_shadow_max_distance
	var clear:=0.
	var count:=0.
	for depth in [1.4,5.2,12.]:
		for v in [Vector2.ZERO,Vector2(-.63,0.),Vector2(.63,0.),Vector2(0.,.38),Vector2(0.,-.24)]:
			query.from=eye+depth*(facing+camera.global_basis.x*v.x+camera.global_basis.y*v.y)
			query.to=query.from+sunlight
			if space.intersect_ray(query).is_empty(): clear+=1.
			count+=1.
	var sky:=clear/count
	edge_goal=4.*sky*(1.-sky)

func weather(storm: float):
	storm_cover=storm
	mist.set_shader_parameter("storm",storm)
	dust.set_shader_parameter("storm",storm)

func _process(delta):
	var camera := get_viewport().get_camera_3d()
	if not camera: return
	if key:
		boundary=lerpf(boundary,edge_goal,1.-exp(-5.*delta))
		var strength:=boundary*(1.-storm_cover*.84) if shafts else 0.
		# Increase scattering where bright air borders deep shade. Avoid
		# increasing the ambient light that fills the silhouettes.
		key.light_volumetric_fog_energy=base_energy*(1.+.91*strength)
		dust.set_shader_parameter("boundary",strength)
		grains_node.visible=motes_enabled
		mist.set_shader_parameter("eye",camera.global_position)
		mist.set_shader_parameter("boundary",strength)
	if not capture: return
	refresh-=delta
	if refresh>0.: return
	var eye := camera.global_position
	if not capture.visible:
		capture.global_position=eye
		capture.visible=true
	elif capture.global_position.distance_squared_to(eye)>8.*8.:
		capture.global_position=eye
	else: return
	refresh=.87
