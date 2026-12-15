extends Node3D
# Bind geometry and reserve rigid slots before play. Contacts only switch
# the state of these bodies and transfer momentum between baked sections.
const STEP=3.47
const HALF=5.38
const MAX_BODIES=320
const RUBBLE=8
const MAX_DUST=9
const SLAB=STEP-.175
const UNDERSIDE=STEP-.53
const COLUMN_LENGTH=1.29
var blocks:Array[Dictionary]=[]
var released:Array[RigidBody3D]=[]
var fx
var world:=preload("res://scripts/afterrain/fx/building_scene.gd").new()
var wall:ShaderMaterial
var sections:=preload("res://scripts/afterrain/fx/falling_sections.gd").new()
var cache
var panels:Array[FallingPanel]=[]
var cores:Array[FallingPanel]=[]
var concrete:=PhysicsMaterial.new()
var linked_contacts:=0
var crushing_contacts:=0
var active_assemblies:=0
var max_assemblies:=0
var structural_energy:=0.
var secondary_failures:=0
var ground_contacts:=0
var contact_events:=0
var dust_budget:=0
var pending:Array[int]=[]


# Connected storeys travel as one compound load. Only the leading slab
# can release the next storey. Collision callbacks enqueue tree mutations.
class FallingPanel extends RigidBody3D:
	var box:=BoxShape3D.new()
	var visual:=MeshInstance3D.new()
	var solid:=MultiMeshInstance3D.new()
	var skins:Array[MeshInstance3D]=[]
	var owner_id:int
	var receiver:Node
	var incoming:=Vector3.ZERO
	var spin:=Vector3.ZERO
	var level:=-1
	var member:=-1
	var section:Dictionary={}
	var crushing:=false
	var spent:=false
	var visited:Dictionary={}

	func _integrate_forces(state:PhysicsDirectBodyState3D):
		var strongest:=-1.
		var contact:=Vector3.ZERO
		var up:=state.transform.basis.y
		for i in state.get_contact_count():
			var other=state.get_contact_collider_object(i)
			if not other is StaticBody3D and not other is FallingPanel: continue
			var p:=state.get_contact_local_position(i)
			var n:=state.get_contact_local_normal(i)
			var arm:=p-state.transform.origin
			var relative:=incoming+spin.cross(arm)-state.get_contact_collider_velocity_at_position(i)
			var closing:=maxf(0.,-relative.dot(n))
			var target:=int(other.get_meta("load_bearing",-1))
			var own_shell:bool=member>=0 and other.get_meta("map_shell",-1)==member
			if not own_shell and target<0 and other is StaticBody3D and closing>2. and absf(n.y)<.75 and not visited.has(other.get_instance_id()):
				visited[other.get_instance_id()]=true
				receiver.call_deferred("map_contact",p,n,closing,mass)
			# Side contact with another standing building may precede landing.
			if target>=0 and target!=owner_id and not visited.has(target) and closing>.74:
				visited[target]=true
				receiver.call_deferred("transfer",owner_id,p,closing,mass,target)
			elif not own_shell and other is StaticBody3D and target<0 and not spent and closing>1.25:
				spent=true
				receiver.call_deferred("transfer",owner_id,p,closing,mass,-1)
			var slab_hit:=level>=0 and n.dot(up)>.38 and arm.dot(up)<0.
			# A falling rooftop fixture must not break the entire building.
			var loaded_face:=arm.dot(up)<0. and (n.dot(up)>.25 or closing>4.2)
			# Relative impact energy per unit of the section's mass. A loose
			# chip striking a massive upper storey cannot split the storey
			# like a fixed support at the same closing speed.
			var section_hit:=not section.is_empty() and loaded_face and closing>1.05
			if section_hit and other is FallingPanel:
				section_hit=closing*closing*other.mass>1.05*1.05*(mass+other.mass)
			if (slab_hit or section_hit) and not crushing and closing>strongest:
				strongest=closing
				contact=p
		if strongest>=0.:
			crushing=true
			if not section.is_empty():
				receiver.sections.call_deferred("split",self,contact,strongest,incoming,spin)
			else:
				receiver.call_deferred("crush",self,contact,strongest,incoming,spin)
		incoming=state.linear_velocity
		spin=state.angular_velocity

func _exit_tree():
	world.native=null
	sections.system=null

func build(sites:PackedVector3Array):
	fx=get_parent()
	cache=fx.destruction.cache
	if cache.modules.is_empty():
		set_physics_process(false)
		return
	concrete.friction=.84
	concrete.bounce=.018
	wall=ShaderMaterial.new()
	wall.shader=preload("res://scripts/afterrain/fx/structure.gdshader")
	wall.set_shader_parameter("stucco",preload("res://scripts/afterrain/wall.png"))
	wall.set_shader_parameter("relief",preload("res://scripts/afterrain/wall_normal.png"))
	wall.set_shader_parameter("mill",preload("res://scripts/afterrain/mill_detail.png"))
	fx.destruction.receivers.append(wall)
	for mesh in cache.modules.values(): mesh.surface_set_material(0,wall)
	for at in sites:
		# Each annex has its own supports. A shared lot alone does not
		# trigger it. It must receive a hit or transferred contact energy.
		stand(at+Vector3(-3.,0.,0.),1.,8)
		stand(at+Vector3(6.72,0.,.55),.58,2)
	world.setup(self)
	sections.setup(self)
	for i in MAX_BODIES: reserve_body(false)
	for i in blocks.size()+12: reserve_body(true)
	print("OFFICE_LOTS ",sites)

func stand(base:Vector3,width:float,levels:int,depth:float=0.,rise:float=STEP,rotation:=Basis.IDENTITY):
	if depth==0.: depth=width
	var id:=blocks.size()
	var body:=StaticBody3D.new()
	body.set_meta("load_bearing",id)
	body.collision_layer=1
	body.collision_mask=0
	add_child(body)
	body.global_transform=Transform3D(rotation,base)
	var box:=BoxShape3D.new()
	box.size=Vector3(HALF*2.*width,levels*rise,HALF*2.*depth)
	var collision:=CollisionShape3D.new()
	collision.shape=box
	collision.position=Vector3.UP*box.size.y*.5
	body.add_child(collision)
	var floors:Array[MultiMeshInstance3D]=[]
	# Keep transforms and losses authoritative on the simulation side.
	# The renderer may be unavailable or one frame behind the physics step.
	var quadrants:Array[Transform3D]=[]
	var losses:=PackedColorArray()
	losses.resize(levels*4)
	losses.fill(Color(0.,0.,0.,0.))
	for corner in 4:
		var orientation:=Basis(Vector3.UP,corner*PI*.5)
		quadrants.append(Transform3D(orientation.scaled(Vector3(width,rise/STEP,depth)),(orientation*Vector3(HALF*.5,0.,HALF*.5))*Vector3(width,1.,depth)))
	for i in levels:
		var batch:=MultiMesh.new()
		batch.transform_format=MultiMesh.TRANSFORM_3D
		batch.use_custom_data=true
		batch.mesh=cache.modules[Vector2i(0,0)]
		batch.instance_count=4
		for corner in 4:
			batch.set_instance_custom_data(corner,losses[i*4+corner])
			batch.set_instance_transform(corner,quadrants[corner])
		var node:=MultiMeshInstance3D.new()
		node.multimesh=batch
		node.position.y=i*rise
		node.visibility_range_end=370.
		body.add_child(node)
		floors.append(node)
	blocks.append({"base":base,"width":width,"depth":depth,"rise":rise,"levels":levels,"missing":{},"body":body,"floors":floors,
		"quadrants":quadrants,"losses":losses,
		"supports":PackedFloat32Array([1.,1.,1.,1.]),"failed":false,"next":0,
		"lean":Vector3.ZERO,"core":null,"first_drop":0.,"opening_speed":0.})

func closest(point:Vector3,b:Dictionary) -> Vector3:
	var r:float=HALF*b.width
	return (point-b.base).clamp(Vector3(-r,0.,-r),Vector3(r,b.levels*STEP,r))+b.base

func is_envelope(point:Vector3) -> bool:
	for b in blocks:
		if not b.failed and point.distance_to(closest(point,b))<.25: return true
	return false

func hit(point:Vector3,n:Vector3,power:float,burst:bool) -> bool:
	var touched:=false
	var nearest:=minf(3.,power*1.22) if burst else .22
	for b in blocks:
		if not b.failed: nearest=minf(nearest,closest(point,b).distance_to(point))
	for id in blocks.size():
		var b:=blocks[id]
		if b.failed: continue
		var p:=closest(point,b)
		var dist:=p.distance_to(point)
		if dist>nearest+.001: continue
		touched=true
		var relative:Vector3=p-b.base
		# Burst effects are emitted with world up, not a surface normal.
		# Project them onto the contact face of this particular block.
		var face:=n
		if burst:
			if relative.y>=b.levels*STEP-.001:
				face=Vector3.UP
			elif absf(relative.x)>absf(relative.z):
				face=Vector3.RIGHT*signf(relative.x)
			else:
				face=Vector3.BACK*signf(relative.z)
		var height:=fposmod(relative.y,STEP)
		var along:float=relative.dot(Vector3.UP.cross(face))/b.width
		var u:=absf(along)
		var across:=fposmod(u-.33,.786)
		if height>1.22 and height<2.785 and u>.296 and u<5.084 and absf(face.y)<.1:
			if absf(height-2.43)<.04 or minf(across,.786-across)<.036:
				continue
			# Recessed glass has no bearing capacity. Do not erode a column
			# through a glazed bay even on successive impacts.
			var region:=hash([id,signf(along),floori(relative.y/STEP),floori((u-.33)/.786),height>2.43])
			var x0:float=(-across if along>0. else across-.786)*b.width
			var bottom:=1.22 if height<2.43 else 2.47
			var top:=2.39 if height<2.43 else 2.785
			var bounds:=Rect2(x0+.036*b.width,bottom-height,.714*b.width,top-bottom)
			fx.destruction.strike(p-face*(.38*b.width),face,1,power,INF,region,.38*b.width,null,bounds)
			continue
		world.submit(p,face,power*maxf(0.,1.-dist/3.),id,false,burst)
		var storey:=floori(relative.y/STEP)
		var margin:float=minf(minf(height-.01,1.15-height),minf(u,HALF-u)*b.width)
		if margin>.115 and absf(face.y)<.1 and storey<b.levels:
			var section:=hash([id,storey,signf(along),face])
			fx.destruction.strike(p,face,2,power,margin*.74,section,-.045*b.width,b.floors[storey])
		else:
			fx.destruction.shed(p,face,2,.4)
	return touched

func _physics_process(_delta:float):
	dust_budget=MAX_DUST
	world.apply_changes()
	while not pending.is_empty():
		var id:int=pending.pop_front()
		var b:=blocks[id]
		b.body.collision_layer=0
		world.detach_tower(id)
		for floor_node in b.floors: floor_node.material_override=world.moving(wall)
		if b.body.has_meta("plume_offset"): free_plume(int(b.body.get_meta("plume_offset")))
		var radius:float=HALF*b.width
		var height:float=b.levels*b.rise
		var gravity:float=ProjectSettings.get_setting("physics/3d/default_gravity",9.8)
		# Initial rotation about the surviving support line. Subsequent
		# motion, including contacts on the sides, is resolved by Godot.
		var torque:Vector3=Vector3.UP.cross(b.lean)*gravity
		var inertia:float=(height*height+radius*radius)/3.+b.lean.length_squared()
		var omega:Vector3=(torque/inertia*.56).limit_length(.24)
		var speed:=omega.cross(Vector3.UP*height*.5)
		b.opening_speed=speed.length()
		release_core(id,0,b.body.global_transform,b.body.global_basis*speed,b.body.global_basis*omega)

func reserve_body(core:bool):
	var body:=FallingPanel.new()
	var collider:=CollisionShape3D.new()
	if not core: body.box.margin=.002
	collider.shape=body.box
	body.add_child(collider)
	body.receiver=self
	body.physics_material_override=concrete
	body.max_contacts_reported=8
	body.continuous_cd=true
	body.add_child(body.visual)
	var batch:=MultiMesh.new()
	batch.transform_format=MultiMesh.TRANSFORM_3D
	batch.use_colors=true
	batch.use_custom_data=true
	batch.mesh=world.cube
	batch.instance_count=4608 if core else 1
	batch.visible_instance_count=0
	body.solid.multimesh=batch
	body.add_child(body.solid)
	add_child(body)
	park(body,core)

func park(body:FallingPanel,core:bool):
	body.hide()
	body.collision_layer=0
	body.collision_mask=0
	body.can_sleep=true
	body.linear_velocity=Vector3.ZERO
	body.angular_velocity=Vector3.ZERO
	body.gravity_scale=0.
	body.sleeping=true
	body.section={}
	body.level=-1
	body.member=-1
	body.crushing=false
	body.spent=false
	body.visited.clear()
	for other in body.get_collision_exceptions():
		if is_instance_valid(other): body.remove_collision_exception_with(other)
	sections.retire_faces(body)
	body.visual.hide()
	body.solid.hide()
	if core: cores.append(body)
	else: panels.append(body)

func activate(id:int,pose:Transform3D,weight:float,dimensions:Vector3,velocity:Vector3,omega:Vector3,core:=false,hull:Shape3D=null) -> FallingPanel:
	if not core and panels.is_empty():
		park(released.pop_front(),false)
	var body:FallingPanel=cores.pop_back() if core else panels.pop_back()
	body.mass=weight
	body.owner_id=id
	var collider:CollisionShape3D=body.get_child(0)
	if not hull: body.box.size=dimensions
	collider.scale=Vector3.ONE
	collider.shape=hull if hull else body.box
	body.gravity_scale=1.
	body.can_sleep=true
	body.linear_damp=.15
	body.angular_damp=.64
	body.global_transform=pose
	body.reset_physics_interpolation()
	body.incoming=velocity
	body.spin=omega
	body.collision_layer=1 if core else 1|RUBBLE
	body.collision_mask=1|RUBBLE
	body.linear_velocity=velocity
	body.angular_velocity=omega
	body.sleeping=false
	body.show()
	if not core: released.append(body)
	return body

# Each intact upper section has a single center of mass and inertia.
# The ground-facing storey has lost its columns, but the slab above it
# stays attached until its underside makes actual contact.
func release_core(id:int,index:int,base:Transform3D,velocity:Vector3,omega:Vector3):
	var b:=blocks[id]
	var levels:int=b.levels-index
	var extent:float=HALF*b.width
	var depth:float=HALF*b.depth
	var rise:float=b.rise
	var bottom:=rise*UNDERSIDE/STEP
	var height:=levels*rise
	var dim:=Vector3(extent*2.-.13,height-bottom,depth*2.-.13)
	var center:=base.translated_local(Vector3.UP*((height+bottom)*.5))
	var mass_kg:=levels*extent*depth*4.*.34*2240.
	var core:=activate(id,center,mass_kg,dim,velocity,omega,true)
	core.level=index
	core.linear_damp=.018
	core.angular_damp=.17
	core.can_sleep=false
	b.core=core
	active_assemblies+=1
	max_assemblies=maxi(max_assemblies,active_assemblies)
	for i in range(index,b.levels):
		var storey:MultiMeshInstance3D=b.floors[i]
		if storey.get_parent()!=core: storey.reparent(core,true)
		storey.global_transform=base.translated_local(Vector3.UP*(i-index)*rise)
		if i==index:
			storey.multimesh.mesh=cache.modules[Vector2i(3,0)]
			for scar in storey.get_children(): scar.visible=false

	# Window bands, severed columns and spandrels inherit point velocity.
	# Place them in their actual bays, with no full-height wall collider.
	for corner in 4:
		if b.missing.has(corner) and index>=b.missing[corner]: continue
		var rot:=base.basis*Basis(Vector3.UP,corner*PI*.5)
		var cross_span:=extent if corner%2==0 else depth
		var run:=depth if corner%2==0 else extent
		var edge:=base.origin+rot*Vector3(cross_span*.5,.61,run-.154)
		var joint:=base.origin+rot*Vector3(cross_span-.32,COLUMN_LENGTH*.5+.06,.32)
		var v:=velocity+omega.cross(edge-center.origin)
		var column_v:=velocity+omega.cross(joint-center.origin)
		var strain:=clampf(.45+absf(v.y)*.18,.45,1.4)
		var shear:Vector3=rot.z*strain
		var variant:=int(cache.variant_for(id,index,corner,false))
		var lost:Color=b.losses[index*4+corner]
		if lost.g<.5:
			fall(id,edge,rot,Vector3(cross_span-.093,1.17,.29),2,v+shear,omega+rot.x*strain,variant)
			var window:=edge+rot.y*1.34-rot.z*.19
			fx.destruction.shatter(window,rot.z,.49,0.,Rect2(),.0,true,v+shear)
		fall(id,joint,rot,Vector3(.42,COLUMN_LENGTH,.42),4,column_v+rot.x*strain,omega-rot.z*strain,variant)
		dust(edge+rot.z*.21,(rot.z+rot.y*.26).normalized(),.88*strain)

func crush(core:FallingPanel,point:Vector3,speed:float,incident:Vector3,spin:Vector3):
	if not is_instance_valid(core) or not is_inside_tree(): return
	var id:=core.owner_id
	var b:=blocks[id]
	if b.core!=core: return
	var index:=core.level
	var floor_node:MultiMeshInstance3D=b.floors[index]
	var base:=floor_node.global_transform
	var depth:float=HALF*b.depth
	var rise:float=b.rise
	var extent:float=HALF*b.width
	if index==0: b.first_drop=b.base.y-base.origin.y
	crushing_contacts+=1
	b.next=index+1
	active_assemblies-=1
	b.core=null
	core.collision_layer=0
	core.collision_mask=0
	floor_node.reparent(b.body,true)
	floor_node.hide()
	var shock:=clampf(speed*.19,.5,1.67)
	dust(point+Vector3.UP*.24,Vector3.UP,1.52*shock)
	for corner in 4:
		if b.missing.has(corner) and index>=b.missing[corner]: continue
		var rot:=base.basis*Basis(Vector3.UP,corner*PI*.5)
		if b.losses[index*4+corner].r>.5: continue
		var sx:=extent if corner%2==0 else depth
		var sz:=depth if corner%2==0 else extent
		var center:=base.origin+rot*Vector3(sx*.5,rise*SLAB/STEP,sz*.5)
		var impact_distance:=center.distance_to(point)
		var break_speed:=shock*exp(-.13*impact_distance)
		var roll:=rot.x*(break_speed*.6)-rot.z*(break_speed*.45)
		var v:=incident+spin.cross(center-core.global_position)
		v.y=clampf(v.y*.44,-5.,.0)
		var variant:=int(cache.variant_for(id,index,corner,true))
		var deck:=Transform3D(rot*Basis(Vector3.RIGHT,Vector3.FORWARD,Vector3.UP),center)
		sections.fracture(-1,id,deck,Vector3(sx,sz,.34),variant,v,spin+roll,wall,Color.WHITE,[],[])
		var out:=(rot.x+rot.z).normalized()
		dust(center+out*extent*.59+rot.y*.18,(out+rot.y*.21).normalized(),shock)
	park(core,true)
	if b.next<b.levels:
		# Inelastic loss at the crushed floor. Carry the remaining
		# momentum into the next section about its new center of mass.
		var next_base:=base.translated_local(Vector3.UP*rise)
		var v:=incident+spin.cross(base.basis.y*rise*.5)
		v.y=clampf(v.y*.52,-7.5,0.)
		v.x*=.78
		v.z*=.78
		release_core(id,b.next,next_base,v,spin*.56)

func fall(id:int,p:Vector3,rot:Basis,dim:Vector3,kind:int,velocity:Vector3,spin:Vector3,variant:int):
	var mass_kg:=dim.x*dim.y*dim.z*2240.*.87
	var body:=activate(id,Transform3D(rot,p),mass_kg,dim,velocity,spin)
	var visual:=body.visual
	visual.mesh=cache.modules[Vector2i(kind,variant)]
	visual.material_override=world.moving(wall)
	visual.transform=Transform3D.IDENTITY
	if kind==2: visual.scale=Vector3(dim.x/HALF,1.,1.)
	visual.show()

func dust(at:Vector3,axis:Vector3,power:float):
	if dust_budget<=0: return
	dust_budget-=1
	fx.play(&"collapse",at,axis,power,Color(.51,.46,.38),.82)

func transfer(sender:int,point:Vector3,speed:float,mass_kg:float,direct:int):
	if not is_inside_tree(): return
	contact_events+=1
	var response:Vector3=ClassDB.class_call_static(&"AfterRainCollapse",&"transfer",speed,mass_kg)
	var energy:=response.x
	if point.y<.68:
		ground_contacts+=1
		if energy>7400. and ground_contacts<=4:
			fx.destruction.strike(Vector3(point.x,0.,point.z),Vector3.UP,4,minf(1.92,energy/80000.))
	dust(point+Vector3.UP*.22,Vector3.UP,minf(1.92,.35+speed*.14))
	# Only the specific body in the contact manifold receives load.
	if direct<0 or direct==sender or blocks[direct].failed: return
	linked_contacts+=1
	structural_energy+=energy
	world.submit(point,Vector3.UP,response.y,direct,true,false)

func free_plume(address:int,pose:=Transform3D.IDENTITY,parts:=PackedVector3Array()):
	if fx.plume_grid: fx.plume_grid.call("replace",address,pose,parts)

func map_contact(point:Vector3,n:Vector3,speed:float,mass_kg:float):
	if is_inside_tree():
		# Only part of the normal impact energy can be transferred to
		# another frame. Lightweight cladding should chip it locally.
		var response:Vector3=ClassDB.class_call_static(&"AfterRainCollapse",&"transfer",speed,mass_kg)
		world.submit(point,n,response.z,-1,true,false)

func collapse_member(change:Dictionary):
	if change.tower>=0 and change.gone:
		var b:=blocks[change.tower]
		b.failed=true
		b.lean=change.lean
		if change.indirect: secondary_failures+=1
		pending.append(change.tower)
	else:
		sections.release(change)
