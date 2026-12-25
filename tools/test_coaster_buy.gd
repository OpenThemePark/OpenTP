# godot4 --path . --script res://tools/test_coaster_buy.gd -- <park> <out dir>
# Picks a coaster and one of its designs in the build window, places it and demolishes nothing.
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
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var dialog = root.find_children("*", "Control", true, false).filter(func(n):
		return n.get_script() and n.get_script().resource_path.ends_with("IncAttractDialog.cs"))[0]
	dialog.Open("rides")
	await frames(30)
	var picker: Button = dialog.find_child("CoasterDesign", true, false)
	var found := false
	for tree in dialog.find_children("*", "Tree", true, false):
		if not tree.is_visible_in_tree() or not tree.get_root(): continue
		var item: TreeItem = tree.get_root().get_first_child()
		while item and not found:
			tree.set_selected(item, 0)
			await frames(5)
			found = picker.visible
			if not found: item = item.get_next()
	check(found, "a coaster offers its designs")
	if found:
		print("  ", picker.text)
		await frames(60)
		await shot("%s/buy_%s.png" % [args[1], args[0]])
		dialog.ConfirmPlacement()
		await frames(10)
		var funds: int = loader.ParkBalance
		var placed := false
		var tried := 0
		for row in range(16, 90, 3):
			for column in range(16, 110, 3):
				if placed: break
				controller.HandleObjectPlacementClick(Vector2i(row, column))
				await frames(2)
				placed = loader.has_node("coaster")
				tried += 1
		check(placed, "the ride stands with its track")
		print("  spots tried ", tried)
		print("  paid ", funds - loader.ParkBalance)
		check(funds - loader.ParkBalance > 5000, "the track is paid with the ride")
		if placed:
			check(loader.has_node("coaster/train"), "a train runs on it")
			var ride: Node3D = loader.get_node("placed_objects").get_child(-1)
			var camera := Camera3D.new()
			root.add_child(camera)
			var middle := Vector3.ZERO
			var parts: Array = loader.get_node("coaster").get_children().filter(func(n): return n is MeshInstance3D)
			for part in parts: middle += part.global_position
			middle /= parts.size()
			print("  track middle ", middle, " ride ", ride.name, " ", ride.global_position)
			camera.look_at_from_position(middle + Vector3(130, 140, 130), middle)
			camera.current = true
			await frames(30)
			await shot("%s/placed_%s.png" % [args[1], args[0]])
			ride.queue_free()
			await frames(5)
			check(not loader.has_node("coaster"), "the track goes with the ride")
	print("FAILURES ", failures)
	quit(failures)
