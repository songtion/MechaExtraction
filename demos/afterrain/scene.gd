extends Node3D
var cam=Camera3D.new()
var avatar
var drone
var hud
var navigation=Node3D.new()
var t=0.0
var snap=OS.get_cmdline_user_args().has("--capture")
var beacon=Vector3(2.34,2.6,-30)
var film=ShaderMaterial.new()
var grade=CanvasLayer.new()
var controller=CanvasLayer.new()
var world
var sun
var uhd=OS.get_cmdline_user_args().has("--uhd")

func _ready():
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_VIEWPORT
	get_window().content_scale_aspect=Window.CONTENT_SCALE_ASPECT_KEEP
	get_window().content_scale_size=Vector2i(1920,1080)
	get_viewport().use_debanding=true
	if uhd:
		get_window().content_scale_size=Vector2i(3840,2160)
	get_viewport().msaa_3d=Viewport.MSAA_DISABLED
	get_viewport().use_taa=true
	world=WorldEnvironment.new()
	var e=Environment.new()
	var sky=Sky.new()
	var skym=ProceduralSkyMaterial.new()
	skym.sky_top_color=Color("76879c")
	skym.sky_horizon_color=Color("f8eddd")
	skym.ground_horizon_color=Color("c4b6ad")
	skym.sky_curve=.32
	skym.sun_angle_max=12
	sky.sky_material=skym
	e.sky=sky
	e.background_mode=Environment.BG_SKY
	e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color=Color("8da6bf")
	e.ambient_light_energy=.55
	e.tonemap_mode=Environment.TONE_MAPPER_ACES
	e.tonemap_exposure=.91
	e.tonemap_white=2.2
	e.fog_enabled=true
	e.fog_density=.00376
	e.volumetric_fog_enabled=true
	e.volumetric_fog_density=.00264
	e.volumetric_fog_length=104.
	e.volumetric_fog_albedo=Color("c9d9e0")
	e.volumetric_fog_anisotropy=.52
	e.volumetric_fog_ambient_inject=.49
	e.volumetric_fog_sky_affect=.23
	e.fog_light_color=Color("99b3c1")
	e.fog_light_energy=.52
	e.fog_sky_affect=.04
	e.fog_sun_scatter=.13
	e.glow_enabled=true
	e.glow_intensity=.65
	e.glow_hdr_threshold=1.15
	e.ssao_enabled=true
	e.ssao_radius=.74
	e.ssao_intensity=2.57
	e.ssr_enabled=true
	e.ssr_max_steps=72
	e.ssil_enabled=true
	e.ssil_intensity=.49
	e.adjustment_enabled=true
	e.adjustment_contrast=1.147
	e.adjustment_saturation=.83
	world.environment=e
	add_child(world)
	sun=DirectionalLight3D.new()
	sun.light_color=Color("ffead1")
	sun.light_energy=1.79
	sun.light_volumetric_fog_energy=1.24
	sun.shadow_enabled=true
	sun.directional_shadow_max_distance=85
	sun.directional_shadow_split_1=.055
	sun.shadow_bias=.032
	sun.light_angular_distance=.26
	sun.shadow_normal_bias=.6
	sun.rotation_degrees=Vector3(-46,161,0)
	add_child(sun)
	load_district()
	for file in ["air","meadow","trees","ruins","debris","wreck","pilot"]:
		var mod=load("res://demos/afterrain/"+file+".gd")
		if mod==null or not mod.can_instantiate(): continue
		var ob=mod.new()
		add_child(ob)
		ob.build()
		if file=="pilot": avatar=ob
	avatar.position.y=-.042
	avatar.rotation_degrees.y=-7
	add_child(cam)
	cam.current=true
	cam.far=600
	cam.near=.08
	setup_cam(5)
	var rim=OmniLight3D.new()
	rim.position=Vector3(.55,2.3,1.4)
	rim.light_color=Color("faf0ff")
	rim.light_energy=.37
	rim.omni_range=4
	add_child(rim)
	decor()
	prepare_color()
	if FileAccess.file_exists("res://demos/afterrain/hud.gd"):
		var code=load("res://demos/afterrain/hud.gd")
		if code!=null and code.can_instantiate():
			hud=code.new()
			controller.add_child(hud)
			hud.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
			setup_cam(5)
	if OS.get_cmdline_user_args().has("--metrics"): audit()
	if OS.get_cmdline_user_args().has("--bench"):
		for i in [5,3,0]:
			setup_cam(i)
			for j in 40: await get_tree().process_frame
			var begin=Time.get_ticks_usec()
			var stamp=begin
			var times=[]
			for j in 120:
				await get_tree().process_frame
				var now=Time.get_ticks_usec()
				times.append((now-stamp)*.001)
				stamp=now
			times.sort()
			report(i)
			print("BENCH ",i," ",get_viewport().get_visible_rect().size," 120frames average_ms=%.2f median_ms=%.2f p95_ms=%.2f mean_fps=%.1f"%[(stamp-begin)/120000.,times[60],times[113],120000000./(stamp-begin)])
		get_tree().quit()
	elif recording:
		setup_cam(5)
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("user://Tour"))
		for i in 325:
			travel(maxi(0,i-24)/30.)
			await get_tree().process_frame
			await RenderingServer.frame_post_draw
			if i>=24:
				var img=get_viewport().get_texture().get_image()
				img.save_jpg("user://Tour/f%04d.jpg"%(i-24),.967)
		get_tree().quit()
	elif snap:
		var shots=[5,3,4,0] if not uhd else [5,3]
		for i in shots:
			setup_cam(i)
			for j in (26 if uhd else 14): await get_tree().process_frame
			await RenderingServer.frame_post_draw
			report(i)
			var img=get_viewport().get_texture().get_image()
			var dst=("user://uhd%d.png" if uhd else "user://frame%d.png")%i
			img.save_png(dst)
			print(dst, img.get_size())
		get_tree().quit()

func setup_cam(i):
	avatar.visible=i<3
	if hud: hud.visible=i<3
	if drone: drone.visible=i<3
	navigation.visible=i<3
	if i==0:
		cam.position=Vector3(.85,1.47,3.07)
		cam.rotation_degrees=Vector3(-3.8,0,0)
		cam.fov=58.
	if i==1:
		cam.position=Vector3(.745,1.44,2.16)
		cam.rotation_degrees=Vector3(-.7,0,0)
		cam.fov=51
	if i==2:
		cam.position=Vector3(1.98,1.83,2.51)
		cam.rotation_degrees=Vector3(-14.5,31,0)
		cam.fov=44
	if i==3:
		cam.position=Vector3(.18,1.82,2.91)
		cam.rotation_degrees=Vector3(3.4,-1.8,0)
		cam.fov=57
	if i==4:
		cam.position=Vector3(2.3,4.82,-9.2)
		cam.rotation_degrees=Vector3(3.6,7.4,0)
		cam.fov=48
	if i==5:
		cam.position=Vector3(3.76,10.82,4.63)
		cam.rotation_degrees=Vector3(-4.35,10.4,0)
		cam.fov=58
func decor():
	var a=avatar
	var g=a.node(self,Vector3(17.7,0,-84))
	g.scale=Vector3.ONE*.629
	g.rotation.y=-.33
	var shell="b6afa0"
	g.name="Monument"
	a.box(g,Vector3(0,22,-7),Vector3(4.4,50,4),"345779")
	a.box(g,Vector3(0,44,-7),Vector3(65,3.9,4),"484349")
	for i in 28:
		a.box(g,Vector3(i*2.3-31,45,-4.8),Vector3(.089,3,.3),"69615b")
	var h=a.node(g,Vector3(0,47.9,1.68))
	h.rotation_degrees=Vector3(23,0,-18)
	a.ell(h,Vector3.ZERO,Vector3(4.48,4.74,4.68),shell)
	a.ell(h,Vector3(0,1,-1.14),Vector3(4.71,4.38,4.28),"cfcdc6")
	for s in [-1,1]:
		a.ell(h,Vector3(1.52*s,-.51,4.35),Vector3(1.44,.22,.34),"25212a").rotation.z=.19*s
		a.line(h,Vector3(.13*s,3.82,2.91),Vector3(.31*s,.02,4.78),.13,"755235")
		a.line(h,Vector3(.31*s,.02,4.78),Vector3(.13*s,-3.43,3.51),.13,"443f39")
		a.disc(h,Vector3(s*4.43,.06,-.43),1.84,.31,"a49e95",Vector3.RIGHT)
		a.disc(h,Vector3(s*4.6,.06,-.43),1.66,.24,shell,Vector3.RIGHT)
		a.ell(g,Vector3(5.5*s,40,.02),Vector3(3.2,3.2,3.19),shell)
		var dir=Vector3(s,.16,-.17).normalized()
		a.disc(g,Vector3(10.28*s,40.75,-.80),2.18,8.7,shell,dir)
		a.ell(g,Vector3(14.12*s,41.4,-1.5),Vector3(2.02,2.02,1.98),"978d82")
		a.disc(g,Vector3(18.75*s,42.12,-2.32),2,8.55,shell,dir)
		a.ell(g,Vector3(24.3*s,43.02,-3.28),Vector3(2.8,1.25,1.39),shell)
		for j in 4: a.ell(g,Vector3(27*s,44-j*.58,-3.28),Vector3(2.15,.39,.46),shell).rotation.z=-s*j*.035
		a.disc(g,Vector3(s*24,43.16,-2.75),1,5.5,"504a42")
	a.skin(g,[[1,4,4],[19,4,4],[26,5.6,4.8],[30,4.9,4.8],[35,5.5,5.14],[39,7.15,5.85],[41,6,4.75],[42.8,2.68,2.8],[46,2.42,2.4]],shell,16)
	for i in 4: a.disc(g,Vector3(0,37,5.54+i*.162),2.09-i*.38,.43,["c8b9a8","8c7a6b","c67d58","fff5cd"][i])
	for j in 2:
		var circle=TorusMesh.new()
		circle.inner_radius=7.4+j*1.7
		circle.outer_radius=7.94+j*1.45
		var hoop=a.mesh(g,circle,"d6a66a" if j==0 else "f9e6c3",Vector3(0,47,-4))
		hoop.rotation.x=1.77
	for i in 16:
		var th=i*PI/8
		a.box(g,Vector3(sin(th)*8.53,47+cos(th)*8.53,-3.91),Vector3(.22,2.55,.32),"d4ac73").rotation.z=-th
	for s in [-1,1]:
		for j in 3:
			a.disc(g,Vector3(s*(7.3+j*1.5),40.36+j*.23,-.36-j*.23),2.26,.34,"9e9075",Vector3(s,.16,-.17).normalized())
		a.line(g,Vector3(s*1.37,38.61,5.61),Vector3(s*4.37,40.6,3.4),.42,"af9467")
		for j in 3:
			var start=Vector3(s*(12+j*6),41.6,-1.6)
			for i in 9:
				var end=Vector3(start.x+s*.69,start.y-.24+1.64*(i-4)*.185,start.z)
				a.line(g,start,end,.094,"4a494d")
				start=end
	# The stranded colossus is still held by the last rings of the gantry.
	for k in range(4):
		var rad=5.02+.15*k
		a.disc(g,Vector3(0,30+k*.81,0),rad,.42,"423f41",Vector3.UP)
	for s in [-1,1]:
		for j in range(6):
			var c=Vector3(s*(6.5+j*2.96),41.3+.42*j,-.78-j*.46)
			a.disc(g,c,2.3,.34,"6a5748",Vector3(s,.16,-.17))
			a.box(g,c+Vector3(0,-.58,2.03),Vector3(.58,1.57,.44),"443d3d")
		for j in range(9):
			var x=7.0+j*2.23
			var p=Vector3(s*x,44.76,-2.49)
			var reach=8.8+sin(j*6.92+s*9.71)*6.7
			for a1 in 5:
				var b=p+Vector3(.38*cos(j*17+a1),-reach*.21,.62*sin(j*4+a1))
				a.line(g,p,b,.13 if j%3 else .28,"3e3f38")
				p=b
		for j in range(5):
			a.box(g,Vector3(s*(5.12+.5*cos(.8*j)),33.8+.6*j,1.79),Vector3(.76,1.21,2.85),"463d34").rotation.z=s*(j*.13-.82)
		a.box(g,Vector3(s*3.37,29.7,3.67),Vector3(.68,9.2,.52),"665745").rotation.z=-.124*s
		for j in 6:
			var th=j*.325+.42
			a.box(h,Vector3(s*4.44*sin(th),4.68*cos(th),.07),Vector3(.51,1.12,2.4),"4a4843").rotation.z=-s*th
	for i in 8:
		var a0=Vector3(-30+i*8.,46,-6.8)
		a.line(g,a0,a0+Vector3(7,-4,0),.19,"282827")
		a.line(g,a0,a0+Vector3(7,4 if i%2 else 1,0),.11,"544c42")
	var coat=ShaderMaterial.new()
	coat.shader=load("res://demos/afterrain/ceramic.gdshader")
	coat.set_shader_parameter("patina_tex",tex("patina"))
	var alloy=coat.duplicate()
	alloy.set_shader_parameter("copper",true)
	model(g,"Reliquary",alloy)
	for part in g.find_children("*","MeshInstance3D",true,false):
		if part.material_override==avatar.mat(shell): part.material_override=coat
	batch_monument(g)
	var light=OmniLight3D.new()
	g.add_child(light)
	light.position=Vector3(0,37,7)
	light.light_color=Color("ffa75c")
	light.light_energy=7
	light.omni_range=6
	add_child(navigation)
	var green=StandardMaterial3D.new()
	green.albedo_color=Color("6cfdcc")
	green.emission_enabled=true
	green.emission=Color("47ffa8")
	green.emission_energy_multiplier=2.5
	a.disc(navigation,Vector3(beacon.x,5,beacon.z),.043,10,green,Vector3.UP)
	a.disc(navigation,Vector3(beacon.x,.1,beacon.z),2.7,.15,green,Vector3.UP)
	a.disc(navigation,Vector3(beacon.x,.14,beacon.z),2.49,.16,"35333a",Vector3.UP)
	var marker=Label3D.new()
	navigation.add_child(marker)
	marker.position=beacon
	marker.text="◇\n33 m"
	marker.font_size=32
	marker.pixel_size=.031
	marker.billboard=BaseMaterial3D.BILLBOARD_ENABLED
	marker.outline_size=6
	marker.modulate=Color("e8ffce")
	marker.no_depth_test=true
	drone=a.node(self,Vector3(1.96,1.18,-2.93))
	drone.rotation_degrees=Vector3(-11,-15,-6)
	a.box(drone,Vector3.ZERO,Vector3(.34,.255,.27),a.dark)
	for s in [-1,1]:
		a.box(drone,Vector3(s*.177,.019,0),Vector3(.125,.29,.32),a.ivory).rotation.z=-s*.17
		a.box(drone,Vector3(s*.17,.004,.162),Vector3(.043,.051,.025),a.gold)
		a.line(drone,Vector3(s*.14,.1,-.12),Vector3(s*.165,.27,-.092),.012,a.dark)
	a.disc(drone,Vector3(0,-.006,.16),.087,.066,a.steel)
	a.disc(drone,Vector3(0,-.006,.2),.061,.022,a.violet)
	a.box(drone,Vector3(0,.157,-.002),Vector3(.29,.065,.312),a.ivory)
	a.disc(drone,Vector3(0,-.152,0),.106,.094,a.steel,Vector3.UP)
	a.disc(drone,Vector3(0,-.202,0),.084,.022,a.violet,Vector3.UP)
var tour=false
var timecode=0.
var recording=OS.get_cmdline_user_args().has("--tour")
func travel(seconds):
	var u=clampf(seconds/10.,0.,1.)
	var k=u*u*(3.-2.*u)
	cam.position=Vector3(3.76,10.82,4.63).lerp(Vector3(.42,1.87,-4.08),k)
	cam.position+=Vector3(-.94*sin(PI*k),-1.03*sin(PI*k),0.)
	cam.rotation_degrees=Vector3(lerpf(-4.35,6.67,k),lerpf(10.4,-.68,k),0)
	cam.fov=lerpf(58.,51.,k)

func _process(delta):
	t+=delta
	if film.shader:
		var gap=cam.global_position+Vector3(.192,.385,-1.)*200.
		var light_uv=Vector2(-4.,-4.) if cam.is_position_behind(gap) else cam.unproject_position(gap)/get_viewport().get_visible_rect().size
		film.set_shader_parameter("gap",light_uv)
	if drone: drone.position.y=1.13+sin(t*2.0)*.08
	if snap or recording:return
	if tour:
		timecode+=delta
		travel(timecode)
		if timecode>=10: tour=false
		return
	var direction=Vector3(int(Input.is_key_pressed(KEY_D))-int(Input.is_key_pressed(KEY_A)),0,int(Input.is_key_pressed(KEY_S))-int(Input.is_key_pressed(KEY_W)))
	direction=cam.basis*direction+Vector3.UP*(int(Input.is_key_pressed(KEY_E))-int(Input.is_key_pressed(KEY_Q)))
	cam.position+=direction.normalized()*delta*(10. if Input.is_key_pressed(KEY_SHIFT) else 3.6)

func _input(ev):
	if snap or recording: return
	if ev is InputEventKey and ev.pressed and not ev.echo:
		if ev.keycode==KEY_ESCAPE:get_tree().quit()
		if ev.keycode==KEY_G:
			grade.visible=not grade.visible
		if ev.keycode==KEY_SPACE:
			tour=not tour
			if tour:
				setup_cam(5)
				timecode=0.
		if ev.keycode in [KEY_1,KEY_2,KEY_3,KEY_4,KEY_5,KEY_6]:
			tour=false
			setup_cam(ev.keycode-KEY_1)
	if ev is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		tour=false
		cam.rotation.y-=ev.relative.x*.0038
		cam.rotation.x=clampf(cam.rotation.x-ev.relative.y*.0038,-1.45,1.45)
	if ev is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
		var pivot=Vector3(0,1.07,0)
		cam.position=pivot+(cam.position-pivot).rotated(Vector3.UP,-ev.relative.x*.008)
		cam.rotation.y-=ev.relative.x*.008
		cam.rotation.x=clamp(cam.rotation.x-ev.relative.y*.004,-.55,.3)
	if ev is InputEventMouseButton and ev.pressed:
		if ev.button_index==MOUSE_BUTTON_WHEEL_UP:cam.fov=maxf(32.,cam.fov-2.)
		if ev.button_index==MOUSE_BUTTON_WHEEL_DOWN:cam.fov=minf(90.,cam.fov+2.)



var maps={}
func tex(fname):
	if not maps.has(fname):
		var img=Image.load_from_file("res://demos/afterrain/art/"+fname+".png")
		img.generate_mipmaps()
		maps[fname]=ImageTexture.create_from_image(img)
	return maps[fname]

func model(parent,file,mat):
	var doc=GLTFDocument.new()
	var state=GLTFState.new()
	var data=FileAccess.get_file_as_bytes("res://demos/afterrain/art/"+file+".glb")
	if doc.append_from_buffer(data,"res://demos/afterrain/",state)!=OK:
		push_error(file+" failed to load")
		return
	var obj=doc.generate_scene(state)
	parent.add_child(obj)
	obj.name=file
	for child in obj.find_children("*","MeshInstance3D",true,false):
		child.material_override=mat
		if file=="Reliquary":child.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

func load_district():
	var mat=ShaderMaterial.new()
	mat.shader=load("res://demos/afterrain/street.gdshader")
	mat.set_shader_parameter("asphalt",tex("road"))
	mat.set_shader_parameter("stone",tex("wall"))
	model(self,"Aerolith",mat)

func census(n:Node):
	var count=0
	var mesh=null
	var amount=1
	if n is MeshInstance3D:
		mesh=n.mesh
	if n is MultiMeshInstance3D and n.multimesh:
		mesh=n.multimesh.mesh
		amount=n.multimesh.instance_count
	if mesh:
		for i in mesh.get_surface_count():
			var arrays=mesh.surface_get_arrays(i)
			var indices=arrays[Mesh.ARRAY_INDEX]
			var verts=arrays[Mesh.ARRAY_VERTEX]
			count+=(indices.size() if indices!=null else verts.size())/3*amount
	for child in n.get_children():
		count+=census(child)
	return count
func audit():
	var total=0
	for n in get_children():
		var count=census(n)
		if count>0 and n!=avatar and n!=drone and n!=navigation:
			var label=n.get_script().resource_path.get_file() if n.get_script() else str(n.name)
			print("MESH ",label," ",count)
			total+=count
	print("BACKGROUND_TRIANGLES ",total)
func report(i):
	var vp=get_viewport()
	var opaque=Viewport.RENDER_INFO_TYPE_VISIBLE
	var shadow=Viewport.RENDER_INFO_TYPE_SHADOW
	print("VIEW ",i," visible_primitives=",vp.get_render_info(opaque,Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME),
		" calls=",vp.get_render_info(opaque,Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME),
		" shadow_primitives=",vp.get_render_info(shadow,Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME),
		" shadow_calls=",vp.get_render_info(shadow,Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME))

# Convert the rigid, distant landmark to a few material batches once.
# All reductions are made only on this copy, never on the pilot.
func batch_monument(g):
	var merged={}
	for part in g.find_children("*","MeshInstance3D",true,false):
		var m=part.mesh
		if m is SphereMesh:
			m.radial_segments=10 if part.scale.length()>3.0 else 6
			m.rings=4 if part.scale.length()>3.0 else 2
		elif m is TorusMesh:
			m.rings=32
			m.ring_segments=4
		elif m is CylinderMesh:
			m.radial_segments=4 if m.top_radius<.55 else (10 if m.top_radius<3.0 else 14)
			m.rings=0
			if m.top_radius<.54:
				m.cap_top=false
				m.cap_bottom=false
		var mat=part.material_override
		if not merged.has(mat):
			var s=SurfaceTool.new()
			s.begin(Mesh.PRIMITIVE_TRIANGLES)
			merged[mat]=s
		var tr=g.global_transform.affine_inverse()*part.global_transform
		merged[mat].append_from(m,0,tr)
		part.free()
	for mat in merged:
		var batch=MeshInstance3D.new()
		batch.mesh=merged[mat].commit()
		batch.material_override=mat
		batch.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		g.add_child(batch)

# The live display grade is deliberately below the clean HUD layer.
func prepare_color():
	add_child(grade)
	grade.layer=1
	var rect=ColorRect.new()
	rect.mouse_filter=Control.MOUSE_FILTER_IGNORE
	film.shader=load("res://demos/afterrain/print.gdshader")
	rect.material=film
	grade.add_child(rect)
	rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	grade.visible=not OS.get_cmdline_user_args().has("--neutral")
	add_child(controller)
	controller.layer=2
