extends Node

# Identical authored building, lens and camera for each take.
func run(fx:Node,camera:Camera3D,target:CollisionShape3D,take:String):
	var size:Vector3=target.shape.size
	var front:=target.global_position+Vector3(0.,-size.y*.5,size.z*.5)
	var system=fx.structures
	var world=system.world
	var sections=system.sections
	var pool:=snapshot(fx)
	var path:=ProjectSettings.globalize_path("res://../")+take+"/"
	camera.fov=58.
	camera.attributes.dof_blur_amount=0.
	camera.global_position=front+Vector3(11.,7.5,19.)
	camera.look_at(front+Vector3(2.3,5.8,0.))
	if take=="bay":
		camera.global_position=front+Vector3(5.,6.5,8.5)
		camera.look_at(front+Vector3(2.2,5.6,0.))
	for i in 22: await RenderingServer.frame_post_draw
	var y:=size.y/maxi(1,roundi(size.y/3.7))+.71 if take=="upper" else .82
	if take=="bay": y=size.y/maxi(1,roundi(size.y/3.7))+.28
	var first:=front+Vector3((size.x*.5-.32 if take=="corner" else size.x*.11),y,.07)
	var second:=front+Vector3(-size.x*.11,y,.07)
	var max_angle:=0.
	var drop:=0.
	var seen:Dictionary={}
	var tracked:Dictionary={}
	world.detached.connect(func(change:Dictionary):
		if change.pose.origin.is_equal_approx(target.global_position) and seen.is_empty():
			seen.merge(change)
			tracked.body=sections.latest_core
			if is_instance_valid(tracked.body): tracked.y=tracked.body.global_position.y
	)
	for i in 120:
		if i==16: fx.play(&"burst",first,Vector3.BACK,1.66,Color.WHITE,1.)
		if i==33 and take not in ["corner","bay"]: fx.play(&"burst",second,Vector3.BACK,1.66,Color.WHITE,1.)
		await RenderingServer.frame_post_draw
		if is_instance_valid(tracked.get("body")) and tracked.body.visible and tracked.body.member==seen.id:
			drop=maxf(drop,tracked.y-tracked.body.global_position.y)
			max_angle=maxf(max_angle,tracked.body.global_basis.y.angle_to(Vector3.UP))
		if get_window().get_texture().get_image().save_jpg(path+"%04d.jpg"%i,.96)!=OK:
			push_error("Could not save structural take")
			return
	if seen.is_empty():
		push_error("No loss of support in "+take)
		return
	var glow=fx.get_parent().get_node_or_null("AfterRain")
	if not glow: glow=fx.get_parent().get_parent().get_node_or_null("AfterRain")
	if not glow or not glow.haze_glow or not glow.haze_glow.native_pass or not glow.haze_glow.dispatched or not fx.native_lights:
		push_error("Native compositor or effect light pool unavailable")
		return
	if pool!=snapshot(fx) or sections.chipped_count<=0:
		push_error("A collapse created or replaced a scene node, or bypassed the baked fracture path")
		return
	print("BAKED_POOL_OK ",take," nodes=",pool.size()," irregular=",sections.chipped_count)
	print("VIEW_RENDER_OK ",take)
	var remaining:bool=world.shell.has(seen.id)
	var partial:=take!="edge"
	var intact:=false
	if remaining:
		var standing:StaticBody3D=world.shell[seen.id]
		for shape in standing.get_children():
			if not shape is CollisionShape3D: continue
			var bounds:=AABB(shape.position-shape.shape.size*.5,shape.shape.size)
			if bounds.has_point(Vector3(-size.x*.41,-size.y*.5+.7,size.z*.5-.22)): intact=true
	print("BEARING ",take," position=",front," remaining=",remaining," intact=",intact," level=",seen.level," post=",seen.corner," lean=",seen.lean," angle_deg=",rad_to_deg(max_angle)," drop=",drop," pieces=",sections.source_pieces," facades=",sections.facade_pieces," splits=",sections.splits)
	if not seen.render_bound or sections.facade_pieces<=0 or sections.source_pieces<=0:
		push_error("Missing source facade or material")
	elif remaining!=partial or intact!=partial or (take=="corner" and seen.corner!=0) or (take=="upper" and seen.level!=1):
		push_error("Wrong failure region")
	elif take=="bay":
		if not seen.bay or seen.level!=1 or seen.pieces.size()!=3 or not seen.motion.upper.is_empty():
			push_error("Missing isolated wall, floor and ceiling")
			return
		await get_tree().physics_frame
		if not check_open_decks(seen,world.shell[seen.id],system.released):
			push_error("Missing deck opening or unsupported neighboring bay")
			return
		print("BEARING_OK ",take)
	elif seen.lean.z<=0. or max_angle<.015 or drop<.55 or sections.splits==0:
		push_error("Missing directional motion or impact breakup")
	else:
		print("BEARING_OK ",take)

# Check the live physics space, including any stale original collider.
# A loose fragment resting in the opening is allowed to block the probe.
func check_open_decks(change:Dictionary,shell:StaticBody3D,loose:Array) -> bool:
	var space:=shell.get_world_3d().direct_space_state
	var skip:Array[RID]=[]
	for body in loose: skip.append(body.get_rid())
	var aperture:=0
	var retained:=0
	for part in change.pieces:
		if part.wall: continue
		var deck:AABB=part.bounds
		var center:Vector3=change.pose*deck.get_center()
		var across:Vector3=change.normal.cross(Vector3.UP)
		var local:Vector3=change.pose.basis.inverse()*across
		var step:=local.abs().dot(deck.size)
		for neighbor in [-1,0,1]:
			var p:Vector3=center+across*(neighbor*step)
			var ray:=PhysicsRayQueryParameters3D.create(p+Vector3.UP*.5,p-Vector3.UP*.5,1,skip)
			var hit:=space.intersect_ray(ray)
			if neighbor==0 and hit.is_empty(): aperture+=1
			if neighbor!=0 and hit.get("collider")==shell: retained+=1
	print("BAY_COLLISION open=",aperture," retained=",retained)
	return aperture==2 and retained==4

func snapshot(fx:Node) -> PackedInt64Array:
	var ids:=PackedInt64Array()
	for group in [fx.structures,fx.destruction]:
		for node in group.find_children("*","Node",true,false):
			ids.append(node.get_instance_id())
	ids.sort()
	return ids
