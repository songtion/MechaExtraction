@tool
extends RefCounted

func run(plugin: EditorPlugin):
	var tree := plugin.get_tree()
	for i in range(20):
		await tree.process_frame
	EditorInterface.set_main_screen_editor("PORCELAIN")
	await tree.process_frame
	var end := Time.get_ticks_msec() + 90000
	while not plugin.action.is_empty() and Time.get_ticks_msec() < end:
		await tree.process_frame
	if not plugin.screen.visible or plugin.items.is_empty() or plugin.grid.get_child_count() != plugin.items.size():
		push_error("Catalog failed: " + plugin.notice.text)
		tree.quit(1)
		return
	for panel in plugin.grid.get_children():
		if not panel.get_child(0).get_child(0).texture:
			push_error("Portrait missing")
			tree.quit(1)
			return
	for id in plugin.checks:
		plugin.checks[id].button_pressed = true
		if plugin._selected().size() == 2:
			break
	if plugin._selected().size() != mini(plugin.checks.size(), 2):
		push_error("Selection mismatch")
		tree.quit(1)
		return
	print("PORCELAIN portraits=", plugin.items.size(), " selected=", plugin._selected())
	plugin.local.pressed.emit()
	if plugin.grid.get_child_count() == 0:
		push_error("Install at least one character first")
		tree.quit(1)
		return
	var body = plugin.grid.get_child(0).get_child(0)
	body.get_child(3).pressed.emit()
	for i in range(20):
		await tree.process_frame
	var scene := EditorInterface.get_edited_scene_root()
	if not scene or scene.find_children("*", "MeshInstance3D", true, false).is_empty():
		push_error("3D scene did not open: " + plugin.notice.text)
		tree.quit(1)
		return
	print("PORCELAIN editor opened ", scene.name)
	EditorInterface.close_scene()
	EditorInterface.set_main_screen_editor("3D")
	for i in range(20):
		await tree.process_frame
	tree.quit(0)
