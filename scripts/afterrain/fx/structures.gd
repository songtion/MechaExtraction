extends Node3D
# Static map boxes enter the native index once. Live rigid assemblies
# are created only for the part of the district that is failing.
const STEP=3.47
const HALF=5.38
const MAX_BODIES=144
const MAX_DUST=9
const SLAB=STEP-.175
const UNDERSIDE=STEP-.53
const COLUMN_LENGTH=1.29
var blocks:Array[Dictionary]=[]
var released:Array[RigidBody3D]=[]
var fx
var world:=preload("res://scripts/afterrain/fx/building_scene.gd").new()
var wall:ShaderMaterial
var mesh_cache:Dictionary={}
var slab_hulls:Dictionary={}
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

var fracture_mesh:=false

# Connected storeys travel as one compound load. Only the leading slab
# can release the next storey. Collision callbacks enqueue tree mutations.
class FallingPanel extends RigidBody3D:
	var owner_id:int
	var receiver:Node
	var incoming:=Vector3.ZERO
	var spin:=Vector3.ZERO
	var level:=-1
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
			if target<0 and other is StaticBody3D and closing>2. and absf(n.y)<.75 and not visited.has(other.get_instance_id()):
				visited[other.get_instance_id()]=true
				receiver.call_deferred("map_contact",p,n,closing,mass)
			# Side contact with another standing building may precede landing.
			if target>=0 and target!=owner_id and not visited.has(target) and closing>.74:
				visited[target]=true
				receiver.call_deferred("transfer",owner_id,p,closing,mass,target)
			elif other is StaticBody3D and target<0 and not spent and closing>1.25:
				spent=true
				receiver.call_deferred("transfer",owner_id,p,closing,mass,-1)
			if level>=0 and not crushing and n.dot(up)>.38 and arm.dot(up)<0. and closing>strongest:
				strongest=closing
				contact=p
		if strongest>=0.:
			crushing=true
			receiver.call_deferred("crush",self,contact,strongest,incoming,spin)
		incoming=state.linear_velocity
		spin=state.angular_velocity

func _exit_tree():
	world.native=null
	for b in blocks: b.bearing=null

func build(sites:PackedVector3Array):
	fx=get_parent()
	concrete.friction=.84
	concrete.bounce=.018
	wall=ShaderMaterial.new()
	wall.shader=preload("res://scripts/afterrain/fx/structure.gdshader")
	wall.set_shader_parameter("stucco",preload("res://scripts/afterrain/wall.png"))
	wall.set_shader_parameter("relief",preload("res://scripts/afterrain/wall_normal.png"))
	wall.set_shader_parameter("mill",preload("res://scripts/afterrain/mill_detail.png"))
	fx.destruction.receivers.append(wall)
	for at in sites:
		# Each annex has its own supports. A shared lot alone does not
		# trigger it. It must receive a hit or transferred contact energy.
		stand(at+Vector3(-3.,0.,0.),1.,8)
		stand(at+Vector3(6.72,0.,.55),.58,2)
	world.setup(self)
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
	for i in levels:
		var batch:=MultiMesh.new()
		batch.transform_format=MultiMesh.TRANSFORM_3D
		batch.mesh=module_mesh(0)
		batch.instance_count=4
		for corner in 4:
			var orientation:=Basis(Vector3.UP,corner*PI*.5)
			batch.set_instance_transform(corner,Transform3D(orientation.scaled(Vector3(width,rise/STEP,depth)),(orientation*Vector3(HALF*.5,0.,HALF*.5))*Vector3(width,1.,depth)))
		var node:=MultiMeshInstance3D.new()
		node.multimesh=batch
		node.position.y=i*rise
		node.visibility_range_end=370.
		body.add_child(node)
		floors.append(node)
	blocks.append({"base":base,"width":width,"depth":depth,"rise":rise,"levels":levels,"bearing":ClassDB.instantiate(&"AfterRainBuildings"),"body":body,"floors":floors,
		"supports":PackedFloat32Array([1.,1.,1.,1.]),"failed":false,"next":0,
		"lean":Vector3.ZERO,"core":null,"first_drop":0.,"opening_speed":0.})

# Bake a single shared corner, including slab edges, spandrels, inset glazing,
# mullions and the shadow line of a recessed service band.
func module_mesh(kind:int,variant:=0) -> ArrayMesh:
	var key:=Vector2i(kind,variant)
	if mesh_cache.has(key): return mesh_cache[key]
	var st:=SurfaceTool.new()
	fracture_mesh=kind!=0
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	st.set_material(wall)
	var h:=HALF*.5
	if kind==1:
		ruptured_slab(st,variant)
	if kind in [0,3]:
		part(st,Vector3(0.,STEP-.175,0.),Vector3(HALF-.012,.342,HALF-.012),0)
		for i in 5:
			part(st,Vector3(i*1.14-2.31,STEP-.408,0.),Vector3(.144,.166,HALF-.026),1)
		for x in [-2.37,2.37]:
			for z in [-2.37,2.37]:
				var length_y:=3.12 if kind==0 else .46+.18*sin(x+z)
				part(st,Vector3(x,3.12-length_y*.5,z),Vector3(.44,length_y,.44),0)
		if kind==3:
			for i in 2:
				part(st,Vector3(0.,2.95,h-.126),Vector3(HALF-.04,.33,.24),0,Basis(Vector3.UP,i*PI*.5))
	if kind in [0,2]:
		for side in (2 if kind==0 else 1):
			var turn:=Basis(Vector3.UP,PI*.5*side)
			var shift:=Vector3.ZERO if kind==0 else Vector3(0.,-.61,-h+.13)
			part(st,Vector3(0.,.58,h-.19)+shift,Vector3(HALF-.02,1.14,.29),0,turn)
			part(st,Vector3(0.,1.16,h-.13)+shift,Vector3(HALF-.02,.12,.43),0,turn)
			part(st,Vector3(0.,.18,h-.022)+shift,Vector3(HALF-.02,.09,.075),1,turn)
			if kind==2:
				# Folded frames stay attached to one edge of the parapet.
				for j in 6:
					if (j+variant)%3==0: continue
					var start:=Vector3(-2.36+j*.786,.53,-.1)
					var knee:=start+Vector3.UP*(.16+.1*absf(sin(variant+j)))
					tie(st,start,knee)
					tie(st,knee,knee+Vector3(.21*cos(j),.12+.31*absf(sin(j)),.24*sin(variant+j)))
				continue
			part(st,Vector3(0.,2.95,h-.126),Vector3(HALF-.04,.33,.24),0,turn)
			part(st,Vector3(0.,2.01,h-.38),Vector3(HALF-.43,1.61,.046),2,turn)
			for j in 7:
				part(st,Vector3(-2.36+j*.786,2.,h-.248),Vector3(.069,1.59,.22),1,turn)
			part(st,Vector3(0.,2.43,h-.305),Vector3(4.76,.063,.114),1,turn)
			part(st,Vector3(-2.34,1.66,h+.027),Vector3(.14,3.32,.177),1,turn)
	if kind==4:
		part(st,Vector3.ZERO,Vector3(.43,COLUMN_LENGTH,.43),0)
		for x in [-.14,.14]:
			for z in [-.14,.14]:
				var root:=Vector3(x,COLUMN_LENGTH*.5,z)
				tie(st,root,root+Vector3(.08*sin(variant+z),.17+.13*cos(variant+x),.12*sin(x)))
	st.index()
	var mesh:=st.commit()
	mesh_cache[key]=mesh
	return mesh

# Generate the top, bottom and broken edge from the same perimeter so
# the side faces still meet the slab when it is tumbling in close-up.
func ruptured_slab(st:SurfaceTool,variant:int):
	var rng:=RandomNumberGenerator.new()
	rng.seed=937+variant*811
	var center:=Vector3.UP*(STEP-.175)
	var half_width:=HALF*.5
	var high:=PackedVector3Array()
	var low:=PackedVector3Array()
	var cut:=Vector3.FORWARD.rotated(Vector3.UP,PI*.5*(variant%4)+.74)
	var depth:=rng.randf_range(1.32,2.48)
	for i in 56:
		var angle:=TAU*i/56.
		var d:=Vector3(cos(angle),0.,sin(angle))
		var outer:=half_width/maxf(absf(d.x),absf(d.z))
		var reach:=minf(outer,depth/maxf(.01,d.dot(cut)))
		var edge:=center+d*(reach-rng.randf_range(.04,.34))
		high.append(edge+Vector3.UP*rng.randf_range(.074,.171))
		low.append(edge-d*rng.randf_range(-.04,.16)-Vector3.UP*rng.randf_range(.102,.169))
	var hull:=PackedVector3Array()
	for i in range(0,high.size(),3):
		hull.append(high[i]-center)
		hull.append(low[i]-center)
	slab_hulls[variant]=hull
	for i in high.size():
		var j:=(i+1)%high.size()
		facet(st,center+Vector3.UP*.17,high[i],high[j])
		facet(st,center-Vector3.UP*.17,low[j],low[i])
		facet(st,high[i],low[i],low[j])
		facet(st,high[i],low[j],high[j])
		if i%3==0:
			var a:Vector3=(high[i]+low[i])*.5
			var dir:Vector3=(a-center).normalized()
			var elbow:=a+dir*rng.randf_range(.07,.24)
			var end:=elbow+dir*rng.randf_range(.11,.37)+Vector3.UP*rng.randf_range(-.29,.16)
			tie(st,a-dir*.18,elbow)
			tie(st,elbow,end)
	for i in 5:
		var x:=i*1.14-2.31
		var length_z:=rng.randf_range(1.17,3.87)
		var mid:=Vector3(x,STEP-.39,-cut.z*.43)
		if (mid+Vector3.BACK*length_z*.5*signf(cut.z)).dot(cut)>depth: continue
		part(st,mid,Vector3(.14,.16,length_z),1)

func facet(st:SurfaceTool,a:Vector3,b:Vector3,c:Vector3):
	var normal:=(c-a).cross(b-a).normalized()
	for v in [a,b,c]:
		st.set_normal(normal)
		st.set_uv(Vector2(v.x,v.z)/HALF+Vector2.ONE*.5)
		st.set_uv2(Vector2(0.,1.))
		st.add_vertex(v)

func tie(st:SurfaceTool,a:Vector3,b:Vector3):
	var basis:=Basis(Quaternion(Vector3.UP,(b-a).normalized()))
	part(st,basis.transposed()*((a+b)*.5),Vector3(.027,a.distance_to(b),.027),1,basis)

func part(st:SurfaceTool,center:Vector3,size:Vector3,kind:int,turn:=Basis.IDENTITY):
	var corners:=[Vector2(-1.,-1.),Vector2(-1.,1.),Vector2(1.,1.),Vector2(1.,-1.)]
	for axis in [Vector3.RIGHT,Vector3.UP,Vector3.BACK,Vector3.LEFT,Vector3.DOWN,Vector3.FORWARD]:
		var u:=Vector3.UP.cross(axis) if absf(axis.y)<.9 else Vector3.RIGHT
		var v:Vector3=axis.cross(u)
		for k in [0,1,2,0,2,3]:
			var c:Vector2=corners[k]
			st.set_normal(turn*axis)
			st.set_uv(c*.5+Vector2.ONE*.5)
			st.set_uv2(Vector2(kind,1. if fracture_mesh else 0.))
			st.add_vertex(turn*(center+(axis+u*c.x+v*c.y)*size*.5))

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
		var damage:=power*(.78 if burst else .105)*maxf(0.,1.-dist/3.)
		world.submit(p,face,power,id,false,burst)
		load_supports(id,p,damage,false)
		var storey:=floori(relative.y/STEP)
		var margin:float=minf(minf(height-.01,1.15-height),minf(u,HALF-u)*b.width)
		if margin>.115 and absf(face.y)<.1 and storey<b.levels:
			var section:=hash([id,storey,signf(along),face])
			fx.destruction.strike(p,face,2,power,margin*.74,section,-.045*b.width,b.floors[storey])
		else:
			fx.destruction.shed(p,face,2,.4)
	return touched

func load_supports(id:int,p:Vector3,energy:float,secondary:bool):
	var b:=blocks[id]
	if b.failed: return
	var size:=Vector3(HALF*2.*b.width,b.levels*b.rise,HALF*2.*b.depth)
	var support:Dictionary=b.bearing.call("support",p-b.base,size,energy)
	b.supports=support.strength
	if not support.failed: return
	b.lean=support.lean
	b.failed=true
	if secondary: secondary_failures+=1
	pending.append(id)

func _physics_process(_delta:float):
	dust_budget=MAX_DUST
	world.apply_changes()
	while not pending.is_empty():
		var id:int=pending.pop_front()
		var b:=blocks[id]
		b.body.collision_layer=0
		world.detach_tower(id)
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

func new_body(id:int,pose:Transform3D,weight:float,shape:Shape3D,velocity:Vector3,omega:Vector3) -> FallingPanel:
	var body:=FallingPanel.new()
	body.mass=weight
	body.owner_id=id
	body.receiver=self
	body.physics_material_override=concrete
	body.max_contacts_reported=8
	body.continuous_cd=true
	body.collision_layer=1
	body.collision_mask=1
	body.linear_damp=.11
	body.angular_damp=.49
	var collider:=CollisionShape3D.new()
	collider.shape=shape
	body.add_child(collider)
	add_child(body)
	body.global_transform=pose
	body.incoming=velocity
	body.spin=omega
	body.linear_velocity=velocity
	body.angular_velocity=omega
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
	var box:=BoxShape3D.new()
	box.size=Vector3(extent*2.-.13,height-bottom,depth*2.-.13)
	var center:=base.translated_local(Vector3.UP*((height+bottom)*.5))
	var mass_kg:=levels*extent*depth*4.*.34*2240.
	var core:=new_body(id,center,mass_kg,box,velocity,omega)
	core.level=index
	core.linear_damp=.018
	core.angular_damp=.17
	core.can_sleep=false
	b.core=core
	active_assemblies+=1
	max_assemblies=maxi(max_assemblies,active_assemblies)
	for i in range(index,b.levels):
		var storey:MultiMeshInstance3D=b.floors[i]
		storey.reparent(core,true)
		storey.global_transform=base.translated_local(Vector3.UP*(i-index)*rise)
		if i==index:
			storey.multimesh.mesh=module_mesh(3)
			for scar in storey.get_children(): scar.visible=false

	# Window bands, severed columns and spandrels inherit point velocity.
	# Place them in their actual bays, with no full-height wall collider.
	for corner in 4:
		var rot:=base.basis*Basis(Vector3.UP,corner*PI*.5)
		var cross_span:=extent if corner%2==0 else depth
		var run:=depth if corner%2==0 else extent
		var edge:=base.origin+rot*Vector3(cross_span*.5,.61,run-.154)
		var joint:=base.origin+rot*Vector3(cross_span-.32,COLUMN_LENGTH*.5+.06,.32)
		var v:=velocity+omega.cross(edge-center.origin)
		var column_v:=velocity+omega.cross(joint-center.origin)
		var strain:=clampf(.45+absf(v.y)*.18,.45,1.4)
		var shear:Vector3=rot.z*strain
		var variant:=(index*5+corner*3+id)%9
		fall(id,edge,rot,Vector3(cross_span-.093,1.17,.29),2,v+shear,omega+rot.x*strain,variant)
		fall(id,joint,rot,Vector3(.42,COLUMN_LENGTH,.42),4,column_v+rot.x*strain,omega-rot.z*strain,variant)
		var window:=edge+rot.y*1.34-rot.z*.19
		fx.destruction.shatter(window,rot.z,.49,0.,Rect2(),.0,true,v+shear)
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
	core.queue_free()
	var shock:=clampf(speed*.19,.5,1.67)
	dust(point+Vector3.UP*.24,Vector3.UP,1.52*shock)
	for corner in 4:
		var rot:=base.basis*Basis(Vector3.UP,corner*PI*.5)
		var sx:=extent if corner%2==0 else depth
		var sz:=depth if corner%2==0 else extent
		var center:=base.origin+rot*Vector3(sx*.5,rise*SLAB/STEP,sz*.5)
		var impact_distance:=center.distance_to(point)
		var break_speed:=shock*exp(-.13*impact_distance)
		var roll:=rot.x*(break_speed*.6)-rot.z*(break_speed*.45)
		var v:=incident+spin.cross(center-core.global_position)
		v.y=clampf(v.y*.44,-5.,.0)
		var variant:=(index*5+corner*2+id)%9
		fall(id,center,rot,Vector3(sx,.34,sz),1,v,spin+roll,variant)
		var out:=(rot.x+rot.z).normalized()
		dust(center+out*extent*.59+rot.y*.18,(out+rot.y*.21).normalized(),shock)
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
	if released.size()>=MAX_BODIES:
		var oldest:=released.pop_front() as RigidBody3D
		oldest.queue_free()
	var visual:=MeshInstance3D.new()
	visual.mesh=module_mesh(kind,variant)
	visual.scale=Vector3(dim.x/HALF,1.,dim.z/HALF if kind==1 else 1.) if kind!=4 else Vector3.ONE
	var shape:Shape3D
	if kind==1:
		visual.position.y=-SLAB
		var hull:=ConvexPolygonShape3D.new()
		hull.margin=.008
		var points:PackedVector3Array=slab_hulls[variant].duplicate()
		for i in points.size(): points[i]*=visual.scale
		hull.points=points
		shape=hull
	else:
		var box:=BoxShape3D.new()
		box.size=dim
		shape=box
	var mass_kg:=dim.x*dim.y*dim.z*2240.*(.76 if kind==1 else 1.)
	var body:=new_body(id,Transform3D(rot,p),mass_kg,shape,velocity,spin)
	body.add_child(visual)
	released.append(body)

func dust(at:Vector3,axis:Vector3,power:float):
	if dust_budget<=0: return
	dust_budget-=1
	fx.play(&"collapse",at,axis,power,Color(.51,.46,.38),.82)

func transfer(sender:int,point:Vector3,speed:float,mass_kg:float,direct:int):
	if not is_inside_tree(): return
	contact_events+=1
	var energy:=.5*mass_kg*speed*speed
	if point.y<.68:
		ground_contacts+=1
		if energy>7400. and ground_contacts<=4:
			fx.destruction.strike(Vector3(point.x,0.,point.z),Vector3.UP,4,minf(1.92,energy/80000.))
	dust(point+Vector3.UP*.22,Vector3.UP,minf(1.92,.35+speed*.14))
	# Only the specific body in the contact manifold receives load.
	if direct<0 or direct==sender or blocks[direct].failed: return
	linked_contacts+=1
	structural_energy+=energy
	var transferred:=minf(6.,energy/4800.)+minf(2.,mass_kg*speed/3400.)
	load_supports(direct,point,transferred,true)

func free_plume(address:int,pose:=Transform3D.IDENTITY,parts:=PackedVector3Array()):
	if fx.plume_grid: fx.plume_grid.call("replace",address,pose,parts)

func map_contact(point:Vector3,n:Vector3,speed:float,mass_kg:float):
	if is_inside_tree():
		world.submit(point,n,minf(6.,mass_kg*speed*speed/11500.),-1,true,false)

func collapse_member(change:Dictionary):
	var pose:Transform3D=change.pose
	var size:Vector3=change.size
	if minf(size.x,size.z)>=5. and size.y>=3.2 and pose.basis.y.y>.97:
		var levels:=maxi(1,roundi(size.y/STEP))
		var base:=pose.origin-pose.basis.y*size.y*.5
		stand(base,size.x/(HALF*2.),levels,size.z/(HALF*2.),size.y/levels,pose.basis)
		var i:=blocks.size()-1
		blocks[i].failed=true
		blocks[i].lean=change.lean
		pending.append(i)
		return
	# Thin partitions and roof sections retain their actual local axes.
	var runs:=Vector3i(clampi(ceili(size.x/3.8),1,5),clampi(ceili(size.y/3.4),1,4),clampi(ceili(size.z/3.8),1,5))
	var dim:=size/Vector3(runs)
	for x in runs.x:
		for y in runs.y:
			for z in runs.z:
				var center:=pose*((Vector3(x,y,z)+Vector3.ONE*.5)*dim-size*.5)
				var box:=BoxShape3D.new()
				box.size=dim*.95
				var body:=new_body(-1,Transform3D(pose.basis,center),maxf(1.,dim.x*dim.y*dim.z*1620.),box,Vector3.DOWN*.37,pose.basis.z*.24)
				var mesh:=MeshInstance3D.new()
				mesh.mesh=module_mesh(2,(x+y+z)%9)
				mesh.scale=box.size/Vector3(HALF,1.21,.34)
				body.add_child(mesh)
				if released.size()>=MAX_BODIES:
					var oldest:=released.pop_front() as RigidBody3D
					oldest.queue_free()
				released.append(body)
	dust(change.point,Vector3.UP,1.22)
