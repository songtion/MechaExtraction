extends RefCounted

# The stock GodotSharp assembly can hold a RefCounted, but has no
# generated wrapper for fork classes. Keep those references on this side.
var native:RefCounted

func _init(type:StringName):
	native=ClassDB.instantiate(type)

func configure(offset:Vector3,field:float,mask:int):
	native.configure(offset,field,mask)

func rest(camera:Camera3D,at:Vector3,view:Basis) -> Vector3:
	return native.rest(camera,at,view)

func follow(camera:Camera3D,at:Vector3,velocity:Vector3,view:Basis,dt:float,rush:float,mode:int):
	native.follow(camera,at,velocity,view,dt,rush,mode)

func sample(camera:Camera3D,dt:float,aim:bool,mask:int):
	native.sample(camera,dt,aim,mask)

func update(camera:Camera3D,subject:Vector3,dt:float,aim:bool,framed:bool,height:float):
	native.update(camera,subject,dt,aim,framed,height)
