extends SceneTree

# Match Viewer.bodyFraming for front views at zero sway. No interactive controls.
func _initialize():
	root.gui_disable_input = true
	root.unfocusable = true
	root.mouse_passthrough = true
	_capture.call_deferred()

func _capture():
	if not "--bot" in OS.get_cmdline_user_args() or DisplayServer.get_name() == "headless":
		quit(1)
		return
	var viewport := SubViewport.new()
	viewport.size = Vector2i(720, 720)
	viewport.gui_disable_input = true
	viewport.own_world_3d = true
	viewport.msaa_3d = Viewport.MSAA_4X
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(viewport)
	var camera := Camera3D.new()
	camera.environment = Environment.new()
	camera.environment.background_mode = Environment.BG_COLOR
	camera.environment.background_color = Color(.947,.953,.973)
	viewport.add_child(camera)
	var loader := load("res://scripts/PorcelainCharacter.cs")
	for id in ["lumi", "vega", "akane"]:
		var actor = loader.new()
		actor.CharacterId = id
		viewport.add_child(actor)
		if not actor.Model:
			quit(1)
			return
		for frame in ["all","bust"]:
			var span := 4160 if frame == "all" else 1640
			var pivot := 1310 if frame == "all" else 248
			camera.set_orthogonal(span*.00042,.01,10.)
			camera.position = Vector3(0,1.0794525+(1000-446-pivot)*.00042,3.)
			for i in 3:
				await RenderingServer.frame_post_draw
			var file := "res://.godot/game-%s-%s.png" % [id,frame]
			var image := viewport.get_texture().get_image()
			if image.get_pixel(360,360).is_equal_approx(image.get_pixel(0,0)) or image.save_png(file) != OK:
				quit(1)
				return
			print("Captured ",file)
		actor.free()
	viewport.queue_free()
	await process_frame
	quit(0)
