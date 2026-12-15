extends Node3D

# Surface marks are local effects. In offline raids the building system also
# replaces world collisions when an opening or structural failure is confirmed.
const PANE=1
const WALL=2
const PIPE=3
const FLOOR=4
const MAX_DEBRIS=72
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
var chips:Array[ArrayMesh]=[]
const GlassBreak=preload("res://scripts/afterrain/fx/glass_break.gd")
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
	for i in 6: chips.append(broken_stone())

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
	if not atlas:
		atlas=ImageTexture.create_from_image(data)
		for surface_mat in receivers:
			surface_mat.set_shader_parameter("breaches",atlas)
			surface_mat.set_shader_parameter("damaged",true)
	else:
		atlas.update(data)
	var record:=data.get_pixel(slot,128)
	var target:=data.get_pixel(slot,129)
	var radius:=record.a
	var center:=Vector3(record.r,record.g,record.b)
	var axis:=Vector3(target.r,target.g,target.b)
	var type:=int(target.a)
	rng.seed=hash(center)+int(radius*317.)
	if type==WALL or type==FLOOR:
		if scars.has(slot): scars[slot].queue_free()
		var pit:=MeshInstance3D.new()
		pit.mesh=bowl(radius,type==WALL)
		pit.material_override=stone if type==WALL else gravel
		pit.gi_mode=GeometryInstance3D.GI_MODE_DISABLED
		# Marks on a structural wall leave with that particular floor.
		if storey: storey.add_child(pit)
		else: add_child(pit)
		var across:=axis.cross(Vector3.FORWARD if type==FLOOR else Vector3.UP).normalized()
		pit.global_transform=Transform3D(Basis(across,axis,across.cross(axis)),center+axis*(skin if type==WALL else .001))
		scars[slot]=pit
		if type==WALL and radius>.63: exposed_steel(pit,radius)
		if type==FLOOR:
			# Shards inside the excavated area need the displaced surface.
			# Layer 16 is private to rubble. Keep traversal and AI unchanged.
			var floor_body:=StaticBody3D.new()
			floor_body.collision_layer=16
			floor_body.collision_mask=0
			var bowl_shape:=CollisionShape3D.new()
			bowl_shape.shape=pit.mesh.create_trimesh_shape()
			floor_body.add_child(bowl_shape)
			pit.add_child(floor_body)
	if type==PANE:
		var previous:float=pane_radii.get(slot,0.)
		pane_radii[slot]=radius
		var offset:=at-center
		bounds.position+=Vector2(offset.dot(Vector3.UP.cross(axis)),offset.y)
		shatter(center,axis,radius,previous,bounds,skin)
	elif type!=PIPE: shed(center,axis,type,radius)

# Triangulate irregular aggregate samples instead of radiating triangles
# from one vertex. Match the major lobes in damage.gdshaderinc.
func bowl(radius:float,wall:bool) -> ArrayMesh:
	var points:=PackedVector2Array()
	var heights:=PackedFloat32Array()
	var colors:=PackedColorArray()
	for i in 480:
		var angle:=TAU*i*.618034
		var r:=sqrt(rng.randf())*.868
		if i>=300:
			angle=TAU*(i%60+rng.randf_range(-.23,.23))/60.
			r=[.864,.948,1.13][(i-300)/60]
		var jagged:=.096*sin(3.*angle+.8)+.058*cos(7.*angle)+.03*sin(13.*angle)
		var radial:=r*(1.+jagged)+rng.randf_range(-.016,.016)
		var uv:=Vector2.from_angle(angle)*radial
		var inner:=smoothstep(.34,.91,r+.38*jagged)
		var chip:=rng.randf_range(-.025,.027)
		var y:=lerpf(-.296,-.018,inner)+chip*(.43+inner)
		if i>=360: y=rng.randf_range(.013,.077) if i<420 else -.018
		if wall: y=clampf(y*radius*1.26,-.42,.054)/radius
		points.append(uv)
		heights.append(y)
		var tone:=lerpf(.24,1.,inner)*rng.randf_range(.74,1.21)
		if wall: tone*=lerpf(.56,1.23,smoothstep(.54,.95,r))
		colors.append(Color(.98*tone,.96*tone,.89*tone))
	var faces:=Geometry2D.triangulate_delaunay(points)
	var tool:=SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_smooth_group(-1)
	for i in range(0,faces.size(),3):
		var a:=faces[i]
		var b:=faces[i+1]
		var c:=faces[i+2]
		if (points[b]-points[a]).cross(points[c]-points[a])<0.:
			b=faces[i+2]
			c=faces[i+1]
		for index in [a,b,c]:
			var point:=points[index]
			tool.set_uv(point*radius*.85)
			tool.set_color(colors[index])
			tool.add_vertex(Vector3(point.x,heights[index],point.y)*radius)
	tool.generate_normals()
	tool.generate_tangents()
	return tool.commit()

func exposed_steel(pit:MeshInstance3D,radius:float):
	for i in 9:
		var theta:=TAU*i/9.+rng.randf_range(-.16,.16)
		var radial:=Vector3(cos(theta),0.,sin(theta))
		var root:=radial*radius*.966-Vector3.UP*.086
		var elbow:=root-radial*radius*rng.randf_range(.13,.39)+Vector3.UP*.048
		var tip:=elbow-radial*.13+Vector3(rng.randf_range(-.14,.11),rng.randf_range(-.21,.17),.16)
		for pair in [[root,elbow],[elbow,tip]]:
			var wire:=MeshInstance3D.new()
			var bar:=CylinderMesh.new()
			bar.top_radius=.013
			bar.bottom_radius=.013
			bar.radial_segments=7
			bar.rings=0
			bar.height=pair[0].distance_to(pair[1])
			wire.mesh=bar
			wire.material_override=rust
			wire.position=(pair[0]+pair[1])*.5
			wire.basis=Basis(Quaternion(Vector3.UP,(pair[1]-pair[0]).normalized()))
			pit.add_child(wire)

func broken_stone() -> ArrayMesh:
	var tool:=SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_smooth_group(-1)
	var edge:=PackedVector3Array()
	for i in 7:
		var a:=i*TAU/7.
		edge.append(Vector3(cos(a)*.72,rng.randf_range(-.15,.18),sin(a)*.58)*rng.randf_range(.73,1.23))
	for end in [-1.,1.]:
		var tip:=Vector3(rng.randf_range(-.25,.26),end*.46,rng.randf_range(-.26,.19))
		for i in 7:
			var left:=edge[i]
			var right:=edge[(i+1)%7]
			var shade:=rng.randf_range(.43,1.08)
			for p in ([tip,left,right] if end>0. else [tip,right,left]):
				tool.set_color(Color(shade,shade*.93,shade*.83))
				tool.set_uv(Vector2(p.x,p.z)*.36)
				tool.add_vertex(p)
	tool.generate_normals()
	tool.generate_tangents()
	return tool.commit()

func keep_fragment(body:RigidBody3D):
	if debris.size()>=MAX_DEBRIS:
		var old:=debris.pop_front() as RigidBody3D
		old.queue_free()
	body.collision_layer=0
	body.continuous_cd=true
	add_child(body)
	debris.append(body)

func shatter(center:Vector3,axis:Vector3,radius:float,previous:float,bounds:Rect2,skin:float,coarse:=false,carry:=Vector3.ZERO):
	var orientation:=Basis(Vector3.UP.cross(axis).normalized(),Vector3.UP,axis)
	for polygon in GlassBreak.fragments(center,bounds,previous,radius,coarse):
		var body:=GlassBreak.piece(polygon,glass)
		if not body: continue
		var offset:=orientation*body.position
		body.physics_material_override=glass_contact
		body.collision_mask=1
		body.angular_damp=.81
		keep_fragment(body)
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
		var body:=RigidBody3D.new()
		body.collision_mask=16 if kind==FLOOR else 1
		var collider:=CollisionShape3D.new()
		body.add_child(collider)
		var visual:=MeshInstance3D.new()
		var size:=rng.randf_range(.039,.21)*clampf(radius,.64,1.25)
		visual.mesh=chips[i%chips.size()]
		visual.scale=Vector3(size*1.46,size,size*.87)
		var box:=BoxShape3D.new()
		box.size=visual.scale*Vector3(.94,.79,.83)
		collider.shape=box
		body.mass=box.size.x*box.size.y*box.size.z*1560.
		visual.material_override=gravel if kind==FLOOR else stone
		body.add_child(visual)
		body.rotation=Vector3(rng.randf(),rng.randf(),rng.randf())*TAU
		keep_fragment(body)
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
			debris[i].queue_free()
			debris.remove_at(i)
