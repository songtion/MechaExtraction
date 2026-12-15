extends Node3D

# Surface marks are local effects. In offline raids the building system also
# replaces world collisions when an opening or structural failure is confirmed.
const PANE=1
const WALL=2
const PIPE=3
const FLOOR=4
const MAX_DEBRIS=72
const SMALL=32
const RUBBLE=8
const BED=16
var field: RefCounted
var district: Node3D
var atlas: ImageTexture
var receivers: Array[ShaderMaterial]=[]
var factory:=false
var scars: Dictionary={}
var debris: Array[RigidBody3D]=[]
var stone:=StandardMaterial3D.new()
var gravel:StandardMaterial3D
var rust:=StandardMaterial3D.new()
var cache:=preload("res://scripts/afterrain/fx/break_cache.gd").new()
var spare:Array[RigidBody3D]=[]
var marks:Array[MeshInstance3D]=[]
var glass:=ShaderMaterial.new()
var glass_contact:=PhysicsMaterial.new()
var pane_radii:Dictionary={}
var emitted_glass:=0
var last_material:=0
var pipe_frames: Array[Transform3D]=[]
var rng:=RandomNumberGenerator.new()


func setup(zone: Node3D, industrial: bool):
	district=zone
	factory=industrial
	if not cache.load_assets():
		push_error("Missing or invalid collapse.bin. Rebuild destruction data in the DeepBlue editor.")
		return
	field=ClassDB.instantiate(&"AfterRainDamage")
	if factory:
		receivers.append(district.iron)
		for node in district.find_children("*","MultiMeshInstance3D",true,false):
			var mm:MultiMesh=node.multimesh
			if not mm.mesh is CylinderMesh or mm.mesh.rings<1: continue
			for i in mm.instance_count:
				pipe_frames.append(node.global_transform*mm.get_instance_transform(i))
	elif district.name==&"AfterRain":
		receivers.assign(district.damage_surfaces)
	stone.vertex_color_use_as_albedo=true
	stone.albedo_color=Color(.58,.52,.43)
	stone.cull_mode=BaseMaterial3D.CULL_DISABLED
	stone.roughness=.81
	stone.albedo_texture=preload("res://scripts/afterrain/wall.png")
	stone.normal_enabled=true
	stone.normal_texture=preload("res://scripts/afterrain/cast_normal.png")
	stone.normal_scale=.72
	gravel=stone.duplicate() as StandardMaterial3D
	gravel.albedo_texture=preload("res://scripts/afterrain/road.png")
	gravel.normal_texture=preload("res://scripts/afterrain/road_normal.png")
	gravel.albedo_color=Color(.72,.69,.62)
	rust.metallic=.68
	rust.roughness=.47
	rust.albedo_color=Color(.33,.18,.13)
	glass.shader=preload("res://scripts/afterrain/fx/fragment.gdshader")
	glass_contact.friction=.54
	glass_contact.bounce=.18

	rng.seed=311
	atlas=ImageTexture.create_from_image(field.call("atlas"))
	for i in MAX_DEBRIS:
		var body:=RigidBody3D.new()
		body.collision_layer=0
		body.collision_mask=0
		body.continuous_cd=true
		var visual:=MeshInstance3D.new()
		var collider:=CollisionShape3D.new()
		var box:=BoxShape3D.new()
		collider.shape=box
		body.set_meta("box",box)
		body.add_child(visual)
		body.add_child(collider)
		add_child(body)
		park(body)
	for i in 128:
		var pit:=MeshInstance3D.new()
		pit.gi_mode=GeometryInstance3D.GI_MODE_DISABLED
		var bars:=MultiMeshInstance3D.new()
		bars.multimesh=cache.steel
		bars.material_override=rust
		pit.add_child(bars)
		var floor_body:=StaticBody3D.new()
		floor_body.collision_layer=0
		floor_body.collision_mask=0
		var collider:=CollisionShape3D.new()
		floor_body.add_child(collider)
		pit.add_child(floor_body)
		pit.hide()
		add_child(pit)
		marks.append(pit)

var wall_limits:Dictionary={}

# Negative means glass, zero a steel profile or unrelated mesh. Positive
# clearance limits a spall to the continuous concrete around this point.
func wall_clearance(at:Vector3,n:Vector3,contact:Dictionary={}) -> float:
	var nearest:=INF
	# A bay may straddle the edge of its 32 m batching cell.
	for z in range(floori((at.z-3.)/32.),floori((at.z+3.)/32.)+1):
		for x in range(floori((at.x-3.)/32.),floori((at.x+3.)/32.)+1):
			var batch:=district.get_node_or_null("RainBay_%d_%d"%[x,z]) as MultiMeshInstance3D
			if not batch: continue
			var local:=batch.to_local(at)
			for i in batch.multimesh.instance_count:
				var frame:=batch.multimesh.get_instance_transform(i)
				if frame.basis.z.dot(n)<.98: continue
				var p:=frame.affine_inverse()*local
				if absf(p.z)>.072: continue
				var w:=frame.basis.x.length()
				var h:=frame.basis.y.length()
				var dx:=(absf(p.x)-.5)*w
				var dy:=(absf(p.y)-.5)*h
				if dx<0. and dy<0.:
					contact.frame=true
					var layout:=batch.multimesh.get_instance_custom_data(i).a
					var count:=floorf(layout)
					var split:=layout-count
					var across:=(p.x+.5)*count
					var post:=absf(across-roundf(across))*w/count
					if post<.034 or dx>-.064 or dy>-.064 or (split>0. and absf(p.y+.5-split)*h<.034): return 0.
					contact.region=hash([batch.name,i,floori(across),p.y+.5>split])
					var x0:float=-fposmod(across,1.)*w/count
					var y0:float=-(p.y+.5)*h
					var ylo:=y0+(split*h if p.y+.5>split else 0.)
					var yhi:=y0+(h if p.y+.5>split else split*h)
					var left:=x0+(.064 if across<1. else .032)
					var right:=x0+w/count-(.064 if across>=count-1. else .032)
					contact.bounds=Rect2(left,ylo+.034,right-left,yhi-ylo-.068)
					return -1.
				var distance:=Vector2(maxf(0.,dx),maxf(0.,dy)).length()
				if distance<nearest:
					nearest=distance
					var jambs:PackedFloat32Array=batch.get_meta("jamb_width")
					contact.pier=dy<0. and absf(jambs[i]-dx)<.215
	return maxf(0.,(nearest-.025)*.76) if nearest<1.88 else 0.

func pipe_contact(at:Vector3,n:Vector3,reach:float) -> Variant:
	var best:=reach
	var result=null
	for frame in pipe_frames:
		var p:=frame.affine_inverse()*at
		var radial:=Vector3(p.x,0.,p.z)
		if absf(p.y)>.5: continue
		var dir:Vector3=radial.normalized() if radial.length()>.001 else (frame.basis.inverse()*n).normalized()
		var nearest:=frame*(Vector3.UP*p.y+dir*.5)
		if nearest.distance_to(at)<best:
			best=nearest.distance_to(at)
			result=[nearest,(frame.basis*dir).normalized()]
	return result

func receive(event:StringName,at:Vector3,n:Vector3,power:float):
	if not field or power<=0.: return
	var burst:=event==&"burst"
	if not burst: at-=n*.06
	if factory:
		var pipe=pipe_contact(at,n,.56 if not burst else minf(power,1.75))
		if pipe!=null:
			strike(pipe[0],pipe[1],PIPE,power*(1.34 if burst else .77))
			if not burst: return
	if not burst:
		surface(at,n,power,false)
		return
	# Resolve a blast to actual nearby surfaces, never to the empty air.
	var reach:=clampf(power*1.53,.7,4.)
	var space:=get_world_3d().direct_space_state
	for axis in [Vector3.DOWN,Vector3.RIGHT,Vector3.LEFT,Vector3.FORWARD,Vector3.BACK]:
		var ray:=PhysicsRayQueryParameters3D.create(at-axis*.14,at+axis*reach,1)
		var hit:=space.intersect_ray(ray)
		if hit.is_empty(): continue
		var distance:=at.distance_to(hit.position)
		surface(hit.position,hit.normal,power*(1.-.67*distance/reach),true)

func surface(at:Vector3,n:Vector3,power:float,blast:bool):
	if n.y>.98 and absf(at.y)<.012:
		if blast or power>1.2: strike(at,n,FLOOR,power*1.14)
		return
	if absf(n.y)<.1 and not factory:
		var contact:Dictionary={}
		var room:=wall_clearance(at,n,contact)
		if room<0.:
			strike(at,n,PANE,power*(1.36 if blast else .84),INF,contact.region,.027,null,contact.bounds)
			return
		elif contact.has("frame"):
			return
		elif room>.08 and (blast or power>1.1):
			# The collision wall is flat. The narrow concrete piers project
			# 16.5 cm from that plane, the rest of the skin only 2.7 cm.
			strike(at,n,WALL,power*(1.36 if blast else .84),room,0,.165 if contact.pier else .027)
	var structures=get_parent().structures
	if structures: structures.world.submit(at,n,power,-1,false,blast)

func strike(at:Vector3,normal:Vector3,kind:int,power:float,limit:=INF,region:=0,skin:=.027,storey:Node3D=null,bounds:=Rect2()):
	last_material=kind
	var slot:int=field.call("impact",at,normal,kind,power,region)
	if slot<0: return
	var data:Image=field.call("atlas")
	if kind==WALL: wall_limits[slot]=minf(limit,wall_limits.get(slot,INF))
	for id in wall_limits:
		var bounded:=data.get_pixel(id,128)
		bounded.a=minf(bounded.a,wall_limits[id])
		data.set_pixel(id,128,bounded)
	atlas.update(data)
	for surface_mat in receivers:
		surface_mat.set_shader_parameter("breaches",atlas)
		surface_mat.set_shader_parameter("damaged",true)
	var record:=data.get_pixel(slot,128)
	var target:=data.get_pixel(slot,129)
	var radius:=record.a
	var center:=Vector3(record.r,record.g,record.b)
	var axis:=Vector3(target.r,target.g,target.b)
	var type:=int(target.a)
	rng.seed=hash(center)+int(radius*317.)
	if type==WALL or type==FLOOR:
		var pit:=marks[slot]
		var pattern:Array=cache.pits[(slot%2)*2+int(type==WALL)]
		pit.mesh=pattern[0]
		pit.material_override=stone if type==WALL else gravel
		var parent:Node3D=storey if storey else self
		if pit.get_parent()!=parent: pit.reparent(parent,false)
		var across:=axis.cross(Vector3.FORWARD if type==FLOOR else Vector3.UP).normalized()
		pit.global_transform=Transform3D(Basis(across,axis,across.cross(axis)).scaled(Vector3.ONE*radius),center+axis*(skin if type==WALL else .001))
		pit.get_child(0).visible=type==WALL and radius>.63
		var floor_body:StaticBody3D=pit.get_child(1)
		floor_body.collision_layer=BED if type==FLOOR else 0
		if type==FLOOR: floor_body.get_child(0).shape=pattern[1]
		pit.show()
		scars[slot]=pit
	if type==PANE:
		var previous:float=pane_radii.get(slot,0.)
		pane_radii[slot]=radius
		var offset:=at-center
		bounds.position+=Vector2(offset.dot(Vector3.UP.cross(axis)),offset.y)
		shatter(center,axis,radius,previous,bounds,skin)
	elif type!=PIPE: shed(center,axis,type,radius)

func retire_scar(slot:int):
	var pit:=marks[slot]
	pit.hide()
	pit.get_child(1).collision_layer=0
	if pit.get_parent()!=self: pit.reparent(self,false)
	scars.erase(slot)

func park(body:RigidBody3D):
	body.hide()
	body.collision_layer=0
	body.collision_mask=0
	body.linear_velocity=Vector3.ZERO
	body.angular_velocity=Vector3.ZERO
	body.gravity_scale=0.
	body.sleeping=true
	spare.append(body)

func acquire() -> RigidBody3D:
	var body:RigidBody3D=spare.pop_back() if not spare.is_empty() else debris.pop_front()
	body.show()
	body.collision_layer=SMALL
	body.gravity_scale=1.
	body.sleeping=false
	debris.append(body)
	return body

func shatter(center:Vector3,axis:Vector3,radius:float,previous:float,bounds:Rect2,skin:float,coarse:=false,carry:=Vector3.ZERO):
	if radius<=previous: return
	# Use a smaller baked ring for a narrow opening. Leave fragments
	# beyond the clipped boundary attached to their frame.
	var fit:=radius
	if bounds.has_area(): fit=minf(fit,.78*minf(bounds.size.x,bounds.size.y))
	var bin:=cache.RADII.size()-1
	while bin>0 and cache.RADII[bin]>fit+.0001: bin-=1
	var span:float=cache.RADII[bin]
	var phase:float=(center*8.+Vector3.ONE*.5).floor().dot(Vector3(.065,.275,.045))
	var frame:=Basis(Vector3.UP.cross(axis).normalized(),Vector3.UP,axis)
	var orientation:=frame*Basis(Vector3.BACK,phase)
	for piece in cache.shards[int(coarse)]:
		var local:Vector3=piece.offset*span
		# No fresh clipping. Only release shards wholly in this lite.
		if previous>0. and local.length()<=minf(previous*.55,span*.22): continue
		var inside:=true
		if bounds.has_area():
			for v:Vector3 in piece.vertices:
				var p:=local+v*span
				if not bounds.has_point(Vector2(p.x,p.y).rotated(phase)):
					inside=false
					break
		if not inside: continue
		var body:=acquire()
		var visual:MeshInstance3D=body.get_child(0)
		visual.mesh=piece.mesh
		visual.material_override=glass
		visual.scale=Vector3(span,span,1.)
		visual.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		body.get_child(1).shape=piece.shapes[bin]
		body.mass=piece.mass*span*span
		var offset:=orientation*local
		body.physics_material_override=glass_contact
		body.collision_mask=1|RUBBLE|SMALL
		body.angular_damp=.81
		body.global_transform=Transform3D(orientation,center+offset+axis*(skin+.018))
		var fraction:=clampf(offset.length()/radius,.0,1.)
		var toss:=clampf(.26/sqrt(body.mass),.35,1.75)*(1.-fraction*.54)
		body.linear_velocity=carry+axis*(.29+toss*1.41)+offset*toss*rng.randf_range(.36,2.)
		body.angular_velocity=orientation*Vector3(rng.randf_range(-8.,8.),rng.randf_range(-10.,10.),rng.randf_range(-3.,3.))*toss
		emitted_glass+=1

func shed(center:Vector3,axis:Vector3,kind:int,radius:float,windows:Array=[]):
	var count:=clampi(roundi(radius*22.),6,32)
	var across:=axis.cross(Vector3.FORWARD if kind==FLOOR else Vector3.UP).normalized()
	var up:=axis.cross(across)
	for i in count:
		var phi:=TAU*i/count
		var outward:=across*sin(phi)+up*cos(phi)
		var start:=center+outward*radius*rng.randf_range(.26,.82)+axis*.17
		var over_glass:=false
		for opening:AABB in windows:
			if opening.grow(.14).has_point(start):
				over_glass=true
				break
		if over_glass: continue
		var body:=acquire()
		body.collision_mask=(BED if kind==FLOOR else 1)|RUBBLE|SMALL
		body.physics_material_override=null
		body.angular_damp=0.
		var visual:MeshInstance3D=body.get_child(0)
		visual.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_ON
		var size:=rng.randf_range(.039,.21)*clampf(radius,.64,1.25)
		visual.mesh=cache.chips[i%cache.chips.size()]
		visual.scale=Vector3(size*1.46,size,size*.87)
		var box:BoxShape3D=body.get_meta("box")
		box.size=visual.scale*Vector3(1.20,.92,1.02)
		body.get_child(1).shape=box
		body.mass=box.size.x*box.size.y*box.size.z*1560.
		visual.material_override=gravel if kind==FLOOR else stone
		body.rotation=Vector3(rng.randf(),rng.randf(),rng.randf())*TAU
		body.global_position=start
		if kind==FLOOR:
			body.global_position=center+outward*radius*rng.randf_range(.12,.69)+axis*.16
			body.linear_velocity=axis*rng.randf_range(.83,2.22)+outward*radius*rng.randf_range(.13,.53)
		else:
			body.linear_velocity=axis*rng.randf_range(.64,2.84)+outward*rng.randf_range(.17,2.1)
		body.angular_velocity=Vector3(sin(phi),cos(phi),rng.randf())*rng.randf_range(1.,11.)
var cleanup_time:=0.

func _physics_process(delta:float):
	cleanup_time+=delta
	if cleanup_time<1.: return
	cleanup_time=0.
	for i in range(debris.size()-1,-1,-1):
		if debris[i].global_position.y < -35.:
			park(debris[i])
			debris.remove_at(i)
