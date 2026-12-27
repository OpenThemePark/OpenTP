# Godot .NET --fixed-fps 30 --script res://tools/test_bumpers.gd -- science [/absolute/shots]
# The bumper boats on the screen: the ride's script puts its boats out, visitors get aboard,
# drive around the arena and come out at the exit. Needs a window (use a virtual display).
extends "res://tools/test_visitors.gd"

func seen(d: String, words: String) -> bool:
	return words in d

# The view scrolls when the mouse rests on a screen edge: park it in the middle first.
func click_tile(x: int, y: int):
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)
	await super(x, y)

func boats() -> Array:
	var node = loader.get_node_or_null("bumpers")
	return [] if node == null else node.get_children().filter(func(n): return not n.is_queued_for_deletion())

func positions() -> Array:
	return boats().map(func(n): return Vector2(n.global_position.x, n.global_position.z).round())

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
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
	# The arrival camera and the mission briefing intercept the first path clicks.
	if park: await wait_for_park()
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == "hvbumps": id = template.get_meta("dbg_catalog_id")
	check(visitors() != null and park != null and controller != null and id != "", "visitors, camera and the bumper boats are there")

	if failures:
		quit(1)
		return
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	check(click(gates, "Open"), "the gates open from their menu")
	check(click(gates, "Edit entrance"), "the entrance screen opens from the gate")
	await frames(5)
	root.find_child("Entrance", true, false).find_child("Price", true, false).value = 10
	root.find_child("Entrance", true, false).hide()

	controller.SetTool(1)
	for run in [[47, 19, 47, 27], [47, 27, 56, 27]]:
		await click_tile(run[0], run[1])
		await click_tile(run[2], run[3])
	controller.SetTool(0)
	await frames(10)
	var paved := loader.find_children("*", "MeshInstance3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and n.get_meta("dbg_path_map_x") == 31).size()
	check(paved > 8, "a path runs below the ride: %d tiles" % paved)

	if failures:
		quit(1)
		return
	# Map (36, 52) is native (52, 32): its queue leaves toward the path at y = 27.
	controller.BeginPlacementById(id)
	controller.HandleObjectPlacementClick(Vector2i(36, 52))
	await frames(10)
	await click_tile(54, 28)
	await click_tile(54, 27)
	check(controller.get("_tool") == 6, "the queue reaches the path and the exit is next: tool %d" % controller.get("_tool"))
	if failures:
		quit(1)
		return
	var exit: Vector2i = controller.ExitPathEnd()
	print("exit map tile ", exit)
	# The exit is behind the ride: go round its side to the path.
	for corner in [Vector2i(58, exit.x - 4), Vector2i(58, 27), Vector2i(56, 27)]:
		if controller.get("_tool") == 6:
			await click_tile(corner.x, corner.y)
	check(controller.get("_tool") == 0, "the exit reaches the path: tool %d end %s" % [controller.get("_tool"), controller.ExitPathEnd()])
	if failures:
		quit(1)
		return
	controller.SetTool(0)
	await look(52, 29, "%s_ride_0_built" % args[0])

	await wait_for(func(_d): return boats().size() > 0, 900, "the ride puts its boats out")
	await frames(30)
	print("  boats ", boats().size(), " at ", positions())
	park.set("_zoom", 2.0)
	await look(54.5, 34.5, "%s_bumpers_1_empty" % args[0])
	await wait_for(seen.bind("Riding="), 9000, "a visitor is aboard")
	await look(54.5, 34.5, "%s_bumpers_2_aboard" % args[0])
	var before := positions()
	# The script waits up to ten seconds for more riders before it starts.
	await wait_for(func(_d): return positions() != before, 900, "the boats drive")
	await frames(60)
	await look(54.5, 34.5, "%s_bumpers_3_driving" % args[0])
	await wait_for(seen.bind("LeavingRide="), 9000, "a visitor comes out at the exit")
	await look(54.5, 34.5, "%s_bumpers_4_exit" % args[0])
	print("BUMPER_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
