# Godot .NET --fixed-fps 30 --script res://tools/test_ride_queue.gd -- science bellows [/absolute/shots]
# Places a ride, draws its queue to a path and links its exit with real mouse clicks.
# Needs a window (use a virtual display): the clicks go through the viewport.
extends SceneTree

var loader: Node
var controller: Node
var park: Camera3D
var out := ""
var origin := Vector2.ZERO  # World position of tile (0, 0).
var level := 0.0
var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

# A fresh profile starts in the arrival cinematic. Its camera cannot
# project park clicks, and the briefing that follows can intercept them.
func wait_for_park():
	var settled := 0
	for i in 1800:
		var dismiss = root.find_child("mission_dismiss", true, false)
		if dismiss and dismiss.is_visible_in_tree():
			dismiss.pressed.emit()
			await frames(5)
			if park.current and not paused: return
		settled = settled + 1 if park.current and not paused else 0
		if settled >= 150: return
		await frames(1)
	check(false, "park camera and controls available after arrival")

func queue_nodes() -> Array:
	return loader.find_children("queue_*", "Node3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and not n.is_queued_for_deletion())

func pieces() -> Array:
	var list = queue_nodes().map(func(n): return str(n.name).trim_prefix("queue_"))
	list.sort()
	return list

func world(tile: Vector2i) -> Vector3:
	return Vector3(origin.x + tile.y * 10, level, origin.y - tile.x * 10)

# A mouse left on the screen edge would scroll the view away.
func rest_mouse():
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)

func click(tile: Vector2i):
	await rest_mouse()
	park.set("_target", world(tile))
	await frames(40)
	var at := park.unproject_position(world(tile))
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(3)
	for pressed in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = pressed
		button.position = at
		root.push_input(button, true)
	await frames(3)
	await rest_mouse()

func escape():
	var key := InputEventKey.new()
	key.keycode = KEY_ESCAPE
	key.pressed = true
	root.push_input(key)
	await frames(3)

func shot(name: String):
	if out == "": return
	await rest_mouse()
	await frames(40)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func start():
	var args = OS.get_cmdline_user_args()
	out = args[2] if args.size() > 2 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == args[1]: id = template.get_meta("dbg_catalog_id")
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	if park: await wait_for_park()
	check(id != "" and controller != null and park != null and park.current, "ride, cursor and camera found")
	if park == null or park.get("_orbitYaw") == null:
		print("FAIL camera state not readable")
		quit(1)
		return

	# Find a free spot away from the park's own paths.
	var anchor := Vector2i(-1, -1)
	# QUEUE_ROW moves the search when the ride's exit would fall on scenery.
	var first_row := int(OS.get_environment("QUEUE_ROW")) if OS.get_environment("QUEUE_ROW") != "" else 40
	for row in range(first_row, 100, 3):
		for column in range(48, 100, 3):
			controller.BeginPlacementById(id)
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			if queue_nodes().size() == 1:
				anchor = Vector2i(row, column)
				break
		if anchor.x >= 0: break
	check(anchor.x >= 0, "placing the ride lays one queue tile")
	await frames(10)
	var first: Node3D = queue_nodes()[0]
	var start_tile := Vector2i(first.get_meta("dbg_path_map_x"), first.get_meta("dbg_path_map_y"))
	level = first.global_position.y
	origin = Vector2(first.global_position.x - start_tile.y * 10, first.global_position.z + start_tile.x * 10)
	print("anchor ", anchor, " queue ", pieces(), " tool ", controller.get("_tool"))
	var ride: Node3D = loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint"))[0]
	await frames(200)
	await check_ride(ride, true, "a new ride")
	park.set("_target", world(anchor + Vector2i(2, 2)))
	await frames(40)
	await shot("0_new_ride_closed")

	# The queue leaves the ride in this direction; turn to one side after two tiles.
	var turn_tile := Vector2i.ZERO
	var away := Vector2i.ZERO
	for step in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		await click(start_tile + step * 2)
		if queue_nodes().size() == 3:
			away = step
			turn_tile = start_tile + step * 2
			break
	check(away != Vector2i.ZERO, "a click extends the queue: %s" % [pieces()])
	var side := Vector2i(away.y, away.x)
	await click(turn_tile + side * 3)
	if queue_nodes().size() != 6:
		side = -side
		await click(turn_tile + side * 3)
	check(queue_nodes().size() == 6, "the queue turns: %s" % [pieces()])
	await shot("1_queue_open")

	await escape()
	await frames(2)
	var end := turn_tile + side * 3
	var markers = root.find_children("queue_marker_*", "MeshInstance3D", true, false)
	var on_end = markers.filter(func(m): return m.name == "queue_marker_%d_%d" % [end.x, end.y])
	var lit := 0
	for i in 30:
		await process_frame
		if on_end.size() == 1 and on_end[0].visible: lit += 1
	check(lit > 15 and lit < 30, "a red square flashes on the last tile of the queue (lit %d/30)" % lit)
	check(markers.size() == 2, "and on the exit nothing leads away from: %s" % [markers.map(func(m): return m.name)])
	await shot("1b_queue_flashing")
	check(controller.get("_tool") == 0 and queue_nodes().size() == 6, "Escape leaves the mode and keeps the queue")
	check(not paused, "Escape does not open the pause menu")
	await click(end)
	check(controller.get("_tool") == 5, "clicking the queue's end resumes it")

	# A path across the queue's way, then run the queue into it.
	await escape()
	controller.SetTool(1)
	await click(end + side * 2 - away * 1)
	await click(end + side * 2 + away * 4)
	controller.SetTool(0)
	await click(end)
	var yaw_before: float = park.get("_orbitYaw")
	await click(end + side * 2)
	var yaw_after: float = park.get("_orbitYaw")
	print("queue ", pieces(), " tool ", controller.get("_tool"), " yaw ", yaw_before, " -> ", yaw_after)
	check(pieces().any(func(p): return "queend" in p or "quebin" in p), "the last piece opens onto the path")
	check(controller.get("_tool") == 6, "the exit is linked next")
	check(absf(angle_difference(yaw_before, yaw_after)) < 0.01, "the view stays put (the turn is off by default)")
	await frames(150)
	await check_ride(ride, false, "with its queue on a path")

	# 005b05d0: a ride open to visitors raises what the park is worth.
	var park_line: String = loader.get_node("visitors").Describe()
	check(not " score 0 " in park_line, "an open ride counts in the park score: " + park_line)
	check(ride.get_meta("has_opened", false), "and counts as opened for the monthly running cost")
	await shot("2_queue_connected")
	var queue_count := queue_nodes().size()

	# Run the exit into the same path, extended past it if needed.
	if controller.get("_tool") != 6:
		controller.SetTool(0)
		await check_without_queue()
		await check_gate_path()
		print("RIDE_QUEUE %s failures=%d" % [args[0], failures])
		quit(failures)
		return
	var exit: Vector2i = controller.ExitPathEnd()
	print("exit ", exit)
	var path_line := end + side * 2
	var along := (path_line - exit) * side
	var reach := along.x + along.y
	var goal := exit + side * reach
	await click(goal)
	if controller.get("_tool") == 6:
		# Off the end of the path: walk along it.
		var across := (path_line - goal) * away
		await click(goal + away * (across.x + across.y))
	if controller.get("_tool") == 6:
		# The queue is in the way: go round behind its end.
		var from: Vector2i = controller.ExitPathEnd()
		var back := from - side * 2
		await click(back)
		var beyond := end + away * 2 - back
		var over := back + away * (beyond.x * away.x + beyond.y * away.y)
		await click(over)
		var home := path_line - over
		await click(over + side * (home.x * side.x + home.y * side.y))
	check(controller.get("_tool") == 0, "linking the exit ends the mode")
	await frames(40)
	check(absf(angle_difference(park.get("_orbitYaw"), yaw_before)) < 0.01, "the view is still where it was")
	check(queue_nodes().size() == queue_count, "linking the exit leaves the queue alone")
	var flashes := 0
	for i in 30:
		await process_frame
		if root.find_children("queue_marker_*", "MeshInstance3D", true, false).any(func(m): return m.visible): flashes += 1
	check(flashes == 0, "nothing flashes once both are linked")
	await shot("3_exit_connected")
	# Cut the queue's last piece: the ride shuts again.
	controller.SetTool(2)
	await click(end + side)
	await click(end + side)
	await frames(200)
	await check_ride(ride, true, "with its queue cut")
	controller.SetTool(0)
	await check_without_queue()
	await check_gate_path()
	print("RIDE_QUEUE %s failures=%d" % [args[0], failures])
	quit(failures)

func check_ride(ride: Node3D, shut: bool, when: String):
	var walls = ride.find_children("hoarding", "Node3D", false, false)
	var rise: float = walls[0].PanelRise(0) if walls.size() == 1 else 0.0
	var vm = null
	for child in ride.get_children():
		if child.name.ends_with("_rse"): vm = child
	check((rise > 0.95) == shut and (shut or rise == 0.0), "%s is %s: wall %.2f" % [when, "shut" if shut else "open", rise])
	if vm: check(vm.GetVar("VAR_RIDECLOSED", -1) == (1 if shut else 0), "%s: VAR_RIDECLOSED %d" % [when, vm.GetVar("VAR_RIDECLOSED", -1)])

# Shops, sideshows and features only get a plain path stub.
func check_without_queue():
	var tried := {}
	for template in loader.get_node("_placement_templates").get_children():
		if not template.has_meta("dbg_catalog_id"): continue
		var kind: String = template.get_meta("dbg_catalog_subdir", "")
		if kind.to_lower() == "rides" or tried.get(kind, 0) >= 4: continue
		var queues := queue_nodes().size()
		var paths := path_count()
		var objects := loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint")).size()
		for n in range(60 * 60):
			controller.BeginPlacementById(template.get_meta("dbg_catalog_id"))
			controller.HandleObjectPlacementClick(Vector2i(20 + n / 60, 30 + n % 60))
			if loader.find_children("*", "Node3D", true, false).filter(func(m): return m.has_meta("footprint")).size() > objects: break
		await frames(3)
		tried[kind] = tried.get(kind, 0) + 1
		check(queue_nodes().size() == queues and controller.get("_tool") == 0,
			"%s %s: no queue (%d path tiles laid)" % [kind, template.get_meta("dbg_catalog_wad"), path_count() - paths])

func path_count() -> int:
	return loader.find_children("*", "MeshInstance3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and not n.is_queued_for_deletion()).size()

# The fixed path before the park gate: new paths start and end on it, and it cannot be removed.
func check_gate_path():
	var gate := {}
	for node in loader.find_children("*", "MeshInstance3D", true, false):
		if node.has_meta("dbg_path_map_x") and node.get_meta("dbg_path_tile_value", 0) == 8:
			gate[Vector2i(node.get_meta("dbg_path_map_x"), node.get_meta("dbg_path_map_y"))] = true
	check(not gate.is_empty(), "%d fixed tiles before the gate" % gate.size())
	for from in gate:
		for step in [Vector2i(1, 0), Vector2i(0, 1), Vector2i(0, -1), Vector2i(-1, 0)]:
			if range(1, 4).any(func(i): return gate.has(from + step * i)): continue
			var before := path_count()
			controller.SetTool(1)
			await click(from + step * 3)
			await click(from)
			if path_count() < before + 3:
				controller.SetTool(0)
				continue
			check(true, "a path was drawn onto the gate tile %s" % from)
			controller.SetTool(2)
			await click(from + step)
			await click(from + step * 3)
			await frames(3)
			before = path_count()
			controller.SetTool(1)
			await click(from)
			await click(from + step * 3)
			check(path_count() == before + 3, "and from it")
			controller.SetTool(2)
			await click(from)
			await click(from)
			await frames(3)
			check(node_at(from) != null, "the gate tile cannot be removed")
			controller.SetTool(0)
			return
	check(false, "a path can be drawn from the gate tiles")

func node_at(tile: Vector2i):
	for node in loader.find_children("*", "MeshInstance3D", true, false):
		if node.has_meta("dbg_path_map_x") and not node.is_queued_for_deletion() and node.get_meta("dbg_path_map_x") == tile.x and node.get_meta("dbg_path_map_y") == tile.y:
			return node
	return null

