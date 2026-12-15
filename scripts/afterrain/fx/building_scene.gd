extends RefCounted

# Only scene mutations run here. The native solver owns the spatial index,
# support state, hit ordering and the cut boxes for rendering and physics.
var owner:Node3D
var native:RefCounted
var shell:Dictionary={}
var tower_sites:Dictionary={}
var cuts:ImageTexture
var bound_parts:=0
var last_change:Dictionary={}
var openings:=0
var removed:=0
var missing_render:=0
var window_fragments:=0
var surface_materials:Array[ShaderMaterial]=[]
var cube:=BoxMesh.new()
var rim:=PlaneMesh.new()
var city:=false

func setup(system:Node3D):
	owner=system
	native=ClassDB.instantiate(&"AfterRainBuildings")
	cube.size=Vector3.ONE
	rim.subdivide_width=159
	rim.subdivide_depth=6
	var raid:=owner.get_parent().get_parent()
	bound_parts=native.call("build",raid)
	surface_materials.append(owner.wall)
	city=raid.has_node("AfterRain")
	if city:
		surface_materials.append_array(raid.get_node("AfterRain").architectural_surfaces)
	else:
		for batch in raid.get_children():
			if batch.has_meta("map_batch") and batch.material_override is ShaderMaterial:
				surface_materials.append(batch.material_override)
				break
	print("MAP_MEMBERS ",bound_parts)

func submit(at:Vector3,n:Vector3,power:float,tower:int,secondary:bool,blast:bool):
	native.call("submit",at,n,power,tower,secondary,blast)

func retire(id:int):
	if shell.has(id):
		var body:StaticBody3D=shell[id]
		body.collision_layer=0
		body.hide()
		body.queue_free()
		shell.erase(id)

func detach_tower(index:int):
	if tower_sites.has(index): retire(tower_sites[index])

func apply_changes():
	var result:Array=native.call("poll")
	if result.is_empty(): return
	for change in result:
		last_change=change
		var tower:int=change.tower
		if tower>=0:
			tower_sites[tower]=change.id
			if owner.blocks[tower].failed: continue
		elif not change.render_bound:
			missing_render+=1
		retire(change.id)
		if change.plume>=0: owner.free_plume(change.plume,change.pose,change.parts)
		# Remove local surface marks that would otherwise float in air.
		var damage=owner.fx.destruction
		for key in damage.scars.keys():
			var scar:Node3D=damage.scars[key]
			if change.opening.grow(.24).has_point(scar.global_position):
				scar.queue_free()
				damage.scars.erase(key)
		if change.gone:
			removed+=1
			owner.collapse_member(change)
		else:
			openings+=1
			replace_shell(change)
			var normal:Vector3=change.normal
			if absf(normal.y)<.01:
				break_glazing(change,damage)
			damage.shed(change.point,normal,damage.WALL,.63,change.windows)
			owner.dust(change.point,normal,.92)
	var image:Image=native.call("atlas")
	if not cuts:
		cuts=ImageTexture.create_from_image(image)
		for material in surface_materials:
			material.set_shader_parameter("wall_cuts",cuts)
			material.set_shader_parameter("has_wall_cuts",true)
	elif cuts.get_height()!=image.get_height(): cuts.set_image(image)
	else: cuts.update(image)

func break_glazing(change:Dictionary,damage:Node3D):
	var normal:Vector3=change.normal
	var right:=Vector3.UP.cross(normal)
	var opening:AABB=change.opening.grow(.085)
	for bay:AABB in change.windows:
		var cut:=opening.intersection(bay)
		if not cut.has_volume(): continue
		var span:=Vector2(cut.size.dot(right.abs()),cut.size.y)
		if minf(span.x,span.y)<.035: continue
		var center:=cut.get_center()
		var skin:float=.027 if change.tower<0 else -.38*change.size.x/10.76
		center+=normal*((bay.get_center()-center).dot(normal)+.5+skin)
		var count:int=damage.emitted_glass
		damage.shatter(center,normal,minf(span.length(),1.66),0.,Rect2(-span*.5,span),0.,true)
		window_fragments+=damage.emitted_glass-count

func replace_shell(change:Dictionary):
	var body:=StaticBody3D.new()
	body.collision_layer=1
	body.collision_mask=0
	body.set_meta("map_shell",change.id)
	var boxes:PackedVector3Array=change.parts
	var batch:=MultiMesh.new()
	batch.transform_format=MultiMesh.TRANSFORM_3D
	batch.mesh=cube
	batch.instance_count=boxes.size()/2
	for i in batch.instance_count:
		var size:=boxes[2*i+1]
		var collider:=CollisionShape3D.new()
		var shape:=BoxShape3D.new()
		shape.size=size
		collider.shape=shape
		collider.position=boxes[2*i]
		body.add_child(collider)
		var center:=collider.position
		# Behind physical city windows leave space for the recessed blinds.
		if city and minf(change.size.x,change.size.z)>=5.:
			if is_equal_approx(size.x,.44): center.x-=signf(center.x)*.73
			if is_equal_approx(size.z,.44): center.z-=signf(center.z)*.73
		batch.set_instance_transform(i,Transform3D(Basis.from_scale(size),center))
	var model:=MultiMeshInstance3D.new()
	model.multimesh=batch
	var material:=StandardMaterial3D.new()
	material.albedo_color=change.tint
	material.albedo_texture=preload("res://scripts/afterrain/wall.png")
	material.normal_enabled=true
	material.normal_texture=preload("res://scripts/afterrain/wall_normal.png")
	material.uv1_triplanar=true
	material.uv1_world_triplanar=true
	material.uv1_scale=Vector3.ONE*.21
	material.roughness=.84
	model.material_override=material
	body.add_child(model)
	owner.add_child(body)
	body.global_transform=change.pose
	shell[change.id]=body
	dress_break(body,change)

# Reuse a tessellated strip. The vertex shader wraps it around the clear
# opening. The collision shape is still supplied by the building solver.
func dress_break(body:StaticBody3D,change:Dictionary):
	var size:Vector3=change.size
	var p:Vector3=body.to_local(change.point)
	var axis:=(p/size).abs().max_axis_index()
	if axis==1 or size.y<2.6 or not body.global_basis.is_equal_approx(Basis.IDENTITY): return
	var span:Vector3=change.opening.size
	var center:Vector3=body.to_local(change.opening.get_center())
	var direction:=Vector3.ZERO
	direction[axis]=signf(p[axis])
	center[axis]=direction[axis]*size[axis]*.5
	var half_span:=Vector2(span[2-axis],span.y)*.5
	var material:=ShaderMaterial.new()
	material.shader=preload("res://scripts/afterrain/fx/breach.gdshader")
	material.set_shader_parameter("stone",preload("res://scripts/afterrain/wall.png"))
	material.set_shader_parameter("aggregate",preload("res://scripts/afterrain/gravel_detail.png"))
	material.set_shader_parameter("half_span",half_span)
	material.set_shader_parameter("through_floor",center.y-half_span.y<=-size.y*.5)
	material.set_shader_parameter("variation",float(change.id%101))
	if not change.windows.is_empty():
		var bounds:=Image.create(2,change.windows.size(),false,Image.FORMAT_RGBAF)
		for i in change.windows.size():
			var bay:AABB=change.windows[i]
			bounds.set_pixel(0,i,Color(bay.position.x,bay.position.y,bay.position.z))
			bounds.set_pixel(1,i,Color(bay.end.x,bay.end.y,bay.end.z))
		material.set_shader_parameter("windows",ImageTexture.create_from_image(bounds))
		material.set_shader_parameter("window_count",change.windows.size())
	var depth:=size[axis] if minf(size.x,size.z)<5. else (1.15 if city else .44)
	material.set_shader_parameter("depth",minf(depth,4.8))
	var lip:=MeshInstance3D.new()
	lip.mesh=rim
	lip.material_override=material
	lip.transform=Transform3D(Basis(Vector3.UP.cross(direction),Vector3.UP,direction),center)
	var extent:=Vector3(half_span.x+.6,half_span.y+.6,depth+.4)
	lip.custom_aabb=AABB(-extent,extent*2.)
	body.add_child(lip)
