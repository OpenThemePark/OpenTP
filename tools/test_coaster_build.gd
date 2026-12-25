# godot4 --path . --script res://tools/test_coaster_build.gd -- <park> <out dir>
# Buys a track ride without a design and builds its track pylon by pylon.
# Needs a window, an Inc data folder holding designs and a throwaway XDG_DATA_HOME.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func frames(n: int):
	for i in n: await process_frame
func shot(path: String):
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(path)
func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.set_value("campaign", "briefed", 0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await create_timer(9.0).timeout
	var controller: Node
	var park: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	var dialog = root.find_children("*", "Control", true, false).filter(func(n):
		return n.get_script() and n.get_script().resource_path.ends_with("IncAttractDialog.cs"))[0]
	dialog.Open("rides")
	await frames(30)
	var found := false
	for tree in dialog.find_children("*", "Tree", true, false):
		if not tree.is_visible_in_tree() or not tree.get_root(): continue
		var item: TreeItem = tree.get_root().get_first_child()
		while item and not found:
			if item.get_first_child():
				tree.set_selected(item, 0)
				tree.scroll_to_item(item)
				found = true
			item = item.get_next()
	check(found, "a track ride lists its designs under its name")
	await frames(30)
	await shot("%s/list_%s.png" % [args[1], args[0]])
	dialog.ConfirmPlacement()
	await frames(10)
	var builder: Node
	var anchor := Vector2i.ZERO
	for row in range(30, 90, 3):
		for column in range(30, 110, 3):
			if builder: break
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			await frames(1)
			builder = root.find_child("CoasterBuilder", true, false)
			anchor = Vector2i(row, column)
	check(builder != null, "placing the station opens the track builder")
	if builder:
		var funds: int = loader.ParkBalance
		check(not builder.Finish(), "a loop needs pylons")
		var set_count := 0
		# A rough ring around the station, rising to the far side.
		var ring := [Vector2i(4, 0), Vector2i(8, 3), Vector2i(8, 8), Vector2i(4, 11), Vector2i(0, 11),
			Vector2i(-4, 8), Vector2i(-4, 3), Vector2i(8, -4), Vector2i(-8, 8), Vector2i(12, 8), Vector2i(0, 15)]
		var levels := [0, 1, 2, 3, 2, 1, 0, 0, 0, 0, 0]
		var level := 0
		for i in ring.size():
			builder.ChangeLevel(levels[i] - level)
			level = levels[i]
			if builder.AddPylon(anchor + ring[i]): set_count += 1
			if set_count == 7: break
		check(set_count >= 3, "pylons are set on free ground (%d)" % set_count)
		var camera := Camera3D.new()
		root.add_child(camera)
		var target: Vector3 = loader.MapTileCentre(anchor + Vector2i(2, 5))
		camera.look_at_from_position(target + Vector3(110, 150, 110), target)
		camera.current = true
		await frames(30)
		# A real click on a free tile of the ground must set one more pylon.
		var clicked := false
		var label: Label = builder.find_children("*", "Label", true, false)[0]
		for offset in [Vector2i(14, 2), Vector2i(-8, 0), Vector2i(12, -4), Vector2i(2, 17)]:
			var at := camera.unproject_position(loader.MapTileCentre(anchor + offset))
			if not root.get_visible_rect().grow(-120).has_point(at): continue
			var before := label.text
			root.warp_mouse(at)
			var motion := InputEventMouseMotion.new()
			motion.position = at
			root.push_input(motion, true)
			await frames(3)
			var press := InputEventMouseButton.new()
			press.button_index = MOUSE_BUTTON_LEFT
			press.pressed = true
			press.position = at
			root.push_input(press, true)
			await frames(5)
			clicked = label.text != before
			if clicked: break
		check(clicked, "a click on the ground sets a pylon")
		await shot("%s/build_%s.png" % [args[1], args[0]])
		check(builder.Finish(), "the loop closes")
		print("  paid ", funds - loader.ParkBalance)
		check(funds - loader.ParkBalance > 500, "the track is paid")
		await frames(10)
		var tracks := func(): return loader.get_children().filter(func(n): return n.name.begins_with("coaster")).size()
		check(tracks.call() == 1 and root.find_child("CoasterBuilder", true, false) == null, "the ride keeps its track")
	print("FAILURES ", failures)
	quit(failures)
