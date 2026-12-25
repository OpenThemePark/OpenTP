# Godot .NET --fixed-fps 30 --script res://tools/test_coaster_ride.gd -- science [/absolute/shots]
# A coaster built by hand carries visitors: they queue, board the train, ride a lap and leave.
# Needs a window (use a virtual display) and a throwaway XDG_DATA_HOME.
extends "res://tools/test_visitors.gd"

func click_tile(x: int, y: int):
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)
	await super(x, y)

func seen(d: String, words: String) -> bool:
	return words in d

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
	# The mission mail would cover the park.
	var seen_file := ConfigFile.new()
	seen_file.set_value("arrivals", args[0], true)
	seen_file.set_value("campaign", "briefed", 0)
	seen_file.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "").to_lower() == "rocket": id = template.get_meta("dbg_catalog_id")
	check(id != "", "the rocket coaster is in the catalogue")
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	check(click(gates, "Open"), "the gates open")
	check(click(gates, "Edit entrance"), "the entrance screen opens")
	await frames(5)
	root.find_child("Entrance", true, false).find_child("Price", true, false).value = 10
	root.find_child("Entrance", true, false).hide()
	# The park's path ends at (47, 27); one stroke carries it under the station.
	for stroke in [[47, 19, 47, 27], [47, 27, 56, 27]]:
		controller.SetTool(1)
		await click_tile(stroke[0], stroke[1])
		await click_tile(stroke[2], stroke[3])
		controller.SetTool(0)
		await frames(10)
	var paved := loader.find_children("*", "MeshInstance3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and n.get_meta("dbg_path_map_x") == 31)
	check(paved.size() > 8, "a path runs below the station: %d tiles" % paved.size())
	if paved.size() <= 8:
		quit(1)
		return

	loader.BuildOwnTrack = true
	controller.BeginPlacementById(id)
	var anchor := Vector2i(36, 52)
	controller.HandleObjectPlacementClick(anchor)
	await frames(10)
	var builder = root.find_child("CoasterBuilder", true, false)
	check(builder != null, "the station stands and the builder opens")
	if builder == null:
		quit(1)
		return
	# A support may break a path: some yellow cell lies on the stretch below the station.
	var on_path: Array = builder.ValidTiles().filter(func(t): return paved.any(func(n):
		return Vector2i(n.get_meta("dbg_path_map_x"), n.get_meta("dbg_path_map_y")) == t))
	check(not on_path.is_empty(), "yellow cells cover paths too (%d)" % on_path.size())
	check(preload("res://tools/coaster_loop.gd").new().link(builder), "pylons lead back to the start")
	check(builder.Finish(), "the track closes")
	await frames(10)

	if "--map" in OS.get_cmdline_user_args():
		var camera := Camera3D.new()
		root.add_child(camera)
		var target: Vector3 = loader.MapTileCentre(anchor + Vector2i(-2, 2))
		camera.look_at_from_position(target + Vector3(0, 220, 1), target)
		camera.current = true
		for cell in [Vector2i(36, 52), Vector2i(31, 52), Vector2i(36, 58)]:
			print("  map ", cell, " at screen ", camera.unproject_position(loader.MapTileCentre(cell)))
		await frames(30)
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/ride_map.png" % out)
		quit()
		return
	# The queue tool follows: lead it down to the path.
	for column in [54, 52, 56, 50, 53, 55, 51, 57]:
		if controller.get("_tool") != 6: break
		await click_tile(column, 28)
		await click_tile(column, 27)
	print("  tool after queue ", controller.get("_tool"))
	var exit: Vector2i = controller.ExitPathEnd()
	print("  exit tile ", exit)
	for corner in [Vector2i(exit.y, 27), Vector2i(58, exit.x - 4), Vector2i(58, 27), Vector2i(56, 27), Vector2i(48, 27)]:
		if controller.get("_tool") != 0:
			await click_tile(corner.x, corner.y)
	print("  tool after exit ", controller.get("_tool"))
	controller.SetTool(0)
	await frames(10)
	print("  ", describe())

	var train = loader.find_child("train", true, false)
	check(not train.Running, "the train waits at the station")
	await wait_for(seen.bind("queue 1/"), 9000, "a visitor queues")
	await wait_for(seen.bind("Riding="), 9000, "a visitor boards")
	await wait_for(func(_d): return train.Running, 9000, "the train leaves")
	await look(52, 32, "%s_coaster_riding" % args[0])
	await wait_for(func(d): return " used 0 " not in d and " used " in d and not train.Running, 9000, "the lap ends and the rider leaves")
	await wait_for(func(d): return "Riding=" not in d or train.Running, 3000, "riders step off")
	print("  ", describe())
	print("COASTER_RIDE_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
