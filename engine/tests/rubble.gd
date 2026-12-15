extends SceneTree
# Independent separating-axis check of the prisms after simulation.
# This does not depend on a physics server reporting its own contacts.
const Probe=preload("res://rubble_measure.gd")

class Stage extends Node3D:
	var destruction
	var plume_grid
	func play(_event,_point,_axis,_power,_color,_density): pass

func _initialize():
	call_deferred("run")

func run():
	var raid:=Node3D.new()
	root.add_child(raid)
	var stage:=Stage.new()
	raid.add_child(stage)
	stage.destruction=preload("res://scripts/afterrain/fx/destruction.gd").new()
	stage.add_child(stage.destruction)
	stage.destruction.setup(raid,false)
	var system=preload("res://scripts/afterrain/fx/structures.gd").new()
	stage.add_child(system)
	var floor_body:=StaticBody3D.new()
	raid.add_child(floor_body)
	var floor_shape:=CollisionShape3D.new()
	floor_shape.shape=BoxShape3D.new()
	floor_shape.shape.size=Vector3(60.,.8,60.)
	floor_shape.position.y=-.4
	floor_body.add_child(floor_shape)
	system.build(PackedVector3Array([Vector3(18.,0.,0.)]))
	var bases:=Basis(Vector3.RIGHT,Vector3.FORWARD,Vector3.UP)
	for i in 8:
		var pose:=Transform3D(bases,Vector3(.08*sin(i),1.+i*.71,.1*cos(i)))
		system.sections.fracture(-1,-1,pose,Vector3(4.2,3.6,.32),i,Vector3.DOWN,Vector3.ZERO,system.wall,Color.WHITE,[],[])
	for frame in 540:
		await physics_frame
	var result:=Probe.new().measure(system.released)
	var passed:bool=result.count==31 and result.through==0 and result.stacked>=8 and result.contacts>=16 and result.deep_pairs==0 and result.sleeping>=18
	var block:Dictionary=system.blocks[0]
	# The earlier stack can still report a ground contact while the target
	# is being solved. Wait for this tower, keeping the same 80-tick timeout.
	system.world.last_change={}
	system.world.submit(block.base+Vector3(2.7,3.75,5.38),Vector3.BACK,1.56,0,false,true)
	for tick in 80:
		# Fixed-FPS headless frames can all run in a single OS timeslice.
		# Yield CPU time to the native solver without advancing simulation time.
		if not system.world.native.call("idle"): OS.delay_msec(2)
		await physics_frame
		if system.world.last_change.get("tower",-1)==0: break
	var change:Dictionary=system.world.last_change
	var lower:Color=block.losses[0]
	var hit:Color=block.losses[4]
	var above:Color=block.losses[8]
	var neighbor:Color=block.losses[7]
	var clear:=hit.r>.5 and hit.g>.5 and hit.b<.5 and lower.r>.5 and lower.g<.5
	var kept:=above.r<.5 and above.g<.5 and neighbor.r<.5 and neighbor.g<.5
	print("OFFICE_BAY wall_decks=",clear," retained=",kept," failed=",block.failed," change=",change.get("bay",false))
	passed=passed and change.get("bay",false) and not block.failed and clear and kept
	for frame in 420: await physics_frame
	var actual:=[]
	for body in system.released:
		if body.owner_id==0 and body.get_child(0).shape is ConvexPolygonShape3D:
			actual.append(body)
	var fallen:=Probe.new().measure(actual)
	passed=passed and fallen.count>=6 and fallen.through==0 and fallen.deep_pairs==0 and fallen.stacked>=2 and fallen.max_height<3.47
	raid.free()
	quit(0 if passed else 1)
