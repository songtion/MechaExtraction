extends RefCounted

# Only scene mutations run here. The native solver owns the spatial index,
# support state, hit ordering and the cut boxes for rendering and physics.
signal detached(change:Dictionary)

var owner:Node3D
var native:RefCounted
var shell:Dictionary={}
var tower_sites:Dictionary={}
var cuts:ImageTexture
var bound_parts:=0
var last_change:Dictionary={}
var openings:=0
var removed:=0
var partial_failures:=0
var facade:ShaderMaterial
var moving_materials:Dictionary={}
var missing_render:=0
var window_fragments:=0
var surface_materials:Array[ShaderMaterial]=[]
var cube:=BoxMesh.new()
var spare_edges:Array[MeshInstance3D]=[]
var broken_edges:Dictionary={}
var deck_material:ShaderMaterial
var city:=false
const CHUNK=128
var standby:=Node3D.new()
var bodies:Array[StaticBody3D]=[]
var slots:Array[CollisionShape3D]=[]
var batches:Array[MultiMeshInstance3D]=[]

func setup(system:Node3D):
	owner=system
	native=ClassDB.instantiate(&"AfterRainBuildings")
	cube.size=Vector3.ONE
	var raid:=owner.get_parent().get_parent()
	bound_parts=native.call("build",raid)
	surface_materials.append(owner.wall)
	city=raid.has_node("AfterRain") and raid.get_node("AfterRain").region==&"ruins"
	if city:
		surface_materials.append_array(raid.get_node("AfterRain").architectural_surfaces)
		for shader in surface_materials:
			if shader.shader.resource_path.ends_with("/facade.gdshader"):
				facade=shader
	else:
		for batch in raid.find_children("*","MultiMeshInstance3D",true,false):
			if batch.has_meta("map_batch") and batch.material_override is ShaderMaterial:
				surface_materials.append(batch.material_override)
				break
	for source in surface_materials: moving(source)
	for batch in raid.find_children("*","MultiMeshInstance3D",true,false):
		if batch.has_meta("map_batch"): moving(batch.material_override)
	cuts=ImageTexture.create_from_image(native.call("atlas"))
	owner.add_child(standby)
	standby.hide()
	var count:=ClassDB.class_get_integer_constant(&"AfterRainBuildings",&"COLLIDERS")
	var capacity:=ClassDB.class_get_integer_constant(&"AfterRainBuildings",&"SHELLS")
	for i in capacity:
		var body:=StaticBody3D.new()
		body.collision_layer=0
		body.collision_mask=0
		var lip:=MeshInstance3D.new()
		var material:=ShaderMaterial.new()
		material.shader=preload("res://scripts/afterrain/fx/breach.gdshader")
		material.set_shader_parameter("stone",preload("res://scripts/afterrain/wall.png"))
		material.set_shader_parameter("aggregate",preload("res://scripts/afterrain/gravel_detail.png"))
		var bounds:=Image.create(2,32,false,Image.FORMAT_RGBAF)
		material.set_shader_parameter("windows",ImageTexture.create_from_image(bounds))
		lip.set_meta("bounds",bounds)
		lip.material_override=material
		lip.hide()
		if not deck_material: deck_material=material.duplicate()
		for seat in 2:
			var deck:=MeshInstance3D.new()
			deck.material_override=deck_material
			deck.hide()
			lip.add_child(deck)
		owner.add_child(lip)
		spare_edges.append(lip)
		owner.add_child(body)
		bodies.append(body)
	for i in count:
		var collider:=CollisionShape3D.new()
		collider.shape=BoxShape3D.new()
		standby.add_child(collider)
		slots.append(collider)
	# Each shell may have one partially filled batch.
	for i in capacity+ceili(float(count)/CHUNK):
		var model:=MultiMeshInstance3D.new()
		var batch:=MultiMesh.new()
		batch.transform_format=MultiMesh.TRANSFORM_3D
		batch.mesh=cube
		batch.use_colors=true
		batch.instance_count=CHUNK
		model.multimesh=batch
		standby.add_child(model)
		batches.append(model)
	print("MAP_MEMBERS ",bound_parts)

# Separate moving surfaces from the static world-space erasure mask.
# All other shader settings and authored textures come from the source.
func moving(source:Material) -> Material:
	if not source is ShaderMaterial: return source
	if not moving_materials.has(source):
		var material:=source.duplicate() as ShaderMaterial
		material.set_shader_parameter("has_wall_cuts",false)
		material.set_shader_parameter("damaged",false)
		if source==facade: material.set_shader_parameter("open_bays",false)
		moving_materials[source]=material
	return moving_materials[source]

func submit(at:Vector3,n:Vector3,power:float,tower:int,secondary:bool,blast:bool):
	native.call("submit",at,n,power,tower,secondary,blast)

func retire(id:int):
	if shell.has(id):
		var body:StaticBody3D=shell[id]
		body.collision_layer=0
		body.hide()
		for child in body.get_children():
			if child is CollisionShape3D:
				child.reparent(standby,false)
				slots.append(child)
			elif child is MultiMeshInstance3D:
				child.reparent(standby,false)
				batches.append(child)
			else: child.hide()
		for other in body.get_collision_exceptions():
			if is_instance_valid(other): body.remove_collision_exception_with(other)
		bodies.append(body)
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
			if not change.strength.is_empty(): owner.blocks[tower].supports=change.strength
		elif not change.render_bound:
			missing_render+=1
		if change.detached and not change.bay: clear_edges(change)
		retire(change.id)
		if change.plume>=0: owner.free_plume(change.plume,change.pose,change.parts)
		# Remove local surface marks that would otherwise float in air.
		var damage=owner.fx.destruction
		for key in damage.scars.keys():
			var scar:Node3D=damage.scars[key]
			if change.opening.grow(.24).has_point(scar.global_position):
				damage.retire_scar(key)
		if not change.gone: replace_shell(change)
		if change.detached:
			if change.bay:
				openings+=1
				break_glazing(change,damage)
			if change.gone: removed+=1
			else: partial_failures+=1
			owner.collapse_member(change)
			detached.emit(change)
		else:
			openings+=1
			var normal:Vector3=change.normal
			if absf(normal.y)<.01:
				break_glazing(change,damage)
			damage.shed(change.point,normal,damage.WALL,.63,change.windows)
			owner.dust(change.point,normal,.92)
	var image:Image=native.call("atlas")
	if cuts.get_height()!=image.get_height(): cuts.set_image(image)
	else: cuts.update(image)
	for material in surface_materials:
		material.set_shader_parameter("wall_cuts",cuts)
		material.set_shader_parameter("has_wall_cuts",true)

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
	var body:StaticBody3D=bodies.pop_back()
	body.set_meta("map_shell",change.id)
	body.set_meta("load_bearing",change.tower)
	body.global_transform=change.pose
	body.collision_layer=1
	body.show()
	var boxes:PackedVector3Array=change.parts
	var count:=boxes.size()/2
	var batch:MultiMesh
	for i in count:
		var size:=boxes[2*i+1]
		var collider:CollisionShape3D=slots.pop_back()
		collider.shape.size=size
		collider.position=boxes[2*i]
		collider.reparent(body,false)
		# Office quadrants already contain their own glazing and trim.
		if change.tower>=0: continue
		if i%CHUNK==0:
			var model:MultiMeshInstance3D=batches.pop_back()
			batch=model.multimesh
			batch.visible_instance_count=mini(CHUNK,count-i)
			model.material_override=moving(change.material)
			model.reparent(body,false)
		var center:=collider.position
		if city and minf(change.size.x,change.size.z)>=5.:
			if is_equal_approx(size.x,.44): center.x-=signf(center.x)*.73
			if is_equal_approx(size.z,.44): center.z-=signf(center.z)*.73
		batch.set_instance_color(i%CHUNK,change.tint)
		batch.set_instance_transform(i%CHUNK,Transform3D(Basis.from_scale(size),center))
	shell[change.id]=body
	if not change.detached or change.bay:
		dress_break(body,change)
	elif change.corner>=0 and change.tower<0:
		for piece in change.pieces:
			if piece.has("return_side") and spare_edges.size()>12:
				dress_break(body,change,piece)

# A second hole in the same wall replaces the collision shell. Keep the
# first cut until the storey actually comes down.
func clear_edges(change:Dictionary):
	if not broken_edges.has(change.id): return
	var active:Array=broken_edges[change.id]
	for i in range(active.size()-1,-1,-1):
		var lip:MeshInstance3D=active[i]
		if not change.gone and not change.opening.grow(.1).has_point(lip.get_meta("anchor")): continue
		active.remove_at(i)
		lip.hide()
		for deck in lip.get_children(): deck.hide()
		spare_edges.append(lip)
	if active.is_empty(): broken_edges.erase(change.id)

func dress_break(body:StaticBody3D,change:Dictionary,edge:Dictionary={}):
	var corner:=not edge.is_empty()
	var profile:int=(change.id+edge.slot)%owner.cache.rims.size() if corner else change.profile
	if profile<0 or spare_edges.is_empty() or change.tower>=0: return
	var size:Vector3=change.size
	var direction:Vector3=body.global_basis.inverse()*(edge.normal if corner else change.normal)
	var axis:=direction.abs().max_axis_index()
	if axis==1 or size.y<2.6: return
	var span:Vector3=change.opening.size+Vector3.ONE*.17
	var center:Vector3=body.to_local(change.opening.get_center())
	if change.bay or corner:
		var wall:AABB=edge.bounds if corner else change.pieces[0].bounds
		span=wall.size
		center=wall.get_center()
	var anchor:=body.to_global(center)
	center[axis]=direction[axis]*size[axis]*.5
	var lip:MeshInstance3D=spare_edges.back()
	var material:ShaderMaterial=lip.material_override
	material.set_shader_parameter("window_count",0)
	material.set_shader_parameter("through_floor",center.y-span.y*.5<=-size.y*.5+.01)
	material.set_shader_parameter("return_side",edge.get("return_side",0.))
	var windows:Array=edge.windows if corner else change.windows
	if not windows.is_empty():
		var bounds:Image=lip.get_meta("bounds")
		if windows.size()>bounds.get_height(): return
		for i in windows.size():
			var bay:AABB=windows[i]
			bounds.set_pixel(0,i,Color(bay.position.x,bay.position.y,bay.position.z))
			bounds.set_pixel(1,i,Color(bay.end.x,bay.end.y,bay.end.z))
		var texture:ImageTexture=material.get_shader_parameter("windows")
		texture.update(bounds)
		material.set_shader_parameter("window_count",windows.size())
	spare_edges.pop_back()
	if not broken_edges.has(change.id): broken_edges[change.id]=[]
	broken_edges[change.id].append(lip)
	lip.set_meta("anchor",anchor)
	var depth:=minf(span[axis],4.8)
	if city and is_equal_approx(span[axis],.44): depth+=.73
	var frame:=Basis(Vector3.UP.cross(direction),Vector3.UP,direction)
	lip.mesh=owner.cache.rims[profile]
	lip.global_transform=body.global_transform*Transform3D(frame*Basis.from_scale(Vector3(span[2-axis],span.y,depth)),center-direction*depth*.5)
	# The horizontal panels use the same local XY frame as falling_sections.
	for i in range(1,change.pieces.size() if change.bay else 1):
		var piece:Dictionary=change.pieces[i]
		var bounds:AABB=piece.bounds
		var deck:MeshInstance3D=lip.get_child(i-1)
		deck.mesh=owner.cache.rims[(change.id+piece.slot)%owner.cache.rims.size()]
		var basis:=Basis(Vector3.RIGHT,Vector3.FORWARD,Vector3.UP)
		deck.global_transform=body.global_transform*Transform3D(basis*Basis.from_scale(Vector3(bounds.size.x,bounds.size.z,bounds.size.y)),bounds.get_center())
		deck.show()
	lip.show()
