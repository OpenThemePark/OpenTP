# Godot .NET --fixed-fps 30 --script res://tools/test_visitor_sprites.gd -- science /absolute/shots
# Close ups of a visitor waiting at a booth: the park view (.TPC) and the camcorder (.FPC).
# Needs a window (use a virtual display).
extends "res://tools/test_camcorder.gd"

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var out: String = args[1]
	var scene: Node = load("res://scenes/main.tscn").instantiate()
	var loader: Node = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(90)
	var visitors: Node = loader.get_node("visitors")
	for i in 6000:
		await process_frame
		var line: String = visitors.Describe()
		if "AtBooth" in line or "Admitted" in line: break
	check(visitors.get_child_count() > 0, "a visitor waits at a booth")
	var body: Sprite3D = visitors.get_child(0)
	var park: Camera3D = root.get_camera_3d()
	park.set("_target", body.global_position)
	park.set("_zoom", 0.5)
	await frames(60)
	await RenderingServer.frame_post_draw
	var above: Texture2D = body.texture
	root.get_texture().get_image().get_region(Rect2i(440, 210, 400, 300)).save_png("%s/%s_park.png" % [out, args[0]])

	var camcorder: Camera3D = root.find_child("CamcorderCamera", true, false)
	var palette: Node = root.find_children("*", "VBoxContainer", true, false).filter(
		func(n): return n.get_script() != null and n.get_script().resource_path.ends_with("IncToolPalette.cs"))[0]
	palette.get_children()[3].emit_signal("pressed")
	await frames(3)
	await click_centre()
	check(root.get_camera_3d() == camcorder, "the camcorder is on")
	camcorder.GroundPosition = body.global_position + Vector3(12, 0, 0)
	camcorder.LookToward(body.global_position)
	await frames(30)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s_camcorder.png" % [out, args[0]])
	check(body.texture != above and body.texture.get_height() > above.get_height(),
		"the camcorder shows the taller eye level frame: %s then %s" % [above.get_size(), body.texture.get_size()])
	print("SPRITE_TEST failures=", failures)
	quit(1 if failures else 0)
