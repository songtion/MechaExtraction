extends Node3D

const GLOW = preload("res://scripts/afterrain/material_glow.gd")
const FILM = preload("res://scripts/afterrain/print.gdshader")
var glow: GLOW
var film := ShaderMaterial.new()
var key := DirectionalLight3D.new()
var burners: Array[OmniLight3D] = []
var embers: Array[ShaderMaterial] = []
const EMBER_MATERIAL = preload("res://scripts/afterrain/embers.gdshader")
var iron: ShaderMaterial
var beams := []
var pipes := []
var timer := 0.

func build(spawns: PackedVector3Array, metal: ShaderMaterial):
	iron = metal
	var world := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color("e9d6c5")
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color("bbaebe")
	e.ambient_light_energy = .64
	e.tonemap_mode = Environment.TONE_MAPPER_ACES
	e.tonemap_exposure = .89
	e.glow_enabled = true
	e.glow_intensity = .44
	e.glow_hdr_threshold = 1.48
	e.fog_enabled = true
	e.fog_density = .0046
	e.fog_light_color = Color("c7c0bd")
	e.fog_light_energy = .59
	e.fog_sun_scatter = .064
	var forward := RenderingServer.get_current_rendering_method()=="forward_plus"
	e.ssao_enabled = forward
	e.ssr_enabled = forward
	e.ssr_max_steps = 32
	e.ssao_radius = .77
	e.ssao_intensity = 1.86
	e.volumetric_fog_enabled = forward
	e.volumetric_fog_density = .0026
	e.volumetric_fog_albedo = Color("e1c6b2")
	e.volumetric_fog_length = 124.
	e.volumetric_fog_anisotropy = .57
	e.volumetric_fog_ambient_inject = .28
	var air: Node3D
	if forward and RenderingServer.get_rendering_device():
		air=preload("res://scripts/afterrain/air.gd").new(true)
		add_child(air)
	world.environment = e
	if forward and RenderingServer.get_rendering_device() and not OS.get_cmdline_user_args().has("--no-rain-glow"):
		glow = GLOW.new()
		world.compositor = Compositor.new()
		world.compositor.compositor_effects = [glow]
	add_child(world)
	key.rotation_degrees = Vector3(-36.,-89.,0.)
	key.light_color = Color("ffead0")
	key.light_energy = 1.81
	key.light_volumetric_fog_energy = 1.19
	key.shadow_enabled = true
	key.directional_shadow_max_distance = 95.
	key.shadow_blur = 1.32
	add_child(key)
	if air: air.call("illuminate",key)
	var grade := CanvasLayer.new()
	add_child(grade)
	var rect := ColorRect.new()
	film.shader = FILM
	film.set_shader_parameter("foundry",true)
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rect.material = film
	grade.add_child(rect)
	rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for spawn in spawns:
		gantry(Vector3(spawn.x,0.,spawn.z))

func strut(a: Vector3,b: Vector3,d: float,tone: Color,round_pipe:=false):
	var y := (b-a).normalized()
	var x := y.cross(Vector3.BACK if absf(y.z)<.91 else Vector3.RIGHT).normalized()
	var basis := Basis(x,y,x.cross(y))*Basis.from_scale(Vector3(d,a.distance_to(b),d))
	var batch := pipes if round_pipe else beams
	batch.append([Transform3D(basis,(a+b)*.5),tone])

func batch(root: Node3D, parts: Array, mesh: Mesh):
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.use_custom_data = mesh is CylinderMesh
	mm.mesh = mesh
	mm.instance_count = parts.size()
	for i in parts.size():
		mm.set_instance_transform(i,parts[i][0])
		mm.set_instance_color(i,parts[i][1])
		if mm.use_custom_data:
			mm.set_instance_custom_data(i,Color(1.,0.,0.,0.))
	var piece := MultiMeshInstance3D.new()
	piece.multimesh = mm
	piece.material_override = iron
	piece.visibility_range_end = 178.
	root.add_child(piece)
	parts.clear()

func gantry(origin: Vector3):
	var root := StaticBody3D.new()
	root.transform = Transform3D(Basis.looking_at(-origin.normalized(),Vector3.UP),origin)
	add_child(root)
	var rust := Color("984934")
	var steel := Color("514a4a")
	var trim := Color("956943")
	for side in [-1.,1.]:
		var p:=Vector3(8.5*side,0.,-12.)
		for x in [-.67,.67]:
			for z in [-.67,.67]:
				var foot:=p+Vector3(x,0,z)
				strut(foot,foot+Vector3.UP*19.,.24,rust)
				for i in 8:
					var a:=foot+Vector3.UP*i*2.32
					strut(a,a+Vector3(-2.*x,2.32,0),.112,steel)
					strut(a,a+Vector3(0,2.32,-2.*z),.112,steel)
		for i in 3:
			var a:=Vector3(6.6*side,1.+i*.89,-3.)
			var b:=a+Vector3.FORWARD*13.
			var dia:=.78 if i==0 else .43
			strut(a,b,dia,trim if i==0 else steel,true)
			strut(b,b+Vector3.UP*(24.+i*4.),dia,steel,true)
			for j in 7:
				var joint:=a+Vector3.FORWARD*(j*2.)
				var back:=joint+Vector3.FORWARD*.118
				strut(joint,back,dia+.074,steel,true)
				strut(joint,joint+Vector3.FORWARD*.046,dia+.138,rust,true)
				strut(back,back-Vector3.FORWARD*.046,dia+.138,rust,true)
				if j<5:
					for k in 10:
						var phi:=TAU*(k+.5)/10.
						var bolt:=joint+Vector3(sin(phi),cos(phi),0.)*(dia*.5+.039)
						strut(bolt-Vector3.FORWARD*.021,bolt+Vector3.FORWARD*.139,.033,steel,true)
		for j in 4:
			var base:=Vector3(6.6*side,0.,-3.3-j*4.)
			for sign_x in [-1.,1.]:
				var foot: Vector3=base+Vector3.RIGHT*.482*sign_x
				strut(foot,foot+Vector3.UP*3.22,.13,steel)
				strut(foot,foot+Vector3.UP*.35,.27,rust)
			for i in 4:
				var pad:=base+Vector3.UP*(.54+i*.862)
				strut(pad-Vector3.RIGHT*.59,pad+Vector3.RIGHT*.59,.115,steel)
		for item in [[p+Vector3.UP*9.5,Vector3(1.53,19.,1.53)],[Vector3(6.6*side,1.56,-9.5),Vector3(1.05,3.12,13.)]]:
			var collider:=CollisionShape3D.new()
			var shape:=BoxShape3D.new()
			shape.size=item[1]
			collider.shape=shape
			collider.position=item[0]
			root.add_child(collider)
	for z in [-12.68,-11.32]:
		var end:=Vector3(-17.,15.5,z)
		for h in [0.,1.8]: strut(end+Vector3.UP*h,end+Vector3(34.,h,0),.23,rust)
		for i in 20:
			var p:=end+Vector3.RIGHT*i*1.7
			strut(p,p+Vector3.UP*1.8,.117,steel)
			strut(p,p+Vector3(1.7,1.8,0),.136,rust)
		strut(end+Vector3(8.,3.5,0),end,.047,steel,true)
		strut(end+Vector3(8.,3.5,0),end+Vector3(20.,1.8,0),.047,steel,true)
		for x in [-2.,-1.64]:
			strut(Vector3(x,15.4,z),Vector3(x,7.8,z),.031,steel,true)
	var box:=BoxMesh.new()
	box.size=Vector3.ONE
	batch(root,beams,box)
	var cylinder:=CylinderMesh.new()
	cylinder.height=1.
	cylinder.radial_segments=36
	cylinder.rings=0
	# Subdivide long sections for local dents. Keep bolt and flange budgets flat.
	var lengths: Array=[]
	var collars: Array=[]
	for piece in pipes:
		if piece[0].basis.y.length()>1.: lengths.append(piece)
		else: collars.append(piece)
	pipes.clear()
	batch(root,collars,cylinder)
	var tube:=cylinder.duplicate() as CylinderMesh
	tube.rings=80
	batch(root,lengths,tube)
	var fire:=OmniLight3D.new()
	fire.position=Vector3(-5.98,.62,-7.85)
	fire.omni_range=9.2
	fire.light_color=Color("ff8b39")
	fire.light_volumetric_fog_energy=1.18
	fire.light_size=.31
	fire.distance_fade_enabled=true
	fire.distance_fade_begin=37.
	fire.distance_fade_length=16.
	root.add_child(fire)
	coal_bed(root,fire.position-Vector3.UP*.62)
	burners.append(fire)

# Low irregular clinkers scatter out from a sunken, incandescent core.
# A bed of rounded, heat-spalled lumps shares one draw per burner.
func coal_bed(root: Node3D, base: Vector3):
	var rng := RandomNumberGenerator.new()
	rng.seed = 15683+burners.size()*729
	var lump := SphereMesh.new()
	lump.radius = 1.
	lump.height = 2.
	lump.radial_segments = 13
	lump.rings = 5
	var cluster := MultiMesh.new()
	cluster.transform_format = MultiMesh.TRANSFORM_3D
	cluster.use_custom_data = true
	cluster.mesh = lump
	cluster.instance_count = 176
	for i in cluster.instance_count:
		var angle := i*2.39996+rng.randf_range(-.2,.2)
		var r := pow(rng.randf(),1.41)*1.56
		var center := Vector3(cos(angle),0.,sin(angle)*.84)*r
		var size := rng.randf_range(.046,.218)*lerpf(1.,.29,r/1.56)
		var heat := (1.-smoothstep(.11,.97,r))*rng.randf_range(.15,1.)
		var extents := Vector3(1.,rng.randf_range(.29,.72),rng.randf_range(.48,.89))*size
		var pose := Basis(Vector3.UP,angle)*Basis.from_scale(extents)
		cluster.set_instance_transform(i,Transform3D(pose,center+Vector3.UP*.008))
		cluster.set_instance_custom_data(i,Color(heat,rng.randf(),0.,1.))
	var pile := MultiMeshInstance3D.new()
	pile.multimesh = cluster
	pile.position = base
	var mat := ShaderMaterial.new()
	mat.shader = EMBER_MATERIAL
	mat.set_shader_parameter("crust",preload("res://scripts/afterrain/cast_orm.png"))
	pile.material_override = mat
	pile.visibility_range_end = 44.
	pile.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(pile)
	embers.append(mat)

func ignite(fx: Node3D):
	for fire in burners:
		fx.call("attach_source",fire,&"furnace",1.08)

func _process(delta):
	timer+=delta
	for i in burners.size():
		var t := timer+i*1.372
		var flare := sin(t*7.18+.69*sin(t*2.47))
		var power := 1.+.25*flare+.119*sin(t*15.9)+.076*sin(t*22.37)
		var light := burners[i]
		light.light_energy = 3.42*power
		light.light_color = Color("ff642a").lerp(Color("ffb352"),clampf(power-.52,0.,1.))
		embers[i].set_shader_parameter("power",power)
	var camera:=get_viewport().get_camera_3d()
	if not camera: return
	var target:=camera.global_position+key.global_basis.z*200.
	var uv:=Vector2(-4.,-4.)
	if not camera.is_position_behind(target):
		uv=camera.unproject_position(target)/get_viewport().get_visible_rect().size
	film.set_shader_parameter("gap",uv)
	if glow: glow.aim(uv,key.light_energy,camera.near,delta)
