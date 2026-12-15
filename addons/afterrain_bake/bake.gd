extends SceneTree

const Baker=preload("res://addons/afterrain_bake/baker.gd")

func _initialize():
	var bytes:=Baker.new().compile_library()
	if bytes.is_empty():
		quit(1)
		return
	var file:=FileAccess.open(Baker.PATH,FileAccess.WRITE)
	if not file or not file.store_buffer(bytes):
		push_error("Could not write "+Baker.PATH)
		quit(1)
		return
	file.close()
	quit(0)
