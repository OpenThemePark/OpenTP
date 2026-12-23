# Godot .NET --fixed-fps 30 --script res://tools/test_ride_turn.gd -- science bellows [/absolute/shots]
# Places a ride turned 0 to 3 quarter turns with the W key and checks that the model,
# its tiles and its queue entrance turn together. Needs a window (use a virtual display).
extends SceneTree

var loader: Node
var controller: Node
var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

func footprints() -> Array:
	return loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint") and not n.is_queued_for_deletion())

# Centre of the drawn model, relative to the centre of its footprint tiles.
func model_offset(ride: Node3D, origin: Vector2) -> Vector2:
	var box := AABB()
	var first := true
	for mesh in ride.find_children("*", "MeshInstance3D", true, false):
		if mesh.mesh == null or not mesh.is_visible_in_tree() or mesh.get_parent().name == "hoarding": continue
		var part: AABB = mesh.global_transform * mesh.mesh.get_aabb()
		box = part if first else box.merge(part)
		first = false
	var low := Vector2i(1 << 20, 1 << 20)
	var high := -low
	for cell in ride.get_meta("footprint"):
		low = low.min(cell)
		high = high.max(cell)
	var centre := origin + Vector2((low.y + high.y) * 5.0, -(low.x + high.x) * 5.0)
	return Vector2(box.get_center().x, box.get_center().z) - centre

func queue_tiles() -> Array:
	return loader.find_children("queue_*", "Node3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and not n.is_queued_for_deletion()).map(func(n): return Vector2i(n.get_meta("dbg_path_map_x"), n.get_meta("dbg_path_map_y")))

func size_of(ride: Node3D) -> Vector2i:
	var low := Vector2i(1 << 20, 1 << 20)
	var high := -low
	for cell in ride.get_meta("footprint"):
		low = low.min(cell)
		high = high.max(cell)
	return high - low + Vector2i.ONE

func start():
	var args = OS.get_cmdline_user_args()
	var out: String = args[2] if args.size() > 2 else ""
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
	# The fixed tiles before the gate give the world position of tile (0, 0).
	var origin := Vector2.INF
	for node in loader.find_children("*", "MeshInstance3D", true, false):
		if node.has_meta("dbg_path_map_x") and node.get_meta("dbg_path_tile_value", 0) == 8:
			var at: Vector3 = (node.global_transform * node.mesh.get_aabb()).get_center()
			origin = Vector2(at.x - node.get_meta("dbg_path_map_y") * 10.0, at.z + node.get_meta("dbg_path_map_x") * 10.0)
			break
	check(id != "" and controller != null and origin != Vector2.INF, "ride, cursor and gate tiles found")
	var camera := Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)

	var rides := []
	var doors := []  # The queue tiles each placement laid.
	for turns in 4:
		var count := footprints().size()
		var before := queue_tiles()
		controller.BeginPlacementById(id)
		for i in turns:
			var key := InputEventKey.new()
			key.keycode = KEY_W
			key.pressed = true
			root.push_input(key)
			await frames(2)
		# Taken spots are refused; the rides stand apart so no neighbour blocks a door.
		for n in 40 * 40:
			controller.HandleObjectPlacementClick(Vector2i(30 + n / 40 * 2, 30 + turns * 9 + n % 40 * 2))
			if footprints().size() > count: break
		if footprints().size() == count:
			check(false, "turned %d: placed" % turns)
			break
		rides.append(footprints().filter(func(n): return not rides.has(n))[0])
		await frames(2)
		doors.append(queue_tiles().filter(func(t): return not before.has(t)))
		controller.SetTool(0)
	await frames(600)

	var base := model_offset(rides[0], origin)
	var size := size_of(rides[0])
	for turns in rides.size():
		var ride: Node3D = rides[turns]
		var expected := Vector3(base.x, 0, base.y).rotated(Vector3.UP, turns * PI / 2)
		var got := model_offset(ride, origin)
		check(got.distance_to(Vector2(expected.x, expected.z)) < 1.5, "turned %d: model on its tiles (offset %s, expected %s)" % [turns, got, Vector2(expected.x, expected.z)])
		check(size_of(ride) == (size if turns % 2 == 0 else Vector2i(size.y, size.x)), "turned %d: footprint %s" % [turns, size_of(ride)])
		var cells: Array = ride.get_meta("footprint")
		var laid: Array = doors[turns]
		check(laid.size() == 1 and cells.any(func(c): return (c - laid[0]).length_squared() == 1), "turned %d: its queue starts at its door %s" % [turns, laid])
		if out != "":
			for layer in root.find_children("*", "CanvasLayer", true, false): layer.visible = false
			camera.global_position = ride.global_position * Vector3(1, 1, 1) + Vector3(0, 130, 0)
			var mid := Vector3.ZERO
			for cell in cells: mid += Vector3(origin.x + cell.y * 10.0, ride.global_position.y, origin.y - cell.x * 10.0)
			mid /= cells.size()
			camera.global_position = mid + Vector3(0, 120, 0)
			camera.look_at(mid, Vector3(0, 0, -1))
			camera.make_current()
			await frames(3)
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/turn_%d.png" % [out, turns])
	print("RIDE_TURN %s failures=%d" % [args[0], failures])
	quit(failures)
