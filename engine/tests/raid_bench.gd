extends Node
var vp: Window
var env: Environment
var sun: DirectionalLight3D
var here := ProjectSettings.globalize_path("res://../")
func _ready():
	process_mode = Node.PROCESS_MODE_ALWAYS
	vp = get_window()
	await get_tree().process_frame
	var raid = get_parent().get_node("Raid")
	env = raid.find_children("*","WorldEnvironment",true,false)[0].environment
	sun = raid.find_children("*","DirectionalLight3D",true,false)[0]
	print("DEVICE ", RenderingServer.get_video_adapter_name()," ",vp.size," ",RenderingServer.get_current_rendering_method(), " vsync=",DisplayServer.window_get_vsync_mode())
	var capture := OS.get_cmdline_user_args()
	if "--rain-motion" in capture or "--rain-camera" in capture or "--rain-wild" in capture:
		if "--rain-wild" in capture:
			await wild_study(raid)
		elif "--rain-camera" in capture:
			await camera_study(raid)
		else:
			await motion_study(raid)
		raid.queue_free()
		for i in 8: await get_tree().process_frame
		get_tree().quit()
		return
	if raid.has_node("Foundry"):
		await foundry_study(raid)
		raid.queue_free()
		for i in 8: await get_tree().process_frame
		get_tree().quit()
		return
	var district = raid.get_node("AfterRain")
	var native: bool = ClassDB.class_exists(&"AfterRainField")
	var tag := "native" if native else "stock"
	var args := OS.get_cmdline_user_args()
	if "--rain-legacy" in args: tag = "legacy"
	if "--no-rain-geometry" in args: tag += "_static"
	if "--no-rain-gi" in args: tag += "_nofield"
	if "--warm" in args: here += "warm-"
	for i in 110: await get_tree().process_frame
	var camera := vp.get_camera_3d()
	print("POSE ", camera.global_transform, " fov=", camera.fov)
	print("STATS ", district.renderer.stats())
	if "--rain-weather-study" in args:
		await weather_study(raid,district,camera)
		get_tree().quit()
		return
	if "--rain-study" in args:
		await light_study(raid, district, camera)
		get_tree().quit()
		return
	await measure(tag,180)
	for i in 45: await get_tree().process_frame
	await measure(tag + "_steady",180)
	get_tree().paused = true
	for i in 20: await get_tree().process_frame
	var captured: Dictionary = district.renderer.stats()
	if tag != "legacy" and "--no-rain-glow" not in args:
		if not district.haze_glow or not district.haze_glow.dispatched:
			push_error("Material glow was not dispatched")
		else:
			print("MATERIAL_GLOW_OK")
	var pages_expected := native and tag != "legacy" and "--no-rain-geometry" not in args
	var gi_expected := native and tag != "legacy" and "--no-rain-gi" not in args
	if (captured.pages > 0) != pages_expected or captured.gi != gi_expected:
		push_error("Unexpected render path for " + tag)
		get_tree().quit(4)
		return
	print("CAPTURE ", camera.global_transform, " ", captured)
	vp.get_texture().get_image().save_png(here + tag + ".png")
	if tag == "native":
		var stats: Dictionary = district.renderer.stats()
		if not stats.gi or stats.get("resident_pages", 0) == 0 or stats.resident_triangles >= stats.source_triangles:
			push_error("Native renderer did not become active")
			get_tree().quit(2)
			return
		var start := camera.global_transform
		var render_us := PackedInt64Array()
		# Move a real camera through the streaming radius, with the simulation frozen.
		for i in 121:
			var t := i / 120.
			camera.global_transform = Transform3D(start.basis.rotated(Vector3.UP, t * PI), start.origin + Vector3(-175., 9., -145.) * t)
			var tick := Time.get_ticks_usec()
			district.renderer.draw(camera, sun, env)
			render_us.append(Time.get_ticks_usec() - tick)
			if i % 30 == 0: print("TRAVEL ", i, " ", district.renderer.stats())
			await get_tree().process_frame
		render_us.sort()
		print("TRAVEL_CPU_US median=", render_us[60], " p95=", render_us[114], " max=", render_us[-1])
		camera.global_transform = start
		district.renderer.draw(camera, sun, env)
		for i in 45: await get_tree().process_frame
		var restored: Dictionary = district.renderer.stats()
		if restored.uploads <= stats.uploads or restored.refreshes <= stats.refreshes or restored.resident_triangles == 0:
			push_error("Missing page and field refresh after travel")
			get_tree().quit(3)
			return
		print("RESTORED ", restored)
		vp.get_texture().get_image().save_png(here + "restored.png")
		print("RENDER_SMOKE_OK")
	if tag in ["native","stock"] and "--no-rain-fx" not in args:
		get_tree().paused = false
		await exercise_fx(raid, camera, tag)
	get_tree().quit()

func exercise_fx(raid: Node, camera: Camera3D, tag: String):
	var fx = raid.get_node("RainEffects")
	print("FX_LANDING ",fx.stats())
	if fx.stats().events == 0:
		push_error("No real landing event from the player")
	var base := camera.global_position-camera.global_basis.z*9.
	base.y = .85
	var right := camera.global_basis.x
	var point := base+right*2.8
	fx.play(&"burst", point, Vector3.UP, 1.62, Color("ffbe68"), 1.)
	fx.play(&"boost", base-right*2.2, -right, 1.3, Color("89dcff"), 1.)
	for i in 38:
		await get_tree().process_frame
		if i in [4,12,32]:
			vp.get_texture().get_image().save_png(here + tag + "-fx-" + str(i) + ".png")
	var nodes: int = fx.get_child_count()
	for event in [&"impact",&"step",&"flare",&"spark"]:
		fx.play(event,base,Vector3.UP,1.,Color.WHITE,1.)
	for i in 12: fx.play(&"burst",point,Vector3.UP,1.,Color.WHITE,1.)
	var peak: Dictionary = fx.stats()
	if "--no-rain-distortion" not in OS.get_cmdline_user_args() and peak.refraction == 0:
		push_error("No refractive particles emitted")
	var start := Time.get_ticks_msec()
	while Time.get_ticks_msec() - start < 1850:
		await get_tree().process_frame
	if peak.budget_drops <= 0 or peak.lights > 4 or fx.get_child_count() != nodes or fx.stats().lights > 0 or (fx.distortion and fx.distortion.visible):
		push_error("Unbounded FX or lingering lights")
	print("FX_PEAK ", peak, " nodes=", nodes, " final=", fx.stats())

func camera_study(raid: Node):
	var camera := vp.get_camera_3d()
	var actor: Node3D = raid.get_node("Me")
	var rate := 120 if "--high-rate" in OS.get_cmdline_user_args() else 30
	for i in rate*4: await get_tree().process_frame
	var origin := actor.global_position + Vector3.UP*1.35
	var rest := camera.global_position
	var forward := -camera.global_basis.z
	var wall := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size=Vector3(5.,5.,.14)
	shape.shape = box
	wall.add_child(shape)
	raid.add_child(wall)
	wall.global_transform=Transform3D(camera.global_basis,origin-forward*1.72)
	for i in rate/2: await get_tree().process_frame
	var blocked := (origin-camera.global_position).dot(forward)
	if blocked<1.25 or blocked>1.53: push_error("Camera clearance "+str(blocked))
	wall.queue_free()
	var previous := blocked
	for i in rate:
		await get_tree().process_frame
		var current := (origin-camera.global_position).dot(forward)
		if current<previous-.005 or current-previous>18./rate:
			push_error("Camera release jump")
		previous=current
	if camera.global_position.distance_to(rest)>.033: push_error("Camera failed to recover")
	var start := actor.global_position
	var tight := 100.
	var peak := 0.
	for i in rate*6:
		await get_tree().process_frame
		tight = minf(tight,camera.fov)
		peak = maxf(peak,camera.fov)
		if not camera.global_position.is_finite(): push_error("Invalid camera")
		if rate==30:
			if vp.get_texture().get_image().save_jpg(here+"motion/%04d.jpg"%(450+i),.95)!=OK:
				push_error("Camera reel write failed")
				return
	var travel := start.distance_to(actor.global_position)
	if travel<2. or tight>43. or peak<56.9 or peak>68.01: push_error("Movement or aim check failed")
	print("CAMERA_CHECK ",rate," wall=",blocked," release=",previous," travel=",travel," fov=",tight,"..",peak)

# Recorded at fixed 30 Hz. Keep the wind running while player input and AI
# are frozen so that changing the art cannot change the camera path.
func wild_study(raid: Node):
	for i in 170: await get_tree().process_frame
	get_tree().paused = true
	var plant := raid.has_node("Foundry")
	var district = raid.get_node("Foundry" if plant else "AfterRain")
	var fx = raid.get_node("RainEffects")
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent() != district: layer.visible = false
	district.process_mode = Node.PROCESS_MODE_ALWAYS
	fx.process_mode = Node.PROCESS_MODE_ALWAYS
	var camera := vp.get_camera_3d()
	var shots := [
		[Vector3(406.6,.52,414.4), Vector3(411.3,.93,412.9), Vector3(.87,-.14,.07)],
		[Vector3(413.4,1.6,416.1), Vector3(407.7,4.91,413.6), Vector3(-.4,.28,-1.)],
		[Vector3(413.327,1.11,414.101), Vector3(414.64,.0,412.88), Vector3(.44,-.57,.24)],
		[Vector3(417.6,1.47,417.7), Vector3(414.6,1.35,411.), Vector3(.0,.0,.0)]
	]
	var number := 0
	if plant:
		var basis: Transform3D = district.burners[1].get_parent_node_3d().global_transform
		shots = [[basis*Vector3(-2.1,1.34,-2.62),basis*Vector3(-6.,1.89,-8.),Vector3.ZERO]]
		number = 360
	else:
		district.set_weather("clear")
	for shot in shots:
		camera.global_position = shot[0]
		camera.look_at(shot[1])
		for i in 25: await get_tree().process_frame
		for i in 90:
			camera.global_position = shot[0]+shot[2]*smoothstep(0.,1.,i/89.)
			camera.look_at(shot[1])
			if number == 273: fx.play(&"boost",Vector3(415.,1.13,412.),Vector3(-1.,.32,0.),1.12,Color("90c9ff"),1.)
			if number == 292: fx.play(&"burst",Vector3(415.,1.,411.),Vector3.UP,1.32,Color("ffb35b"),1.)
			await RenderingServer.frame_post_draw
			if vp.get_texture().get_image().save_jpg(here+"wild/%04d.jpg"%number,.97)!=OK:
				push_error("Could not record foliage study")
				return
			number+=1
	print("WILD_DONE ",number," ",fx.stats())
	await light_isolation(district,fx,plant)
	if not plant:
		district.process_mode = Node.PROCESS_MODE_ALWAYS
		for lamp in fx.lights: lamp.visible = false
		var closeups := {
			"masonry":[Vector3(404.9,1.03,414.35),Vector3(406.48,1.02,412.15)],
			"asphalt":[Vector3(416.46,.76,414.28),Vector3(415.,.0,412.9)]
		}
		for surface in closeups:
			camera.global_position = closeups[surface][0]
			camera.look_at(closeups[surface][1])
			for i in 36: await RenderingServer.frame_post_draw
			if vp.get_texture().get_image().save_png(here+surface+".png")!=OK:
				push_error("Surface capture failed")

# Isolate actual light on opaque surfaces from additive particles and bloom.
# No changes to simulation or camera between the two exposures.
func light_isolation(district: Node, fx: Node, plant: bool):
	if not vp.use_taa or vp.screen_space_aa != Viewport.SCREEN_SPACE_AA_SMAA:
		push_error("Expected TAA + SMAA on the gameplay viewport")
	district.process_mode = Node.PROCESS_MODE_DISABLED
	fx.process_mode = Node.PROCESS_MODE_DISABLED
	fx.fog_pool.visible = false
	fx.hot_pool.visible = false
	if fx.distortion: fx.distortion.visible = false
	var lamp: OmniLight3D
	var name_tag := "furnace" if plant else "burst"
	if plant:
		lamp = district.burners[1]
	else:
		fx.play(&"burst",Vector3(415.,1.,411.),Vector3.UP,1.32,Color("ffb35b"),1.)
		if fx.distortion: fx.distortion.visible = false
		lamp = fx.lights[0]
	if not lamp.visible or lamp.light_energy <= 0.:
		push_error("No effective light in "+name_tag)
	var pictures: Array[Image] = []
	for active in [false,true]:
		lamp.visible = active
		for i in 32: await RenderingServer.frame_post_draw
		var img := vp.get_texture().get_image()
		pictures.append(img)
		if img.save_png(here+name_tag+("_on.png" if active else "_off.png"))!=OK:
			push_error("Light proof write failed")
	var changed := 0
	for y in range(0,pictures[0].get_height(),4):
		for x in range(0,pictures[0].get_width(),4):
			if pictures[1].get_pixel(x,y).r-pictures[0].get_pixel(x,y).r>.062:
				changed+=1
	if changed<180: push_error("Too little surface response to "+name_tag)
	print("LIGHT_TEST ",name_tag," brighter_samples=",changed," taa=",vp.use_taa," smaa=",vp.screen_space_aa)
	if plant:
		vp.use_taa=false
		vp.screen_space_aa=Viewport.SCREEN_SPACE_AA_DISABLED
		for i in 16: await RenderingServer.frame_post_draw
		if vp.get_texture().get_image().save_png(here+"aliasing_off.png")!=OK:
			push_error("AA proof write failed")

func motion_study(raid: Node):
	for i in 190: await get_tree().process_frame
	get_tree().paused = true
	var plant := raid.has_node("Foundry")
	var district = raid.get_node("Foundry" if plant else "AfterRain")
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent() != district: layer.visible = false
	district.process_mode=Node.PROCESS_MODE_ALWAYS
	var fx = raid.get_node("RainEffects")
	fx.process_mode=Node.PROCESS_MODE_ALWAYS
	var camera := vp.get_camera_3d()
	var reel := [
		[Vector3(406.6,.52,414.4),Vector3(411.3,.93,412.9),"clear"],
		[Vector3(410.5,1.23,415.5),Vector3(397.,2.2,409.),"rain"],
		[Vector3(421.,1.53,419.7),Vector3(409.,1.15,409.),"snow"],
		[Vector3(419.2,1.72,420.1),Vector3(414.3,1.43,409.),"clear"]
	]
	var number := 0
	if plant:
		var frame: Transform3D = district.burners[1].get_parent_node_3d().global_transform
		reel=[[frame*Vector3(-2.1,1.34,-2.62),frame*Vector3(-6.,1.89,-8.),"factory"]]
		number = 360
	for scene in reel:
		camera.global_position=scene[0]
		camera.look_at(scene[1])
		if not plant:
			district.set_weather(scene[2])
			if scene[2]=="rain":
				for step in 240: district.climate.advance(.1)
			if number==270:
				for step in 2600: district.climate.advance(.1)
		for i in 22: await get_tree().process_frame
		for i in 90:
			if scene[2]=="snow":
				for step in 11: district.climate.advance(.1)
			if number==277: fx.play(&"boost",Vector3(418.,1.3,414.),Vector3(-1.,.25,0.),1.1,Color("90c9ff"),1.)
			if number==291: fx.play(&"burst",Vector3(415.,1.02,411.),Vector3.UP,1.55,Color("ffb35b"),1.)
			await RenderingServer.frame_post_draw
			if vp.get_texture().get_image().save_jpg(here+"motion/%04d.jpg"%number,.95)!=OK:
				push_error("Motion frame write failed")
				return
			number+=1
	if not plant:
		var pilot: Node3D = raid.get_node("Me/Model")
		var chest := pilot.global_position+Vector3.UP*1.37
		camera.fov=34.
		for i in 118:
			var angle:=lerpf(-.72,.58,smoothstep(.0,1.,(i-28.)/89.))
			camera.global_position=chest+pilot.global_basis*(Vector3(0.,.11,-1.13).rotated(Vector3.UP,angle))
			camera.look_at(chest)
			await RenderingServer.frame_post_draw
			if i>=28 and vp.get_texture().get_image().save_jpg(here+"motion/%04d.jpg"%(602+i),.95)!=OK:
				push_error("Portrait frame write failed")
				return
	print("REEL_END ",number)

func foundry_study(raid: Node):
	for i in 340: await get_tree().process_frame
	var fx = raid.get_node("RainEffects")
	var stats: Dictionary = fx.stats()
	print("FOUNDRY ",stats)
	if stats.sources != 3 or stats.particles < 48 or stats.refraction < 1 or stats.layers != 28:
		push_error("Missing continuous FX")
	var camera := vp.get_camera_3d()
	var worker := raid.get_node("Me") as Node3D
	var fire: Node3D = raid.get_node("Foundry").burners[0]
	for light in raid.get_node("Foundry").burners:
		if worker.global_position.distance_to(light.global_position) < 30.: fire=light
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent() != raid.get_node("Foundry"): layer.visible = false
	var origin:=fire.get_parent_node_3d().global_transform
	print("FOUNDRY_ROOT ",origin)
	get_tree().paused = true
	fx.process_mode = Node.PROCESS_MODE_ALWAYS
	raid.get_node("Foundry").process_mode=Node.PROCESS_MODE_ALWAYS
	for shot in ["factory","fire"]:
		camera.global_position = origin*(Vector3(.7,1.56,3.8) if shot=="factory" else Vector3(-2.97,1.25,-2.77))
		camera.look_at(origin*(Vector3(0.,4.05,-14.) if shot=="factory" else Vector3(-5.96,2.1,-8.)))
		for i in 48: await get_tree().process_frame
		if shot=="factory":
			for side in [-1.,1.]:
				fx.play(&"boost",origin*Vector3(.26*side,1.11,.32),Vector3.DOWN,.37,Color.WHITE,.37)
		for i in 4: await get_tree().process_frame
		if vp.get_texture().get_image().save_png(here+shot+".png") != OK: push_error("Failed capture")
	print("FOUNDRY_OK")

func weather_study(raid: Node, district: Node, camera: Camera3D):
	for i in 155: await get_tree().process_frame
	get_tree().paused = true
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent() != district:
			layer.visible = false
	district.process_mode = Node.PROCESS_MODE_ALWAYS
	district.weather = false
	var climate = district.climate
	var pilot = raid.get_node("Me/Model")
	if pilot.find_children("Mantle","MeshInstance3D",true,false).size()<15:
		push_error("Incomplete shell assembly")
	vp.get_texture().get_image().save_png(here+"chase.png")
	var lens=camera.fov
	camera.fov=34
	for angle in [0.,.42,-.82,2.85]:
		var target:Vector3=pilot.global_position+Vector3.UP*1.408
		camera.global_position=target+pilot.global_basis*(Vector3(0.,.096,-.945).rotated(Vector3.UP,angle))
		camera.look_at(target)
		for i in 24: await get_tree().process_frame
		vp.get_texture().get_image().save_png(here+"portrait"+str(roundi(angle*100))+".png")
	camera.fov=lens
	var roof: Image = climate.roof.get_image()
	if roof.get_size() != Vector2i(2048,2048):
		push_error("Bad roof map")
	var shelter: Node3D = district.find_children("*","StaticBody3D",true,false)[0]
	var cover := shelter.to_global(Vector3(1.,0.,1.76))
	var height := roof.get_pixel(floori(cover.x*2)+1024,floori(cover.z*2)+1024).r
	var street := roof.get_pixel(1024+836,1024+836).r
	if height < 3.5 or absf(street) > .1:
		push_error("Roof/road heights %s %s" % [height,street])
	print("OCCLUSION_HEIGHT ",height," ",street)
	for item in [["dry","clear",0],["rain","rain",24],["drain","clear",10],["powder","snow",42],["snow","snow",65],["thaw","clear",67],["melt","rain",22]]:
		district.set_weather(item[1])
		for tick in item[2]*10: climate.advance(.1)
		camera.global_position = Vector3(421.,1.53,419.7)
		camera.look_at(Vector3(409.,1.15,409.))
		for i in 39: await get_tree().process_frame
		var s: Vector4 = climate.state
		print("WEATHER ",item[0]," ",s)
		var actor = raid.get_node("Me/Model")
		var data: Dictionary = climate.actors[actor]
		print("ARMOUR ",item[0]," ",data.last)
		if item[0]=="rain" and data.water < .95: push_error("Dry armour")
		if item[0]=="drain" and (data.water < .76 or data.last.y>.01): push_error("Missing residual water")
		if item[0]=="snow" and data.water > .01: push_error("Armour did not dry")
		if item[0]=="rain" and (s.x < .99 or s.z < .99 or not climate.showers[0].visible): push_error("No rain")
		if item[0]=="drain" and (s.x > .01 or s.z < .85 or climate.showers[2].visible): push_error("No retention")
		if item[0]=="powder" and (s.w<.31 or s.w>.58): push_error("Early snow")
		if item[0]=="snow" and (s.w < .99 or not climate.showers[1].visible): push_error("Snow did not settle")
		if item[0]=="thaw" and (s.w>.6 or s.w<.31 or s.y>.01): push_error("No thaw")
		if item[0]=="melt" and s.w>.01: push_error("No melt")
		if vp.get_texture().get_image().save_png(here+item[0]+".png") != OK: push_error("Failed capture")
		if item[0] in ["dry","rain","drain"]:
			camera.fov=70.
			var target: Vector3 = actor.global_position+Vector3.UP*1.14
			camera.global_position=target+Vector3(1.2,.23,1.48)
			camera.look_at(target)
			for i in 32: await get_tree().process_frame
			if vp.get_texture().get_image().save_png(here+item[0]+"_armor.png") != OK: push_error("Failed capture")
			camera.fov=lens
		if item[0] in ["rain","snow"]:
			await measure(item[0],80)
			camera.global_position = Vector3(410.5,1.1,415.5)
			camera.look_at(Vector3(398.,1.5,409.9))
			for i in 42: await get_tree().process_frame
			if vp.get_texture().get_image().save_png(here+item[0]+"_street.png") != OK: push_error("Failed capture")
	print("WEATHER_STUDY_OK")

func light_study(raid: Node, district: Node, camera: Camera3D):
	# Extra camera angles for the fixed test seed. Preserve the in-world
	# lighting pass and hide HUD layers only for these diagnostic images.
	for i in 170: await get_tree().process_frame
	get_tree().paused = true
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent() != district:
			layer.visible = false
	district.process_mode = Node.PROCESS_MODE_ALWAYS
	district.weather = false
	var original := sun.rotation_degrees
	var views := {
		"canopy": [Vector3(413.8,1.4,406.2),Vector3(409.6,5.2,414.3)],
		"platform": [Vector3(414.7,1.25,411.6),Vector3(418.2,2.1,406.8)],
		"avenue": [Vector3(398.,1.55,416.5),Vector3(426.,4.3,418.8)],
		"masonry": [Vector3(410.5,1.25,415.5),Vector3(394.,2.35,408.6)],
		"masonry_late": [Vector3(410.5,1.25,415.5),Vector3(394.,2.35,408.6)],
		"sunshafts": [Vector3(406.,1.6,415.),Vector3(402.,5.,423.5)],
		"treelight": [Vector3(412.,1.65,412.8),Vector3(409.,5.4,420.)],
		"filtered": [Vector3(405.44,1.4,418.98),Vector3(403.7,2.76,422.96)],
		"filtered_off": [Vector3(405.44,1.4,418.98),Vector3(403.7,2.76,422.96)],
		"corner": [Vector3(413.,1.63,416.8),Vector3(410.,2.1,412.)],
		"glass": [Vector3(407.,1.5,414.4),Vector3(401.,2.7,411.5)],
		"road": [Vector3(410.5,.51,416.3),Vector3(408.,-.23,416.)],
		"bark": [Vector3(408.1,1.,415.1),Vector3(409.2,1.44,413.25)],
		"verge": [Vector3(406.6,.52,414.4),Vector3(411.3,.93,412.9)]
	}
	if "--rain-props" in OS.get_cmdline_user_args():
		views={"corner":views.corner,"masonry":views.masonry,"avenue":views.avenue,"verge":views.verge,"glass":views.glass}
	for kind in ["Median","Skip","Cargo","Sacks","Shutter","Condenser","Riser","Drain","Debris","Tyre","Chunk","Post"]:
		var near_point:=Vector3(418,0,418)
		var best:=INF
		var pose:=Transform3D.IDENTITY
		for child in district.find_children("Street"+kind+"_*","MultiMeshInstance3D",false,false):
			var multi: MultiMesh=child.multimesh
			for i in multi.instance_count:
				var p: Transform3D=child.global_transform*multi.get_instance_transform(i)
				var distance:=near_point.distance_squared_to(p.origin)
				if distance<best:
					best=distance
					pose=p
		if best==INF:
			print("NO_INSTANCE ",kind)
			if kind in ["Median","Skip","Shutter","Condenser","Riser","Drain","Debris"]:
				push_error("Missing street prop "+kind)
			continue
		var target:=pose.origin+Vector3.UP*.68
		var offset:=Vector3(1.7,.66,2.78)
		if kind in ["Riser","Shutter"]:
			target=pose.origin+Vector3.UP*1.67
			offset=Vector3(1.96,.06,4.08)
		elif kind=="Condenser":
			target=pose.origin
			offset=Vector3(1.47,-1.37,2.24)
		elif kind in ["Tyre","Post","Chunk"]:
			target=pose.origin
			offset=Vector3(1.19,.83,1.28)
		elif kind in ["Drain","Debris"]:
			target=pose.origin
			offset=Vector3(1.18,1.11,1.35)
		views["prop_"+kind.to_lower()]=[target+pose.basis.orthonormalized()*offset,target]
		print("PROP_VIEW ",kind," ",views["prop_"+kind.to_lower()])
	camera.fov=57.
	for shot in views:
		camera.global_position = views[shot][0]
		camera.look_at(views[shot][1])
		sun.rotation_degrees = Vector3(-19,53,0) if shot == "masonry_late" else original
		if district.haze_glow:
			district.haze_glow.shafts_enabled = shot != "filtered_off"
		for i in 48: await get_tree().process_frame
		print("LIGHT_STUDY ",shot," ",district.renderer.stats())
		var result := vp.get_texture().get_image().save_png(here + shot + ".png")
		if result != OK:
			push_error("Cannot save " + shot + " " + error_string(result))
	print("STUDY_COMPLETE ",views.size())

func measure(tag: String,count: int):
	var elapsed := PackedFloat64Array()
	var t0 := Time.get_ticks_usec()
	for i in count:
		await get_tree().process_frame
		var t1 := Time.get_ticks_usec()
		elapsed.append(float(t1-t0)/1000.0)
		t0=t1
	var avg := 0.0
	for val in elapsed: avg += val/count
	elapsed.sort()
	print("SLOWEST ", tag, " ms=", elapsed[-1])
	var vis := Viewport.RENDER_INFO_TYPE_VISIBLE
	var sh := Viewport.RENDER_INFO_TYPE_SHADOW
	var calls := Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME
	var prim := Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME
	print("TEST %s n=%d mean=%.3f median=%.3f p95=%.3f calls=%d prim=%d shadow_calls=%d shadow_prim=%d" % [tag,count,avg,elapsed[count>>1],elapsed[ceili(.95*count)-1],vp.get_render_info(vis,calls),vp.get_render_info(vis,prim),vp.get_render_info(sh,calls),vp.get_render_info(sh,prim)])
