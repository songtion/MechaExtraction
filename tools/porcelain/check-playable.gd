extends SceneTree

func _toon(mat: Material, kind: String) -> bool:
	return mat is ShaderMaterial and mat.shader.resource_path == "res://scripts/porcelain/" + kind + ".gdshader" and mat.next_pass is ShaderMaterial and mat.next_pass.shader.resource_path.ends_with("/outline.gdshader")

# Exercise the actual hub, including rebuilds on pilot changes. Use only the bot save.
func _initialize():
	_check.call_deferred()

func _check():
	if not "--bot" in OS.get_cmdline_user_args():
		push_error("Run with -- --bot to isolate the game save.")
		quit(1)
		return
	var main := (load("res://Main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	var hub := main.get_node("Hub")
	var seen := []
	for i in range(3):
		hub.NextPilot()
		await process_frame
		await process_frame
		if not root.gui_disable_input or root.gui_get_focus_owner() or Input.mouse_mode != Input.MOUSE_MODE_VISIBLE:
			push_error("Bot test received input focus or changed the mouse mode.")
			quit(1)
			return
		var pilot := hub.find_child("Porcelain_*", true, false)
		if not pilot or pilot.name in seen or not pilot.find_child("Face_Jaw_Neck", true, false):
			push_error("Missing or repeated pilot. Install lumi, vega and akane.")
			quit(1)
			return
		seen.append(pilot.name)
		var rig := pilot.get_node("../../../..")
		var counts := {"face":0, "hair":0, "body":0, "equipment":0}
		for mesh in rig.find_children("*", "MeshInstance3D", true, false):
			if not mesh.mesh:
				continue
			for surface in mesh.mesh.get_surface_count():
				var original: Material = mesh.mesh.surface_get_material(surface)
				var mat: Material = mesh.get_active_material(surface)
				var kind := ""
				if mesh.name == "Display" or mesh.name == "Mantle":
					kind = "equipment"
				elif original and original.resource_name in ["Skin","Face","Ear"]:
					kind = "face"
				elif original and original.resource_name == "HairColor":
					kind = "hair"
				elif original and original.resource_name == "Porcelain":
					kind = "body"
				if kind.is_empty():
					continue
				if not _toon(mat,"body" if kind == "equipment" else kind):
					push_error("Missing toon pass at " + str(mesh.get_path()))
					quit(1)
					return
				if kind == "hair" and not mat.get_shader_parameter("drawing") is Texture2D:
					push_error("Missing hair ink")
					quit(1)
					return
				counts[kind] += 1
		if counts.values().has(0):
			push_error("Missing toon group " + str(counts))
			quit(1)
			return
		for slot in range(12):
			if not rig.find_child("Slot" + str(slot), true, false):
				push_error("Missing equipment slot " + str(slot))
				quit(1)
				return
		for path in ["Upper/Slot1", "Upper/Slot4", "Upper/ArmR/Slot2", "Upper/ArmL/Slot2",
				"Upper/ArmR/E/Slot2", "Upper/ArmL/E/Slot2", "Slot3/LegR", "Slot3/LegL"]:
			var painted := false
			for mesh in rig.get_node(path).get_children():
				if mesh is MeshInstance3D and _toon(mesh.get_active_material(0), "body"):
					painted = true
			if not painted:
				push_error("Missing PORCELAIN mesh or vertex colors at " + path)
				quit(1)
				return
		print("PORCELAIN ", pilot.name, " equipped, 12 slots, toon surfaces ", counts)
	quit(0)
