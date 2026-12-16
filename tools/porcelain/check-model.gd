extends SceneTree

func _initialize():
	_run.call_deferred()

func _run():
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		push_error("Specify a Library ID and optionally a Custom ID.")
		quit(1)
		return
	var loader := load("res://scripts/PorcelainCharacter.cs")
	for i in range(args.size()):
		var actor = loader.new()
		actor.CharacterId = args[i]
		actor.UseCustom = i > 0
		root.add_child(actor)
		await process_frame
		var meshes: Array = actor.find_children("*", "MeshInstance3D", true, false)
		var rigs: Array = actor.find_children("*", "Skeleton3D", true, false)
		var folder := "Library" if i == 0 else "Custom"
		var path := "res://Porcelain/" + folder + "/" + args[i] + "/"
		var portrait := actor.Portrait as Texture2D
		if meshes.is_empty() or not portrait or actor.get_child_count() != 1 or not actor.get_child(0).scene_file_path.begins_with(path):
			push_error("Model load failed: " + path)
			quit(1)
			return
		print("PORCELAIN ", path, " meshes=", meshes.size(), " rigs=", rigs.size(), " portrait=", portrait.get_size())
		actor.queue_free()
		await process_frame
	quit(0)
