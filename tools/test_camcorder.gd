# Godot .NET --fixed-fps 30 --script res://tools/test_camcorder.gd -- science [/absolute/shots]
# First person view: walls stop the walker, Escape leaves it, and leaving it or the free camera
# goes back to the selection tool. Needs a window (use a virtual display).
extends SceneTree

# A solid ride of each tested level.
const RIDES := {"science": "bellows", "jungle": "tvsim", "water": "octopus"}
var failures := 0

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, label: String) -> void:
	print("ok   " if ok else "FAIL ", label)
	if not ok: failures += 1

func frames(count: int) -> void:
	for i in count: await process_frame

func press(keycode: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.physical_keycode = keycode
		event.pressed = down
		Input.parse_input_event(event)
		await frames(2)

func click_centre() -> void:
	var centre := Vector2(DisplayServer.window_get_size()) / 2
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = centre
		event.global_position = centre
		Input.parse_input_event(event)
		await frames(2)

# Walks forward from a spot towards a point; returns the closest it came and where it ended.
func walk(camera: Node, from: Vector3, towards: Vector3, count: int) -> Array:
	camera.GroundPosition = from
	camera.LookToward(towards)
	await frames(3)
	var closest := INF
	Input.action_press("ui_up")
	for i in count:
		await process_frame
		var at: Vector3 = camera.GroundPosition
		closest = minf(closest, Vector2(at.x - towards.x, at.z - towards.z).length())
	Input.action_release("ui_up")
	return [closest, camera.GroundPosition]

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var level: String = args[0] if args.size() > 0 else "science"
	var scene: Node = load("res://scenes/main.tscn").instantiate()
	var loader: Node = scene.get_node("LevelLoader")
	loader.LevelName = level
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(90)
	var controller: Node = root.find_child("ParkCursorController", true, false)
	var camcorder: Camera3D = root.find_child("CamcorderCamera", true, false)
	var park: Camera3D = root.get_camera_3d()
	var palette: Node = root.find_children("*", "VBoxContainer", true, false).filter(
		func(n): return n.get_script() != null and n.get_script().resource_path.ends_with("IncToolPalette.cs"))[0]
	var buttons: Array = palette.get_children()

	# The camera tool, then a click on the park.
	buttons[3].emit_signal("pressed")
	await frames(3)
	await click_centre()
	check(root.get_camera_3d() == camcorder, "a click with the camera tool opens the first person view")

	# A ride stops the walker.
	await press(KEY_ESCAPE)
	await frames(3)
	check(buttons[0].button_pressed and not buttons[3].button_pressed, "leaving it returns to selection")
	var ride: Node3D = null
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			controller.BeginPlacementById("rides/" + RIDES[level])
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			var placed = loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint"))
			if not placed.is_empty():
				ride = placed[-1]
				break
		if ride != null: break
	controller.SetTool(0)
	check(ride != null, "a ride is placed")
	if ride == null:
		quit(1)
		return
	await frames(120)
	var box := AABB()
	for mesh in ride.find_children("*", "MeshInstance3D", true, false):
		if not mesh.is_visible_in_tree(): continue
		var part: AABB = mesh.global_transform * mesh.get_aabb()
		box = part if box.size == Vector3.ZERO else box.merge(part)
	var target := box.get_center()

	buttons[3].emit_signal("pressed")
	await frames(3)
	await click_centre()
	var started := Time.get_ticks_msec()
	var reached := 0
	for direction in [Vector3(1, 0, 0), Vector3(-1, 0, 0), Vector3(0, 0, 1), Vector3(0, 0, -1)]:
		var result: Array = await walk(camcorder, target + direction * 45, target, 120)
		print("     from %s: closest %.1f of a %s box" % [direction, result[0], box.size])
		if result[0] > 6.0: reached += 1
	check(reached == 4, "the ride stops the walker from all four sides (%d)" % reached)
	check(Time.get_ticks_msec() - started < 30000, "walking stays quick")

	var start := target + Vector3(0, 0, 45)
	var away: Array = await walk(camcorder, start, start + Vector3(0, 0, 100), 30)
	var gone: float = Vector2(away[1].x - start.x, away[1].z - start.z).length()
	check(gone > 12.0, "open ground is walked freely (%.1f)" % gone)
	if args.size() > 1:
		camcorder.GroundPosition = target + Vector3(0, 0, 90)
		camcorder.PitchDegrees = 14.0
		camcorder.LookToward(target)
		await frames(5)
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/camcorder_sky.png" % args[1])
		camcorder.PitchDegrees = -6.0

	# Escape comes back to the park, not to the pause menu.
	await press(KEY_ESCAPE)
	check(root.get_camera_3d() == park, "Escape leaves the first person view")
	check(not paused, "without opening the pause menu")
	check(Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "and frees the mouse")

	# The free camera (C) drops whatever tool was in hand.
	buttons[1].emit_signal("pressed")
	await frames(3)
	await press(KEY_C)
	await press(KEY_C)
	await frames(3)
	check(buttons[0].button_pressed and not buttons[1].button_pressed, "leaving the free camera returns to selection")

	await cross_bridge(loader, camcorder, buttons, args[1] if args.size() > 1 else "")

	print("CAMCORDER %s failures=%d" % [level, failures])
	quit(1 if failures > 0 else 0)

# A river stops the walker until the bridge over it is opened.
func cross_bridge(loader: Node, camcorder: Node, buttons: Array, out: String) -> void:
	var bridges := loader.get_node("obstacles").get_children().filter(func(n): return n.has_meta("bridge_deck"))
	if bridges.is_empty():
		return
	var bridge: Node = bridges[0]
	var deck: Array = bridge.get_meta("bridge_deck")
	var low: Vector2i = deck[0]
	var high: Vector2i = deck[0]
	for tile in deck:
		low = low.min(tile)
		high = high.max(tile)
	var along := Vector2i(1, 0) if high.x - low.x > high.y - low.y else Vector2i(0, 1)
	var across := Vector2i(1, 1) - along
	var width: Vector2i = (high - low) * across
	var length: Vector2i = (high - low) * along
	var from: Vector3 = (loader.MapTileCentre(low - along * 2) + loader.MapTileCentre(low - along * 2 + width)) / 2
	var to: Vector3 = (loader.MapTileCentre(low + length + along * 2) + loader.MapTileCentre(low + length + along * 2 + width)) / 2
	var count := int(from.distance_to(to) / 18.0 * 30.0) + 30

	buttons[3].emit_signal("pressed")
	await frames(3)
	await click_centre()
	var closed: Array = await walk(camcorder, from, to, count)
	check(closed[0] > 25.0, "the water stops the walker while the bridge is closed (%.0f short of the far bank)" % closed[0])
	await press(KEY_ESCAPE)

	var script: Node = bridge.get_node(str(bridge.name) + "_rse")
	check(script.RequestOpen(), "the bridge opens")
	await frames(30)
	await press(KEY_ESCAPE)  # Skips the presentation flight.
	await frames(200)
	if paused:
		await press(KEY_ESCAPE)
	buttons[3].emit_signal("pressed")
	await frames(3)
	await click_centre()
	var crossed: Array = await walk(camcorder, from, to, count)
	check(crossed[0] < 12.0, "the open bridge is walked across (%.0f short of the far bank)" % crossed[0])
	if out != "":
		camcorder.GroundPosition = from
		camcorder.LookToward(to)
		await frames(5)
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/camcorder_bridge.png" % out)
	await press(KEY_ESCAPE)
