# godot4 --fixed-fps 30 --script res://tools/capture_lighting.gd -- science /absolute/shots
# A few rides are placed first, then the same park views without and with the lighting prototype. Needs a window.
extends SceneTree

func _initialize():
	start.call_deferred()

func frames(n: int):
	for i in n: await process_frame

func start():
	var args := OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	scene.get_node("LevelLoader").LevelName = args[0]
	scene.get_node("LevelLoader").PreloadCatalog = true
	root.add_child(scene)
	current_scene = scene
	await frames(90)
	var camera: Camera3D = scene.get_node("Camera")
	var start_at: Vector3 = camera.get("_target")
	var lighting = scene.find_child("ParkLighting", true, false)
	var controller: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var placed: Array[Vector2i] = []
	var templates: Array = scene.get_node("LevelLoader/_placement_templates").get_children()
	var loader: Node = scene.get_node("LevelLoader")
	var queues := func(): return loader.find_children("queue_*", "Node3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x")).size()
	var rides: Array = templates.filter(func(t): return str(t.get_meta("dbg_catalog_wad", "")).contains("rides"))
	if rides.is_empty(): rides = templates
	var next := 0
	var tries := 0
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			if next >= mini(4, rides.size()) or tries > 250: break
			tries += 1
			var before: int = queues.call()
			controller.BeginPlacementById(rides[next].get_meta("dbg_catalog_id"))
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			await frames(5)
			if queues.call() > before:
				placed.append(Vector2i(row, column))
				next += 1
	print("placed ", placed, " of ", rides.size())
	var built := loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint"))
	if built.is_empty():
		push_error("no ride placed")
		quit(1)
		return
	var gate := start_at
	start_at = built[0].global_position
	await frames(120)
	var views := {"near": 3.0, "far": 9.0}
	for view in views:
		camera.set("_target", gate if view == "far" else start_at)
		camera.set("_zoom", views[view])
		for mode in ["off", "on", "rim"]:
			lighting.find_child("Enhancedlighting", true, false).button_pressed = mode != "off"
			lighting.find_child("Rimlightonhover", true, false).button_pressed = mode == "rim"
			await frames(30)
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/%s_%s.png" % [args[1], view, mode])
	# Hover the first ride: only it gets the rim.
	camera.set("_target", start_at)
	camera.set("_zoom", 3.0)
	lighting.find_child("Enhancedlighting", true, false).button_pressed = true
	lighting.find_child("Rimlightonhover", true, false).button_pressed = true
	await frames(60)
	root.warp_mouse(camera.unproject_position(start_at + Vector3(0, 8, 0)))
	await frames(30)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/hover.png" % args[1])
	print("target ", start_at)
	quit()
