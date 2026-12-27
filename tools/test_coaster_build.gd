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
		check(builder.ValidTiles().size() > 20, "yellow cells show where to build (%d)" % builder.ValidTiles().size())
		check(not builder.AddPylon(builder.EndTile + Vector2i(1, 0)), "a pylon too near is refused")
		var camera := Camera3D.new()
		root.add_child(camera)
		var target: Vector3 = loader.MapTileCentre(anchor + Vector2i(2, 5))
		camera.look_at_from_position(target + Vector3(110, 150, 110), target)
		camera.current = true
		await frames(30)
		await shot("%s/build_%s.png" % [args[1], args[0]])
		# A real click on a yellow cell must set a pylon.
		var label: Label = builder.find_children("*", "Label", true, false)[0]
		var clicked := false
		for tile in builder.ValidTiles():
			var at := camera.unproject_position(loader.MapTileCentre(tile))
			if not root.get_visible_rect().grow(-160).has_point(at): continue
			var before: Vector2i = builder.EndTile
			root.warp_mouse(at)
			var motion := InputEventMouseMotion.new()
			motion.position = at
			root.push_input(motion, true)
			await frames(5)
			await shot("%s/ghost_%s.png" % [args[1], args[0]])
			var press := InputEventMouseButton.new()
			press.button_index = MOUSE_BUTTON_LEFT
			press.pressed = true
			press.position = at
			root.push_input(press, true)
			await frames(5)
			clicked = builder.EndTile != before
			if clicked: break
		check(clicked, "a click on a yellow cell sets a pylon")
		builder.Undo()
		check(preload("res://tools/coaster_loop.gd").new().link(builder), "pylons lead back to the start")
		# A prefabricated loop is two supports, gone together.
		builder.Undo()
		builder.Undo()
		var before_loop: int = builder.PylonCount
		var previous: Vector2i = builder.EndTile
		builder.SetTool("cb_prefabloop")
		for tile in builder.ValidTiles():
			builder.Click(tile)
			if builder.PylonCount > before_loop: break
		check(builder.PylonCount == before_loop + 2, "a loop stands on two supports")
		if builder.PylonCount == before_loop + 2:
			var first: Vector2i = builder.TileAt(before_loop)
			var expected := Vector2i(Vector2(first) + 4.0 * Vector2(previous - first).normalized())
			check(builder.EndTile == expected, "prefabricated loop returns four cells toward the previous support")
		var look := Camera3D.new()
		root.add_child(look)
		var at: Vector3 = loader.MapTileCentre(builder.EndTile)
		look.look_at_from_position(at + Vector3(70, 45, 70), at + Vector3(0, 18, 0))
		look.current = true
		await frames(30)
		await shot("%s/loop_%s.png" % [args[1], args[0]])
		camera.current = true
		builder.Undo()
		check(builder.PylonCount == before_loop, "and goes as a whole")
		builder.SetTool("cb_track")
		while builder.PylonCount > 0: builder.Undo()
		check(preload("res://tools/coaster_loop.gd").new().link(builder), "the loop is linked again")
		var palette = builder.find_child("Palette", true, false)
		check(palette != null and builder.find_child("cb_track", true, false) != null, "the original panel is on the left")
		var count: int = builder.PylonCount
		builder.SetTool("cb_loft")
		builder.Click(builder.TileAt(1))
		check(builder.LevelAt(1) == 1, "a support is raised")
		builder.SetTool("cb_rotate")
		builder.Click(builder.TileAt(1))
		builder.SetTool("cb_move")
		var from: Vector2i = builder.TileAt(1)
		builder.Click(from)
		for step in [Vector2i(1, 0), Vector2i(0, 1), Vector2i(-1, 0), Vector2i(0, -1), Vector2i(1, 1), Vector2i(-1, -1)]:
			builder.Click(from + step)
			if builder.TileAt(1) != from: break
		check(builder.TileAt(1) != from, "a support is moved")
		builder.SetTool("cb_delpylon")
		builder.Click(builder.TileAt(1))
		var removed: bool = builder.PylonCount == count - 1
		check(removed, "a support is removed")
		builder.SetTool("cb_track")
		await frames(30)
		await shot("%s/palette_%s.png" % [args[1], args[0]])
		check(builder.Finish(), "the loop closes")
		print("  paid ", funds - loader.ParkBalance)
		check(funds - loader.ParkBalance > 500, "the track is paid")
		await frames(10)
		var tracks := func(): return loader.get_children().filter(func(n): return n.has_node("train")).size()
		check(tracks.call() == 1 and root.find_child("CoasterBuilder", true, false) == null, "the ride keeps its track")
	print("FAILURES ", failures)
	quit(failures)
