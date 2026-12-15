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
	if "--rain-regions" in capture:
		for arg in capture:
			if arg.begins_with("--map="): await region_study(raid,int(arg.trim_prefix("--map=")))
		await finish_capture(raid)
		return
	if "--rain-buildings" in capture:
		for arg in capture:
			if arg.begins_with("--map="): await building_study(raid,int(arg.trim_prefix("--map=")))
		await finish_capture(raid)
		return
	if "--rain-damage" in capture:
		await damage_study(raid)
		await finish_capture(raid)
		return
	if "--rain-flow" in capture:
		await plume_study(raid)
		await finish_capture(raid)
		return
	if "--rain-optics" in capture:
		await optics_study(raid)
		await finish_capture(raid)
		return
	if "--rain-motion" in capture or "--rain-camera" in capture or "--rain-wild" in capture or "--rain-velocity" in capture:
		if "--rain-velocity" in capture:
			await velocity_study(raid)
		elif "--rain-wild" in capture:
			await wild_study(raid)
		elif "--rain-camera" in capture:
			await camera_study(raid)
		else:
			await motion_study(raid)
		await finish_capture(raid)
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
func region_study(raid: Node, level: int):
	for canvas in raid.find_children("*","CanvasLayer",true,false):
		if canvas.get_parent().name not in ["AfterRain","Foundry"]: canvas.visible=false
	var viewpoints := [
		[[418,2,418,398,4,418],[398,11,416,531,32,419]],
		[[-418,2,38,-365,11,19],[-418,11,38,-382,46,60]],
		[[418,2,418,398,5,418],[418,5,418,391,20,368]],
		[[-418,2,38,-380,6,38],[-430,28,5,-370,1,65]]
	]
	# Freeze the raid and move the live view after the loaders and camera settle.
	for frame in 48: await get_tree().process_frame
	get_tree().paused=true
	var district=raid.get_node("Foundry" if level==2 else "AfterRain")
	district.process_mode=Node.PROCESS_MODE_ALWAYS
	raid.get_node("RainEffects").process_mode=Node.PROCESS_MODE_ALWAYS
	var lens := vp.get_camera_3d()
	lens.attributes=null
	lens.fov=65.
	lens.far=1400.
	for i in 2:
		var v: Array = viewpoints[level][i]
		lens.global_position=Vector3(v[0],v[1],v[2])
		lens.look_at(Vector3(v[3],v[4],v[5]))
		for frame in 38: await get_tree().process_frame
		var image := vp.get_texture().get_image()
		if image.save_png(here+"map%d_%d.png"%[level,i]) != OK: push_error("Region capture failed")
		check_lighting(image,"map%d_%d"%[level,i])
		print("REGION_FRAME ",level," ",i," ",image.get_size())
	var profile: StringName=[&"ruins",&"canopy",&"smelter",&"fleet"][level]
	if district.region!=profile or raid.find_children("*","WorldEnvironment",true,false).size()!=1:
		push_error("Missing region profile or duplicate environment")
	var metrics: Dictionary=district.renderer.stats()
	if not env.ssr_enabled or not env.ssao_enabled or not env.volumetric_fog_enabled or not env.sdfgi_enabled:
		push_error("Common Forward+ effects disabled")
	if not district.haze_glow or not district.haze_glow.dispatched or not raid.has_node("RainEffects"):
		push_error("Missing HDR or VFX pipeline")
	if ClassDB.class_exists(&"AfterRainField") and (not metrics.gi or metrics.pages<1 or not district.atmosphere or district.contact_count<1):
		push_error("Missing native field, atmosphere or ground contacts")
	if level==1 and not district.has_node("RainFoliage"): push_error("Missing forest")
	if level==2 and district.burners.size()!=3: push_error("Missing furnace lighting")
	if level==3 and not district.clouds.get_shader_parameter("cloud_sea"): push_error("Missing cloud sea")
	if district.climate.active!=(level!=2): push_error("Precipitation policy mismatch")
	if level!=2:
		district.set_weather("rain")
		district.climate.advance(5.)
		district.apply_weather()
		if district.climate.state.x<.7: push_error("Rain did not reach outdoor region")
	print("REGION_OK ",level," ",profile," contacts=",district.contact_count," ",metrics)

func finish_capture(raid: Node):
	# Leave the render callback before releasing the camera and its buffers.
	await get_tree().process_frame
	raid.queue_free()
	for i in 8: await get_tree().process_frame
	print("CAPTURE_RELEASED")
	get_tree().quit()

# Read back the actual position of one GPU particle. No gameplay readback.
# AABB growth is symmetric about the active particle's center.
func track_flow(fx: Node, at: Vector3, collide: bool, kind: int, frames: int) -> Vector3:
	var probe: GPUParticles3D=fx.pool("FlowTest",1,fx.HAZE)
	probe.process_material.set_shader_parameter("solid_grid",fx.solids)
	probe.process_material.set_shader_parameter("collide_world",collide)
	var packet:=Color(0.,2.6,.58,kind+.27)
	var pose:=Transform3D(Basis(Vector3.RIGHT,Vector3.ZERO,Vector3.BACK),at)
	probe.emit_particle(pose,Vector3.UP*5.,Color.WHITE,packet,fx.FLAGS)
	for i in frames: await RenderingServer.frame_post_draw
	var center:=probe.capture_aabb().get_center()
	probe.queue_free()
	return center

func building_study(raid:Node,level:int):
	for i in 48: await get_tree().process_frame
	raid.set_process(false)
	raid.set_physics_process(false)
	for child in raid.find_children("*","Node",true,false):
		if child.get_script() is CSharpScript:
			child.set_process(false)
			child.set_physics_process(false)
	for layer in raid.find_children("*","CanvasLayer",true,false): layer.visible=false
	var fx=raid.get_node("RainEffects")
	var system=fx.structures
	var world=system.world
	var space:=fx.get_world_3d().direct_space_state as PhysicsDirectSpaceState3D
	var target:CollisionShape3D
	var point:=Vector3.ZERO
	var face:=Vector3.BACK
	var count:=0
	var best:=-1e9
	# Find a real exposed wall in the authored map, not a test proxy.
	for item in raid.find_children("*","CollisionShape3D",true,false):
		if not item.has_meta("map_member") or not item.shape is BoxShape3D: continue
		count+=1
		var size:Vector3=item.shape.size
		var base:Vector3=item.global_position-Vector3.UP*size.y*.5
		if absf(base.y)>.04 or size.y<6. or size.y>37.: continue
		# The forest laboratory is built from 1.6 m partitions, not solid lots.
		if level==1:
			if not is_equal_approx(size.z,1.6) or size.x<10.: continue
		elif minf(size.x,size.z)<7.: continue
		if not item.global_basis.is_equal_approx(Basis.IDENTITY): continue
		var score:=minf(size.x,size.z)-absf(size.y-13.)-base.length()*.012
		if score<=best: continue
		var p:=base+Vector3(size.x*.11,.89,size.z*.5)
		var ray:=space.intersect_ray(PhysicsRayQueryParameters3D.create(p+face*5.,p-face*.81,1))
		if ray.is_empty() or p.distance_to(ray.position)>.02: continue
		if not space.intersect_ray(PhysicsRayQueryParameters3D.create(p-face*.1,p-face*2.,1)).is_empty(): continue
		best=score
		target=item
		point=p
	if not target or count>world.bound_parts:
		push_error("Missing map members %s/%s, selected %s"%[count,world.bound_parts,target])
		return
	var camera:=vp.get_camera_3d()
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--bearing="):
			var study=preload("res://bearing_study.gd").new()
			add_child(study)
			await study.run(fx,camera,target,arg.trim_prefix("--bearing="))
			return
	camera.global_position=point+Vector3(-2.,1.4,5.)
	camera.look_at(point+Vector3.UP*.72)
	for i in 18: await RenderingServer.frame_post_draw
	var prefix:=here+"member"+str(level)
	vp.get_texture().get_image().save_png(prefix+"_off.png")
	for i in 3:
		fx.play(&"impact",point+face*.06,face,1.2,Color.WHITE,1.)
		for tick in 5: await get_tree().physics_frame
	for i in 42: await RenderingServer.frame_post_draw
	vp.get_texture().get_image().save_png(prefix+"_on.png")
	var through:=space.intersect_ray(PhysicsRayQueryParameters3D.create(point+face*.56,point-face*2.2,1))
	var right:=point+Vector3.RIGHT*2.45
	var edge:=space.intersect_ray(PhysicsRayQueryParameters3D.create(right+face*.56,right-face*1.28,1))
	var clear:=through.is_empty()
	print("WALL_OPEN level=",level," registered=",world.bound_parts," authored=",count," holes=",world.openings," free=",clear," edge=",not edge.is_empty()," render_fail=",world.missing_render," at=",point," size=",target.shape.size)
	if not clear or not target.disabled or edge.is_empty() or world.missing_render!=0 or world.openings<1:
		push_error("Rendering and collision did not open together")
		return
	if level==0:
		var change:Dictionary=world.last_change
		var checked:=0
		for window:AABB in change.windows:
			var glazed:AABB=window.intersection(change.opening.grow(.08))
			if not glazed.has_volume(): continue
			checked+=1
			for k in range(0,change.parts.size(),2):
				var part_size:Vector3=change.parts[k+1]
				var box:AABB=change.pose*AABB(change.parts[k]-part_size*.5,part_size)
				if box.intersects(glazed.grow(-.002)): push_error("Concrete regenerated across glazing")
		print("MIXED_BREACH windows=",checked," glass_fragments=",world.window_fragments)
		if checked==0 or world.window_fragments==0: push_error("Missing mixed window and wall fracture")
	var before:int=world.removed
	var original:int=world.last_change.id
	var bays:=maxi(1,ceili(minf(target.shape.size.x,target.shape.size.z)/32.))
	for i in 4*bays:
		# Strike surviving piers along both sides. Tall podiums require
		# distributed damage, and must not fall from the first local hit.
		var offset:=(2.45+float(i/2)*4.6)*(1. if i%2==0 else -1.)
		var pier:=point+Vector3.RIGHT*offset
		fx.play(&"burst",pier+face*.06,face,2.38,Color.WHITE,1.)
		for tick in 3: await get_tree().physics_frame
		if not world.shell.has(original): break
	for i in 260:
		await get_tree().physics_frame
		if i>44 and system.active_assemblies==0 and world.native.call("idle"): break
	if world.shell.has(original) or world.removed<=before or system.released.is_empty():
		push_error("Original map structure did not collapse")
		return
	print("BUILDINGS_OK level=",level," failed_members=",world.removed," connected=",system.active_assemblies," released=",system.released.size())

func damage_study(raid:Node):
	for i in 152: await get_tree().process_frame
	# Leave physics active so the recorded rigid fragments actually fall.
	raid.set_process(false)
	raid.set_physics_process(false)
	for child in raid.find_children("*","Node",true,false):
		if child.get_script() is CSharpScript:
			child.set_process(false)
			child.set_physics_process(false)
	var plant:=raid.has_node("Foundry")
	var district=raid.get_node("Foundry" if plant else "AfterRain")
	var fx=raid.get_node("RainEffects")
	if not fx.destruction: push_error("Missing destruction")
	var damage=fx.destruction
	district.process_mode=Node.PROCESS_MODE_ALWAYS
	fx.process_mode=Node.PROCESS_MODE_ALWAYS
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent()!=district: layer.visible=false
	var camera:=vp.get_camera_3d()
	camera.fov=49.
	camera.attributes.dof_blur_amount=0.
	var shots:Dictionary={}
	if plant:
		var base:Transform3D=district.burners[1].get_parent_node_3d().global_transform
		shots.pipe=[base*Vector3(-4.15,1.57,-4.56),base*Vector3(-6.21,1.,-6.32),base.basis.x,1.45]
	else:
		district.set_weather("clear")
		var target:=Vector3(408.52,2.16,412.15)
		var space:=raid.get_world_3d().direct_space_state as PhysicsDirectSpaceState3D
		var hit:=space.intersect_ray(PhysicsRayQueryParameters3D.create(target+Vector3.BACK,target+Vector3.FORWARD*2.,1))
		if hit.is_empty(): push_error("No facade surface"); return
		target=hit.position
		var eye:=target+Vector3(-1.14,.06,2.64)
		shots.pane=[eye,target,Vector3.BACK,1.]
		shots.repeat=[eye,target,Vector3.BACK,2.38]
		var pier:=target
		var clear:=0.
		var checked_frame:=false
		for i in range(-140,141):
			var test_point:=target+Vector3.RIGHT*(i*.018)
			var contact:Dictionary={}
			var gap:float=damage.wall_clearance(test_point,Vector3.BACK,contact)
			if not checked_frame and gap==0. and contact.has("frame"):
				var count:int=damage.field.call("size")
				damage.surface(test_point,Vector3.BACK,2.,false)
				if count!=damage.field.call("size") or not fx.handles_surface(test_point,Vector3.BACK):
					push_error("Frame produced masonry or generic decal")
				checked_frame=true
			if gap>clear:
				pier=test_point
				clear=gap
		if not checked_frame: push_error("No sash tested")
		shots.wall=[pier+Vector3(-.46,.19,1.79),pier,Vector3.BACK,1.58]
		shots.crater=[Vector3(416.8,1.85,414.6),Vector3(416.91,0.,412.54),Vector3.UP,2.38]
	var number:=0
	for shot in shots:
		var data:Array=shots[shot]
		var p:Vector3=data[1]
		var axis:Vector3=data[2]
		camera.global_position=data[0]
		camera.look_at(p)
		for i in 35: await RenderingServer.frame_post_draw
		vp.get_texture().get_image().save_png(here+shot+"_off.png")
		for i in 100:
			if i==15:
				fx.play(&"burst" if shot in ["crater","repeat"] else &"impact",p+axis*.06,axis,data[3],Color.WHITE,1.)
			await RenderingServer.frame_post_draw
			var img:=vp.get_texture().get_image()
			if img.save_jpg(here+("damage2/" if plant else "damage0/")+"%04d.jpg"%number,.965)!=OK:
				push_error("Missing damage frame")
			number+=1
		for i in 46: await RenderingServer.frame_post_draw
		vp.get_texture().get_image().save_png(here+shot+"_on.png")
		var image:Image=damage.atlas.get_image()
		if shot=="pane":
			var fallen:=0
			for part in damage.debris:
				if part.global_position.y<.85: fallen+=1
			print("FALLING_SHARDS settled=",fallen," total=",damage.debris.size())
			if fallen<4: push_error("Rigid fragments suspended in air")
		if shot=="repeat":
			if not damage.wall_limits.is_empty(): push_error("Pane excavated masonry")
			if not fx.handles_surface(p,axis): push_error("Default decal on pane")
		var type:int={"pane":1,"repeat":1,"wall":2,"pipe":3,"crater":4}[shot]
		var found:=false
		for j in damage.field.call("size"):
			var record:=image.get_pixel(j,128)
			if int(image.get_pixel(j,129).a)==type and Vector3(record.r,record.g,record.b).distance_to(p)<.25:
				found=true
				if shot=="wall" and record.a>damage.wall_clearance(p,axis)+.0001: push_error("Spall exceeded pier width")
				print("DAMAGE_RESULT ",shot," at=",p," radius=",record.a," pieces=",damage.debris.size())
		if not found or damage.debris.size()>72: push_error("Wrong damage outcome "+shot)
	if not plant: await collapse_study(fx,camera)
	print("DAMAGE_OK ",number)

func collapse_study(fx:Node,camera:Camera3D):
	var sites=fx.structures
	if not sites or sites.blocks.size()<4:
		push_error("No independent buildings")
		return
	var main:Dictionary=sites.blocks[0]
	var at:Vector3=main.base
	var test_glass:=at+Vector3(-5.44,1.95,1.41)
	for i in 4: fx.play(&"impact",test_glass,Vector3.LEFT,1.42,Color.WHITE,1.)
	fx.play(&"burst",test_glass,Vector3.UP,2.23,Color.WHITE,1.)
	fx.play(&"impact",at+Vector3(-5.44,2.43,1.41),Vector3.LEFT,1.42,Color.WHITE,1.)
	if main.failed or main.supports[0]<1. or main.supports[1]<1. or main.supports[2]<1. or main.supports[3]<1.:
		push_error("Glazing carried structural stress")
	camera.fov=76.
	var eye:=at+Vector3(9.2,15.8,24.)
	camera.global_position=eye
	camera.look_at(at+Vector3(2.,13.9,0.))
	for i in 53: await RenderingServer.frame_post_draw
	var path:=here+"collapse/"
	var settled:=0
	for i in 240:
		var t:=smoothstep(66.,198.,i)
		camera.global_position=eye+Vector3(1.4,-6.6,-3.2)*t
		camera.look_at(at+Vector3(2.,13.9-10.7*t,0.))
		if i==21 or i==48:
			fx.play(&"burst",at+Vector3(5.46,1.04,0.),Vector3.UP,2.23,Color.WHITE,1.)
		if i==39 and main.failed: push_error("Failed before supports were lost")
		if i==58:
			if not main.core or main.next!=0 or main.lean.x<=0.: push_error("Lost coherent upper section")
			if sites.blocks[1].failed and sites.linked_contacts==0: push_error("Annex failed without a contact")
		if i%24==0:
			print("CRUSH ",i," floor=",main.next," contacts=",sites.crushing_contacts," linked=",sites.linked_contacts," active=",sites.active_assemblies)
		await RenderingServer.frame_post_draw
		var frame:=vp.get_texture().get_image()
		if frame.save_jpg(path+"%04d.jpg"%i,.97)!=OK: push_error("Missing collapse frame")
		if i==12 or i==233: frame.save_png(here+("office_off.png" if i==12 else "office_on.png"))
	for part in sites.released:
		if part.global_position.y<5.: settled+=1
	print("COLLAPSE sites=",sites.blocks.size()," contacts=",sites.contact_events," ground=",sites.ground_contacts," secondary=",sites.secondary_failures," bodies=",sites.released.size()," below5m=",settled," distant=",sites.blocks[2].failed," position=",at)
	print("TRANSFER direct=",sites.linked_contacts," joules=",sites.structural_energy," floors=",sites.crushing_contacts," first_drop=",main.first_drop)
	# Descend to street level to inspect body alignment with the rendered debris.
	var wide:=camera.global_position
	for i in 90:
		var u:=smoothstep(0.,86.,i)
		camera.global_position=wide.lerp(at+Vector3(7.8,3.7,11.8),u)
		camera.look_at(at+Vector3(2.,lerpf(3.2,1.45,u),0.))
		await RenderingServer.frame_post_draw
		if vp.get_texture().get_image().save_jpg(here+"pile_%04d.jpg"%i,.97)!=OK:
			push_error("Missing pile frame")
			return
	# Inspect the pile, including the boxes used by columns and sills.
	for tick in 240: await get_tree().physics_frame
	var pile:=preload("res://rubble_measure.gd").new().measure(sites.released)
	if pile.stacked<8 or pile.contacts<16 or pile.through>0 or pile.deep_pairs>0:
		push_error("Overlapping or unsupported structural debris")
	if main.first_drop<1. or sites.linked_contacts<1 or sites.crushing_contacts!=10 or sites.active_assemblies!=0: push_error("Missing underside or neighbor contact")
	if not main.failed or main.next!=8 or not sites.blocks[1].failed or sites.secondary_failures!=1 or sites.blocks[2].failed or sites.contact_events<1 or settled<8:
		push_error("Load transfer failed")

func plume_study(raid:Node):
	for i in 145: await get_tree().process_frame
	get_tree().paused=true
	var plant:=raid.has_node("Foundry")
	var district=raid.get_node("Foundry" if plant else "AfterRain")
	var fx=raid.get_node("RainEffects")
	district.process_mode=Node.PROCESS_MODE_ALWAYS
	fx.process_mode=Node.PROCESS_MODE_ALWAYS
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent()!=district: layer.visible=false
	var camera:=vp.get_camera_3d()
	var pose:Transform3D
	var at:=Vector3(.4,1.78,1.3)
	var limit:=3.16
	if plant:
		pose=district.burners[1].get_parent_node_3d().global_transform
		at=Vector3(-6.6,.35,-7.85)
		limit=.61
		camera.global_position=pose*Vector3(-2.1,1.34,-2.62)
		camera.look_at(pose*Vector3(-6.,1.89,-8.))
	else:
		district.set_weather("clear")
		for shape in district.find_children("*","CollisionShape3D",true,false):
			if shape.shape is BoxShape3D and shape.shape.size.is_equal_approx(Vector3(10.6,.38,5.84)) and shape.global_position.distance_to(Vector3(418.,0.,418.))<30.:
				pose=shape.get_parent().global_transform
		if pose==Transform3D.IDENTITY:
			push_error("No canopy")
			return
		camera.global_position=pose*Vector3(4.,2.1,-5.4)
		camera.look_at(pose*Vector3(1.,2.4,-.24))
	var atlas:ImageTexture=fx.solids
	if not atlas: push_error("Missing GPU collision data")
	var steps:=5 if plant else 16
	for kind in [1,8]:
		var free:=pose.affine_inverse()*await track_flow(fx,pose*at,false,kind,steps)
		var blocked:=pose.affine_inverse()*await track_flow(fx,pose*at,true,kind,steps)
		print("FLOW_PATH kind=",kind," free=",free," contact=",blocked," ceiling=",limit)
		if free.y<limit+.13 or blocked.y>limit+.01 or blocked.y<at.y-.1 or (blocked-at).length()>3.:
			push_error("Smoke/flame GPU contact failed")
	if not plant:
		var source:=OmniLight3D.new()
		district.add_child(source)
		source.global_position=pose*Vector3(1.,.66,-.24)
		source.omni_range=6.
		source.light_energy=3.42
		source.light_color=Color("ff9e41")
		fx.attach_source(source,&"furnace",1.0)
	for i in 60: await RenderingServer.frame_post_draw
	var path:=here+("flow2/" if plant else "flow0/")
	for i in 150:
		await RenderingServer.frame_post_draw
		if vp.get_texture().get_image().save_jpg(path+"%04d.jpg"%i,.967)!=OK:
			push_error("Missing flow frame")
			return
	print("FLOW_OK ",pose)

func beam_study(camera:Camera3D,district:Node):
	var air=district.air
	var initial:=Engine.time_scale
	var faces:Dictionary={
		"threshold":[Vector3(416.8,1.39,412.87),Vector3(.13,-.41,0.)],
		"canopy":[Vector3(410.6,1.52,413.71),Vector3(.18,-.28,0.)],
		"alley":[Vector3(416.82,1.36,414.18),Vector3(0.,.21,-1.)]
	}
	camera.fov=60.
	Engine.time_scale=1.
	for place in faces:
		camera.global_position=faces[place][0]
		if place=="alley": camera.look_at(camera.global_position+faces[place][1])
		else: camera.look_at(camera.global_position+sun.global_basis.z+faces[place][1])
		for i in 42: await RenderingServer.frame_post_draw
		var edge:float=air.boundary
		Engine.time_scale=0.
		for mode in ["off","beam","on"]:
			air.shafts=mode!="off"
			air.motes_enabled=mode=="on"
			district.haze_glow.shafts_enabled=air.shafts
			for i in 21: await RenderingServer.frame_post_draw
			var img:=vp.get_texture().get_image()
			if img.save_png(here+place+"_"+mode+".png")!=OK: push_error("Beam proof failed")
		print("BEAM_EDGE ",place," strength=",edge)
		Engine.time_scale=1.
		if place=="threshold" or place=="canopy":
			for i in 90:
				camera.global_position=faces[place][0]+Vector3(.77,.03,.42)*smoothstep(0.,1.,i/89.)
				await RenderingServer.frame_post_draw
				var frame:int=i+(90 if place=="canopy" else 0)
				if vp.get_texture().get_image().save_jpg(here+"rays/%04d.jpg"%frame,.97)!=OK:
					push_error("Beam motion failed")
	Engine.time_scale=initial

func optics_study(raid: Node):
	var district = raid.get_node("AfterRain")
	var camera := vp.get_camera_3d()
	var lens := camera.attributes as CameraAttributesPractical
	if not lens:
		push_error("Missing gameplay optics")
		return
	for i in 193: await get_tree().process_frame
	var rest := lens.dof_blur_amount
	for i in 46: await get_tree().process_frame
	var aimed := lens.dof_blur_amount
	if aimed<=rest or not lens.dof_blur_near_enabled or not lens.dof_blur_far_enabled:
		push_error("Focus did not respond to aim")
	get_tree().paused=true
	district.process_mode=Node.PROCESS_MODE_ALWAYS
	district.weather=false
	Engine.time_scale=0.
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent()!=district: layer.visible=false
	var lamp:=OmniLight3D.new()
	lamp.omni_range=5.
	lamp.light_size=.075
	lamp.light_color=Color("ffbf76")
	lamp.light_energy=4.6
	lamp.light_specular=1.35
	lamp.light_volumetric_fog_energy=0.
	lamp.visible=false
	district.add_child(lamp)
	var gains: Dictionary = {}
	for shot in ["dof","window","glint","sun","disc"]:
		if shot=="window" or shot=="glint":
			lens.dof_blur_amount=rest
			camera.global_position=Vector3(407.05,2.12,414.76)
			camera.look_at(Vector3(408.36,2.13,412.15))
			lamp.global_position=Vector3(409.02,2.11,413.81)
			camera.fov=52.
		if shot=="sun" or shot=="disc":
			camera.fov=59.
			lamp.visible=false
			camera.global_position=Vector3(419.,2.2,417.)
			camera.look_at(camera.global_position+sun.global_basis.z+Vector3(.42,-.31,.0))
			if shot=="disc":
				camera.global_position=Vector3(418.,6.,417.)
				camera.look_at(camera.global_position+sun.global_basis.z+Vector3(.392,-.219,.0))
		for i in 25: await RenderingServer.frame_post_draw
		var images: Array[Image] = []
		for enabled in [false,true]:
			if shot=="dof": lens.dof_blur_amount=aimed if enabled else 0.
			elif shot=="window": lamp.visible=enabled
			else: district.haze_glow.lens_enabled=enabled
			for i in 18: await RenderingServer.frame_post_draw
			var view := vp.get_texture().get_image()
			images.append(view)
			if view.save_png(here+shot+("_on.png" if enabled else "_off.png"))!=OK:
				push_error("Could not write optics proof")
		var change := 0.
		for y in range(0,vp.size.y,4):
			for x in range(0,vp.size.x,4):
				change+=absf(images[1].get_pixel(x,y).get_luminance()-images[0].get_pixel(x,y).get_luminance())
		gains[shot]=change
		if change<1.: push_error("No measurable response for "+shot)
	# Move across the same opening. A fixed lamp should slide across the
	# surviving panes, with visible parallax between the glass and each rail.
	var frames := district.find_children("RainSash_*","MultiMeshInstance3D",true,false)
	if frames.is_empty(): push_error("No window profiles were generated")
	camera.fov=53.
	camera.global_position=Vector3(408.08,2.04,415.1)
	var target := Vector3(408.5,2.12,412.13)
	camera.look_at(target)
	lamp.light_energy=2.05
	lamp.visible=true
	for i in 38: await RenderingServer.frame_post_draw
	for i in 105:
		var t:=smoothstep(0.,1.,i/104.)
		camera.global_position=Vector3(408.08-1.83*t,2.04+.22*t,415.1-1.95*t)
		camera.look_at(target)
		await RenderingServer.frame_post_draw
		if vp.get_texture().get_image().save_jpg(here+"glass/%04d.jpg"%i,.975)!=OK:
			push_error("Could not record window parallax")
			return
	Engine.time_scale=1.
	lamp.visible=false
	await glass_study(camera,district)
	await adaptation_study(camera)
	await beam_study(camera,district)
	print("OPTICS_OK rest=",rest," aim=",aimed," far=",lens.dof_blur_far_distance," changes=",gains," sash_groups=",frames.size())

func glass_study(camera:Camera3D,district:Node):
	var bays:=district.find_children("RainBay_*","MultiMeshInstance3D",true,false)
	if bays.is_empty():
		push_error("No transparent bays")
		return
	var pane:ShaderMaterial=bays[0].multimesh.mesh.surface_get_material(1)
	var room:ShaderMaterial=bays[0].multimesh.mesh.surface_get_material(0)
	var frozen:=Engine.time_scale
	Engine.time_scale=0.
	camera.global_position=Vector3(407.02,2.29,413.52)
	camera.look_at(Vector3(408.53,2.58,412.15))
	camera.fov=37.
	var saved_pane:Shader=pane.shader
	var saved_room:Shader=room.shader
	var pictures:Array[Image]=[]
	for thickness in [0.,.012]:
		pane.set_shader_parameter("thickness_m",thickness)
		for i in 35: await RenderingServer.frame_post_draw
		var img:=vp.get_texture().get_image()
		pictures.append(img)
		img.save_png(here+("bend_on.png" if thickness>0. else "bend_off.png"))
	var changed:=0
	for y in range(0,vp.size.y,2):
		for x in range(0,vp.size.x,2):
			if absf(pictures[0].get_pixel(x,y).get_luminance()-pictures[1].get_pixel(x,y).get_luminance())>.023:
				changed+=1
	if changed<50 or saved_pane==saved_room: push_error("No measurable refraction")
	print("GLASS_BEND samples=",changed," groups=",bays.size())
	Engine.time_scale=frozen

func adaptation_study(camera: Camera3D):
	camera.fov=60.
	var number:=0
	for shot in ["settle","bright","shade"]:
		var bright:bool=shot=="bright"
		camera.global_position=Vector3(419.,1.69,417.) if bright else Vector3(416.8,1.31,414.3)
		camera.look_at(Vector3(413.,5.6,431.7) if bright else Vector3(416.2,2.63,410.3))
		var start:=0.
		var end:=0.
		var count:=60 if bright else 90
		for i in count:
			await RenderingServer.frame_post_draw
			if shot=="settle" and i<60: continue
			var img:=vp.get_texture().get_image()
			if img.save_jpg(here+"adapt/%04d.jpg"%number,.97)!=OK:
				push_error("Could not record adaptation")
				return
			number+=1
			if shot=="settle" or (i!=2 and i!=count-1): continue
			var mean:=0.
			var area:=0
			for y in range(0,img.get_height(),8):
				for x in range(0,img.get_width(),8):
					mean+=img.get_pixel(x,y).get_luminance()
					area+=1
			mean/=area
			if i==2: start=mean
			else: end=mean
			img.save_png(here+shot+("_early.png" if i==2 else "_late.png"))
		if shot!="settle":
			print("EXPOSURE ",shot," early=",start," late=",end)
			if (bright and start-end<.012) or (not bright and end-start<.012):
				push_error("Insufficient adaptation toward "+shot)

func velocity_study(raid: Node):
	var district := raid.get_node("AfterRain")
	var motion := raid.get_node("MotionTrace")
	var pilot := raid.get_node("Me") as CharacterBody3D
	var camera := vp.get_camera_3d()
	for i in 182: await get_tree().process_frame
	var peak := Vector3.ZERO
	for i in 120:
		await RenderingServer.frame_post_draw
		var stats: Vector3 = motion.get_meta("trace")
		if i%10==0: print("RUSH ",i," ",pilot.velocity.length()," ",stats," ",pilot.global_position)
		peak=peak.max(stats)
		if vp.get_texture().get_image().save_jpg(here+"velocity/%04d.jpg"%i,.97)!=OK:
			push_error("Failed to save chase frame")
			return
	if peak.x<1 or peak.y<1 or peak.z<.25 or peak.z>1. or motion.get_meta("trace").z>.02:
		push_error("Incorrect acceleration or recovery: "+str(peak))
	get_tree().paused = true
	for layer in raid.find_children("*","CanvasLayer",true,false):
		if layer.get_parent()!=district: layer.visible=false
	district.process_mode = Node.PROCESS_MODE_ALWAYS
	motion.process_mode = Node.PROCESS_MODE_ALWAYS
	var start := Vector3(422.,.02,418.)
	raid.call("SpawnEnemy",990001,7,start)
	var rival := raid.get_child(-1) as Node3D
	rival.rotation.y=PI*.5
	rival.process_mode=Node.PROCESS_MODE_ALWAYS
	pilot.global_position=Vector3(371.,0.,418.)
	camera.fov=48.
	var other := Vector3.ZERO
	for i in 90:
		var travel := 16.*smoothstep(.22,2.18,i/30.)
		rival.global_position=start+Vector3.LEFT*travel
		camera.global_position=rival.global_position+Vector3(-1.34,1.13,4.57)
		camera.look_at(rival.global_position+Vector3(.36,1.14,0.))
		await RenderingServer.frame_post_draw
		var stats: Vector3 = motion.get_meta("trace")
		if i%10==0: print("RIVAL ",i," ",stats)
		other=other.max(stats)
		if vp.get_texture().get_image().save_jpg(here+"velocity/%04d.jpg"%(120+i),.97)!=OK:
			push_error("Failed to save rival frame")
			return
	if other.x<1 or other.y<1 or other.z>.01 or motion.get_meta("trace")!=Vector3.ZERO:
		push_error("Rival isolation or recovery failed: "+str(other))
	print("VELOCITY_OK ",peak," ",other)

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
	if stats.sources != 3 or stats.particles < 48 or stats.refraction < 1 or stats.layers != 30:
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
	var detail := "--rain-detail" in OS.get_cmdline_user_args()
	var lighting := "--rain-lighting" in OS.get_cmdline_user_args() or detail
	for i in (84 if lighting else 170): await get_tree().process_frame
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
	var props := ["Median","Skip","Cargo","Sacks","Shutter","Condenser","Riser","Drain","Debris","Tyre","Chunk","Post"]
	if lighting and not detail:
		# Exposure is temporal, so use the same camera order and dwell time.
		views={"avenue":views.avenue,"glass":views.glass,"verge":views.verge,"treelight":views.treelight,
			"masonry":views.masonry,"road":views.road,"sunshafts":views.sunshafts}
		props.clear()
	if detail:
		views={
			"avenue":views.avenue,"verge":views.verge,"treelight":views.treelight,"bark":views.bark,
			"fork":[Vector3(409.22,2.15,416.28),Vector3(409.53,4.85,413.3)],
			"leaves":[Vector3(409.25,4.47,416.55),Vector3(409.3,5.61,413.1)],
			"wall":[Vector3(411.6,1.52,415.42),Vector3(405.5,2.8,411.55)],
			"cornice":[Vector3(410.,3.32,417.5),Vector3(420.5,6.,425.5)],
			"skyline":[Vector3(398.,11.4,416.5),Vector3(531.,31.8,419.)]
		}
		props=["Median","Condenser","Riser","Tyre"]
	for kind in props:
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
		for i in (30 if lighting else 48): await get_tree().process_frame
		print("LIGHT_STUDY ",shot," ",district.renderer.stats())
		var frame := vp.get_texture().get_image()
		if lighting:
			check_lighting(frame,shot)
			if detail and shot=="avenue":
				var stats: Dictionary=district.renderer.stats()
				if stats.get("pages",0)>0 and (stats.resident_triangles<1 or stats.resident_triangles>=stats.source_triangles):
					push_error("Street detail pages are not being culled")
		var result := frame.save_png(here + shot + ".png")
		if result != OK:
			push_error("Cannot save " + shot + " " + error_string(result))
	if lighting and (not district.haze_glow or not district.haze_glow.dispatched):
		push_error("Lighting study did not run the HDR compositor")
	print("STUDY_COMPLETE ",views.size())

func check_lighting(frame: Image, shot: String):
	# Broad limits catch a black frame, lost contrast or widespread clipping.
	# Log the distribution for review without prescribing a particular palette.
	var samples := PackedFloat32Array()
	var clipped := 0
	for y in range(4,frame.get_height(),8):
		for x in range(4,frame.get_width(),8):
			var luma := frame.get_pixel(x,y).get_luminance()
			samples.append(luma)
			if luma >= .975: clipped += 1
	samples.sort()
	var count := samples.size()
	var p05 := samples[int(count*.05)]
	var p95 := samples[int(count*.95)]
	var white := float(clipped)/count
	print("LIGHT_RANGE ",shot," p05=",p05," p95=",p95," white=",white)
	if p95-p05 < .16 or white > .18:
		push_error("Unexpected lighting range in "+shot)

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
