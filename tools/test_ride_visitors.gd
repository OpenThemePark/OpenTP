# Godot .NET --fixed-fps 30 --script res://tools/test_ride_visitors.gd -- science [/absolute/shots]
# A whole ride on the screen: visitors pay, walk to the bellows the player builds, queue,
# bounce and come out at its exit. Needs a window (use a virtual display).
extends "res://tools/test_visitors.gd"

# Bound arguments come after the description.
func seen(d: String, words: String) -> bool:
	return words in d

# The view scrolls when the mouse rests on a screen edge: park it in the middle first.
func click_tile(x: int, y: int):
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)
	await super(x, y)

# Visitors drawn above the height anyone walks at.
func riders() -> int:
	return visitors().get_children().filter(func(n): return n is Sprite3D and n.visible and n.global_position.y > 5).size()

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
	if park: await wait_for_park()
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == "bellows": id = template.get_meta("dbg_catalog_id")
	check(visitors() != null and park != null and id != "", "visitors, camera and the bellows are there")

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

	# Map (36, 52) is native (52, 32): its queue leaves toward the path at y = 27.
	controller.BeginPlacementById(id)
	controller.HandleObjectPlacementClick(Vector2i(36, 52))
	await frames(10)
	await click_tile(54, 28)
	await click_tile(54, 27)
	check(controller.get("_tool") == 6, "the queue reaches the path and the exit is next: tool %d" % controller.get("_tool"))
	var exit: Vector2i = controller.ExitPathEnd()
	print("exit map tile ", exit)
	# The exit is behind the ride: go round its side to the path.
	for corner in [Vector2i(58, exit.x - 4), Vector2i(58, 27), Vector2i(56, 27)]:
		if controller.get("_tool") == 6:
			await click_tile(corner.x, corner.y)
	check(controller.get("_tool") == 0, "the exit reaches the path: tool %d end %s" % [controller.get("_tool"), controller.ExitPathEnd()])
	controller.SetTool(0)
	await look(52, 29, "%s_ride_0_built" % args[0])

	await wait_for(seen.bind("queue 1/"), 9000, "a visitor queues for the ride")
	await look(54, 29, "%s_ride_1_queue" % args[0])
	await wait_for(seen.bind("Riding="), 9000, "a visitor is on the ride")
	await wait_for(func(_d): return riders() > 0, 9000, "the rider is drawn bouncing")
	await look(52, 31, "%s_ride_2_riding" % args[0])
	park.set("_zoom", 2.0)
	await look(54, 33, "%s_ride_3_close" % args[0])
	# Another moment of the bounce.
	await frames(7)
	root.get_texture().get_image().save_png("%s/%s_ride_3b_close.png" % [out, args[0]]) if out != "" else null
	await wait_for(seen.bind("LeavingRide="), 9000, "a visitor comes out at the exit")
	await look(52, 29, "%s_ride_4_exit" % args[0])
	var ride: Node3D
	for node in loader.find_children("*", "Node3D", true, false):
		if node.has_meta("footprint") and "bellows" in str(node.get_meta("dbg_catalog_id", "")).to_lower(): ride = node
	check(click(ride, "Ride settings"), "the ride opens its settings from its menu")
	await frames(5)
	var panel = root.find_child("Ride", true, false)
	var state: Label = panel.find_child("State", true, false)
	print("  ", state.text)
	var before := int(state.text.get_slice("excitement ", 1))
	panel.find_child("Duration", true, false).value = 60
	panel.find_child("Capacity", true, false).value = 99
	await frames(5)
	print("  ", state.text)
	check(int(state.text.get_slice("excitement ", 1)) > before, "a longer ride is more exciting")
	check(panel.find_child("Capacity", true, false).value == 8, "the capacity stops at the ride's maximum")
	await look(54, 33, "%s_ride_5_settings" % args[0])
	# Close it with somebody on the bellows.
	await wait_for(seen.bind("Riding="), 9000, "somebody rides again")
	print("  ", describe())
	panel.find_child("Open", true, false).pressed.emit()
	await frames(5)
	check(state.text.begins_with("Closed"), "the ride closes from its screen: " + state.text)
	panel.hide()
	await wait_for(func(d): return "open=False queue 0/" in d and " on 0 " in d, 9000, "the closed ride sends everyone away")
	await look(54, 33, "%s_ride_6_closed" % args[0])
	check(click(ride, "Open"), "the ride opens again from its menu")
	await wait_for(func(d): return "open=True" in d and "queue 0/" not in d, 9000, "visitors come back to the open ride")
	print("RIDE_VISITOR_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
