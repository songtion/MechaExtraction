extends RefCounted
# One shared solid mesh and one pool of facade quads for every structure.
# The original office quadrants are bound when the site is loaded.
var system:Node3D
var splits:=0
var facade_pieces:=0
var source_pieces:=0
var latest_core:RigidBody3D

var chipped_count:=0
var quad:=QuadMesh.new()
var faces:Array[MeshInstance3D]=[]
var offices:Array=[]
var skipped_panels:=0

func setup(owner:Node3D):
	system=owner
	quad.size=Vector2.ONE
	if system.world.facade:
		for i in 512:
			var face:=MeshInstance3D.new()
			face.mesh=quad
			face.material_override=system.world.moving(system.world.facade)
			system.add_child(face)
			face.hide()
			faces.append(face)
	for block in system.blocks:
		var floor_data:=[]
		var half:=Vector3(system.HALF*block.width,block.rise*block.levels*.5,system.HALF*block.depth)
		var dim:=Vector3(half.x,block.rise,half.z)
		for level in block.levels:
			for corner in 4:
				var original:Transform3D=block.quadrants[corner]
				var center:Vector3=original.origin+Vector3.UP*((level+.5)*block.rise-half.y)
				floor_data.append({"bounds":AABB(center-dim*.5,dim),"volume":dim.x*dim.z*.49,
					"transform":Transform3D(original.basis,Vector3.DOWN*block.rise*.5),"skin":[]})
		offices.append(floor_data)

func office_parts(change:Dictionary) -> Array:
	var b:Dictionary=system.blocks[change.tower]
	var pieces:Array=[]
	for level in range(change.level,b.levels):
		var floor_node:MultiMeshInstance3D=b.floors[level]
		var mm:=floor_node.multimesh
		for corner in 4:
			if change.corner>=0 and corner!=change.corner: continue
			if b.missing.has(corner) and level>=b.missing[corner]: continue
			var part:Dictionary=offices[change.tower][level*4+corner]
			part.lost=b.losses[level*4+corner]
			pieces.append(part)
			# Remove just this existing quadrant. Unaffected instances,
			# including all lower floors, keep their own original transforms.
			mm.set_instance_transform(corner,Transform3D(Basis.from_scale(Vector3.ONE*.0001),Vector3.ZERO))
	if change.corner>=0:
		b.missing[change.corner]=mini(change.level,b.missing.get(change.corner,b.levels))
	else:
		b.levels=change.level
	return pieces

func retire_faces(body:RigidBody3D):
	for face in body.skins:
		face.hide()
		face.reparent(system,false)
		faces.append(face)
	body.skins.clear()

func display(body:RigidBody3D,change:Dictionary,pieces:Array,center:Vector3):
	var office:bool=change.tower>=0
	var batch:MultiMesh=body.solid.multimesh
	batch.mesh=system.cache.modules[Vector2i(0,0)] if office else system.world.cube
	body.solid.material_override=system.world.moving(system.wall if office else change.material)
	var count:=mini(batch.instance_count,pieces.size())
	batch.visible_instance_count=count
	for i in count:
		var piece:Dictionary=pieces[i]
		var bounds:AABB=piece.bounds
		var offset:=bounds.get_center()-center
		var xf:=Transform3D(Basis.from_scale(bounds.size),offset)
		if office: xf=piece.transform.translated(offset)
		batch.set_instance_transform(i,xf)
		batch.set_instance_color(i,Color.WHITE if office else change.tint)
		if office:
			batch.set_instance_custom_data(i,piece.lost)
		elif batch.use_custom_data:
			var rest:Vector3=change.pose*bounds.get_center()
			batch.set_instance_custom_data(i,Color(rest.x,rest.y,rest.z,2.))
		if change.material: source_pieces+=1
		for j in range(0,piece.skin.size(),4):
			if faces.is_empty(): break
			var face:MeshInstance3D=faces.pop_back()
			face.reparent(body,false)
			face.mesh=quad
			face.transform=piece.skin[j].translated(offset)
			face.set_instance_shader_parameter("moving_bay",piece.skin[j+1])
			face.set_instance_shader_parameter("moving_layout",piece.skin[j+2])
			face.set_instance_shader_parameter("moving_code",piece.skin[j+3])
			face.show()
			body.skins.append(face)
			facade_pieces+=1
	body.solid.show()

func release_bay(change:Dictionary):
	var plan:Dictionary=change.motion
	var pose:Transform3D=change.pose
	for i in change.pieces.size():
		var piece:Dictionary=change.pieces[i]
		var v:Vector3=plan.motion[2*i]
		var spin:Vector3=plan.motion[2*i+1]
		if change.tower<0:
			panel(change,piece,pose,v,spin)
			continue
		# The office deck and its two glazed edges share one instance.
		# Carry its missing-component flags through any later collapse.
		var block:Dictionary=system.blocks[change.tower]
		var batch:MultiMesh=block.floors[piece.level].multimesh
		var center:Vector3=piece.bounds.get_center()
		var corner:=(0 if center.z>0. else 1) if center.x>0. else (3 if center.z>0. else 2)
		var lost:Color=block.losses[piece.level*4+corner]
		var original:Dictionary=offices[change.tower][piece.level*4+corner]
		var frame:=pose.translated_local(original.bounds.get_center())
		frame.basis=pose.basis*original.transform.basis.orthonormalized()
		var half:float=block.width*system.HALF
		if piece.wall:
			var side:=int(frame.basis.x.dot(change.normal)>.9)
			lost[side+1]=1.
			frame.basis*=Basis(Vector3.UP,side*PI*.5)
			var edge:=frame.translated_local(Vector3(0.,.61-block.rise*.5,half*.5-.154))
			system.fall(change.tower,edge.origin,edge.basis,Vector3(half-.093,1.17,.29),2,v,spin,system.cache.variant_for(change.tower,piece.level,corner,false))
		else:
			lost.r=1.
			# Fit between the surviving columns. The original deck extends
			# into their footprint, which would trap the falling pieces.
			frame=pose.translated_local(center)
			frame.basis*=Basis(Vector3.RIGHT,Vector3.FORWARD,Vector3.UP)
			var dim:Vector3=piece.bounds.size
			fracture(change.id,change.tower,frame,Vector3(dim.x,dim.z,dim.y),system.cache.variant_for(change.tower,piece.level,corner,true),v,spin,system.wall,Color.WHITE,[],[],true)
		block.losses[piece.level*4+corner]=lost
		batch.set_instance_custom_data(corner,lost)
	system.dust(change.point,Vector3.UP,.95)

func release(change:Dictionary):
	if change.bay:
		release_bay(change)
		return
	var pieces:Array=office_parts(change) if change.tower>=0 else change.pieces
	if pieces.is_empty(): return
	var pose:Transform3D=change.pose
	var plan:Dictionary=change.motion
	if change.tower>=0:
		var gravity:float=ProjectSettings.get_setting("physics/3d/default_gravity",9.8)
		plan=ClassDB.class_call_static(&"AfterRainCollapse",&"release",pieces,pose,change.lean,change.point,gravity)
	if plan.is_empty(): return
	var upper:Array=[]
	for index in plan.upper: upper.append(pieces[index])
	var toes:Array=[]
	var budget:int=system.MAX_BODIES/5
	for i in mini(plan.lower.size(),budget):
		var piece:Dictionary=pieces[plan.lower[i]]
		panel(change,piece,pose,plan.motion[2*i],plan.motion[2*i+1],toes)
	skipped_panels+=maxi(0,plan.lower.size()-budget)
	if not upper.is_empty():
		# Reserve enough assembly slots for every office chain. When the
		# scene is saturated switch directly to the existing panel slots.
		if system.cores.size()<=system.blocks.size():
			for i in mini(upper.size(),budget):
				panel(change,upper[i],pose,plan.velocity,plan.spin)
			skipped_panels+=maxi(0,upper.size()-budget)
			return
		var rest:AABB=plan.core
		var center:=rest.get_center()
		var start:=pose.translated_local(center)
		var core=system.activate(change.tower,start,plan.mass,rest.size*.975,plan.velocity,plan.spin,true)
		core.member=change.id
		core.section={"pieces":upper,"center":center,"source":change}
		core.linear_damp=.02
		core.angular_damp=.1
		if change.level==0 and change.corner>=0 and system.world.shell.has(change.id):
			core.add_collision_exception_with(system.world.shell[change.id])
		display(core,change,upper,center)
		system.active_assemblies+=1
		system.max_assemblies=maxi(system.max_assemblies,system.active_assemblies)
		latest_core=core
	system.dust(change.point,Vector3.UP,1.16)

func panel(change:Dictionary,piece:Dictionary,base:Transform3D,velocity:Vector3,spin:Vector3,toes:Array=[]):
	var bounds:AABB=piece.bounds
	var center:=bounds.get_center()
	if change.tower>=0:
		# Never fill an office quadrant (including its window voids)
		# with solid concrete. Drop the real deck and two sill runs.
		var orientation:Basis=piece.transform.basis.orthonormalized()
		var site:=base.translated_local(center)
		site.basis=base.basis*orientation
		var deck:=site.translated_local(Vector3.UP*(bounds.size.y*.5-.175))
		var index:=int(change.tower+absf(center.y)*3.)
		deck.basis=site.basis*Basis(Vector3.RIGHT,Vector3.FORWARD,Vector3.UP)
		var size:=Vector3(bounds.size.x,.34,bounds.size.z)
		if piece.lost.r<.5:
			fracture(change.id,change.tower,deck,Vector3(size.x,size.z,size.y),index,velocity,spin,system.wall,Color.WHITE,[],toes)
		for i in 2:
			if piece.lost[i+1]>.5: continue
			var wall:=site
			wall.basis=site.basis*Basis(Vector3.UP,i*PI*.5)
			var width:float=size.x if i==0 else size.z
			var depth:float=size.z if i==0 else size.x
			var edge:=wall.translated_local(Vector3(0.,.61-bounds.size.y*.5,depth*.5-.154))
			system.fall(change.tower,edge.origin,edge.basis,Vector3(width-.093,1.17,.29),2,velocity,spin,(index+i)%9)
			toes.append(system.released.back())
			system.fx.destruction.shatter(edge.origin+edge.basis.y*1.34-edge.basis.z*.19,edge.basis.z,.49,0.,Rect2(),0.,true,velocity)
		return
	var frame:=base.translated_local(center)
	# The fractured face lies in local XY. Turn +Z out of the original
	# wall, so both the front polygon and UVs follow its old window grid.
	var thin:=bounds.size.min_axis_index()
	var z:=Vector3.ZERO
	z[thin]=-1. if center[thin]<0. and thin!=1 else 1.
	var y:=Vector3.FORWARD if thin==1 else Vector3.UP
	var axes:=Basis(y.cross(z),y,z)
	frame.basis=base.basis*axes
	var dim:Vector3=(axes.inverse()*bounds.size).abs()
	var skin:Array=[]
	for j in range(0,piece.skin.size(),4):
		if piece.skin[j].basis.z.dot(z)>.99:
			skin=piece.skin.slice(j,j+4)
			break
	fracture(change.id,-1,frame,dim,change.id+piece.slot,velocity,spin,change.material,change.tint,skin,toes,change.bay)

func fracture(member:int,tower:int,frame:Transform3D,dim:Vector3,index:int,velocity:Vector3,spin:Vector3,material:Material,tint:Color,skin:Array,toes:Array,confined:=false):
	var pattern:Array=system.cache.fractures[index%system.cache.fractures.size()]
	var volume:=dim.x*dim.y*dim.z
	var scale_basis:=Basis.from_scale(dim)
	for fragment in pattern:
		var offset:Vector3=dim*fragment.center
		var arm:=frame.basis*offset
		var start:=frame.translated_local(offset)
		# Avoid jamming tightly fitted pieces against the intact jambs.
		# Let contact with the sill and lower debris provide the tumble.
		var spread:=.025 if confined else .56
		var turn:=spin*.24 if confined else spin
		var speed:=velocity+turn.cross(arm)+arm.limit_length(1.5)*spread
		var rotation:=turn+frame.basis.z.cross(arm.limit_length(1.))*(.16 if confined else .81)
		var body=system.activate(tower,start,maxf(.08,volume*2240.*fragment.fraction),dim,speed,rotation,false,fragment.hull)
		body.member=member
		body.get_child(0).scale=dim
		var batch:MultiMesh=body.solid.multimesh
		batch.mesh=fragment.mesh
		batch.visible_instance_count=1
		batch.set_instance_transform(0,Transform3D(scale_basis,Vector3.ZERO))
		batch.set_instance_color(0,tint)
		if batch.use_custom_data:
			var p:=start.origin
			batch.set_instance_custom_data(0,Color(p.x,p.y,p.z,2.))
		body.solid.material_override=system.world.moving(material)
		body.solid.show()
		toes.append(body)
		chipped_count+=1
		if material: source_pieces+=1
		if skin.is_empty() or faces.is_empty(): continue
		var face:MeshInstance3D=faces.pop_back()
		face.reparent(body,false)
		face.mesh=fragment.skin
		face.transform=Transform3D(scale_basis,Vector3.BACK*(dim.z*.5+.002))
		face.set_instance_shader_parameter("moving_bay",skin[1])
		face.set_instance_shader_parameter("moving_layout",skin[2])
		face.set_instance_shader_parameter("moving_code",skin[3])
		face.show()
		body.skins.append(face)
		facade_pieces+=1

func split(core:RigidBody3D,contact:Vector3,speed:float,incident:Vector3,spin:Vector3):
	if not is_instance_valid(system) or not is_instance_valid(core) or not core.is_inside_tree(): return
	var data:Dictionary=core.section
	if data.is_empty(): return
	var base:=core.global_transform.translated_local(-data.center)
	var center:=core.global_position
	system.park(core,true)
	# Keep the closest pieces if an entire district exceeds the pool.
	var pieces:Array=data.pieces
	var budget:int=system.MAX_BODIES/5
	if pieces.size()>budget:
		skipped_panels+=pieces.size()-budget
		var local:=base.affine_inverse()*contact
		pieces.sort_custom(func(a,b): return a.bounds.get_center().distance_squared_to(local)<b.bounds.get_center().distance_squared_to(local))
		pieces.resize(budget)
	var motion:PackedVector3Array=ClassDB.class_call_static(&"AfterRainCollapse",&"split",pieces,base,center,contact,speed,incident,spin)
	for i in pieces.size():
		var piece:Dictionary=pieces[i]
		var shock:=motion[3*i+2].x
		if not piece.skin.is_empty() and shock>.41:
			system.dust(base*piece.bounds.get_center(),Vector3.UP,minf(shock,1.3))
		panel(data.source,piece,base,motion[3*i],motion[3*i+1])
	system.active_assemblies-=1
	splits+=1
	system.dust(contact,Vector3.UP,clampf(speed*.22,.42,1.65))
