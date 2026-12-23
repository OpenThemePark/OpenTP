# Godot .NET --fixed-fps 30 --script res://tools/test_park_end.gd [-- /absolute/shots]
# The end of a park: the won celebration (end.wad) and the lost park (gates, breakdowns).
# Screenshots need a window (use a virtual display).
extends SceneTree

var loader: Node
var failures := 0
var out := ""

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

func press(code: int):
	var key := InputEventKey.new()
	key.keycode = code
	key.pressed = true
	root.push_input(key)
	await frames(2)

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func screen() -> Node:
	return loader.get_node_or_null("GameEndScreen")

func gate() -> Node:
	for node in loader.find_children("*ates_rse", "Node", true, false): return node
	return null

func start():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	# A pointer left in a corner would edge-scroll the park camera.
	Input.warp_mouse(Vector2(640, 360))
	var motion := InputEventMouseMotion.new()
	motion.position = Vector2(640, 360)
	Input.parse_input_event(motion)
	for park in ["jungle", "science"]:
		loader.Reload(park)
		await frames(120)
		var ride: Node3D
		for tile in [Vector2i(20, 30), Vector2i(30, 30), Vector2i(20, 45), Vector2i(40, 30), Vector2i(30, 45)]:
			var id: String = {"jungle": "shops/1001", "science": "shops/1101"}[park]
			ride = loader.PlaceCatalogObjectAtTileById(id, tile.x, tile.y)
			if ride != null: break
		check(loader.EndPark(2), park + ": won")
		check(not loader.EndPark(0), park + ": a park ends once")
		await frames(5)
		check(screen() != null, park + ": congratulations are shown")
		var celebration = loader.find_child("celebration*", false, false)
		check(celebration != null and celebration.find_child("end_control", true, false) != null, park + ": end.wad runs with its fireworks script")
		await frames(60)
		await shot(park + "_won")
		await frames(90)
		await shot(park + "_won_later")
		await press(KEY_ESCAPE)
		await frames(5)
		check(screen() == null and loader.find_child("celebration*", false, false) == null, park + ": escape ends the celebration")
		var g := gate()
		check(g != null, park + ": entrance gate found")
		await shot(park + "_gate_before")
		check(loader.EndPark(0), park + ": bankrupt")
		await frames(60)
		check(g.GetVar("VAR_COMMAND", -1) == 2, park + ": the gate got the closing-down command")
		if ride != null:
			check(loader.GetRideStatus(ride) == 2, park + ": attractions break down")
		await shot(park + "_lost")
		for i in 600:
			await process_frame
			if g.GetVar("VAR_STATUS", -1) == 0 and i > 150: break
		await shot(park + "_lost_after")
		check(screen() != null, park + ": the panel waits for the player")
		await press(KEY_ESCAPE)
		await frames(5)
		check(screen() == null, park + ": panel dismissed")
	print("PARK_END failures=%d" % failures)
	quit(failures)
