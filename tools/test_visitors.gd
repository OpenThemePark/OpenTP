# Godot .NET --fixed-fps 30 --script res://tools/test_visitors.gd -- science [/absolute/shots]
# Visitors on the screen: the bus brings them, they wait at the booths of a closed park,
# pay once the gates open, walk in and go home. Needs a window (use a virtual display).
extends "res://tools/test_gate_toggle.gd"

var out := ""
var loader: Node3D
var park: Camera3D
var failures := 0
var controller: Node

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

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

func visitors() -> Node:
	return loader.get_node_or_null("visitors")

func describe() -> String:
	return visitors().Describe()

# Native tile (x, y) of a park whose play rectangle starts at column 4, row 0.
func look(x: float, y: float, name: String):
	root.warp_mouse(root.get_visible_rect().size / 2)
	park.set("_target", Vector3(x * 10, 0, -y * 10))
	await frames(40)
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

# A real click on the middle of a native tile.
func click_tile(x: int, y: int):
	var at3:Vector3 = loader.MapTileCentre(Vector2i(y,x)+loader.ParkShadeOrigin)
	park.set("_target", at3)
	await frames(40)
	var at := park.unproject_position(at3)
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

# Runs until the description passes the test, printing it now and then.
func wait_for(test: Callable, limit: int, what: String):
	for i in limit:
		await process_frame
		if i % 450 == 0: print("  ", describe())
		if test.call(describe()):
			check(true, what + " after %d frames" % i)
			print("  ", describe())
			return
	check(false, what + ": " + describe())

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	if park: await wait_for_park()
	check(visitors() != null and park != null, "the park has visitors and a camera")
	if visitors() == null:
		quit(1)
		return

	await wait_for(func(d): return "AtBooth" in d or "Admitted" in d, 6000, "a visitor reaches the booths of the closed park")
	await look(47, 9, "%s_1_closed" % args[0])
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	check(click(gates, "Open"), "the gates open from their menu")
	# With nothing to ride, the shipped price of 25 is judged too dear: ask less.
	check(click(gates, "Edit entrance"), "the entrance screen opens from the gate")
	await frames(5)
	var price: SpinBox = root.find_child("Entrance", true, false).find_child("Price", true, false)
	price.value = 10
	await look(47, 9, "%s_2_price" % args[0])
	root.find_child("Entrance", true, false).hide()
	await wait_for(func(d): return "Entering" in d, 3000, "a visitor walks through the gates")
	await look(47, 14, "%s_3_entering" % args[0])
	await wait_for(func(d): return "Deciding" in d or "Wandering" in d or "Emote" in d, 3000, "a visitor is in the park")
	await look(47, 19, "%s_4_inside" % args[0])
	# Paths of the player: visitors stroll on them.
	controller.SetTool(1)
	for run in [[47, 19, 47, 27], [47, 27, 55, 27], [47, 27, 40, 27]]:
		await click_tile(run[0], run[1])
		await click_tile(run[2], run[3])
	controller.SetTool(0)
	# 248 ms a turn: several bus loads and their walk in.
	for i in 12:
		await frames(600)
		print("  ", describe())
	await look(47, 25, "%s_5_paths" % args[0])
	park.set("_zoom", 2.0)
	await look(47, 23, "%s_6_close" % args[0])
	var strolling := 0
	for body in visitors().get_children():
		if body.global_position.z < -200: strolling += 1
	check(strolling > 0, "visitors stroll on the player's paths: %d" % strolling)
	print("VISITOR_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
