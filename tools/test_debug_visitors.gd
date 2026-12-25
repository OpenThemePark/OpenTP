# Godot .NET --fixed-fps 30 --script res://tools/test_debug_visitors.gd -- science [/absolute/shots]
# The Visitors tab of the debug menu: people at the stop, people in view, a called bus.
extends "res://tools/test_visitors.gd"

func people() -> int:
	return int(describe().split(" ")[1])

func press(name: String) -> bool:
	var button := root.find_child(name, true, false) as Button
	if button: button.pressed.emit()
	return button != null

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	await frames(60)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	var before := people()
	check(press("DebugSpawnStop"), "the debug menu has a Visitors tab")
	await frames(20)
	check(people() == before + 10, "ten people at the stop: %d" % people())
	# A new park flies its arrival clip first: wait for the park camera.
	for i in 6000:
		if root.get_camera_3d() == park: break
		await process_frame
	check(root.get_camera_3d() == park, "the park camera is back")
	park.set("_target", Vector3(475, 0, -195))
	await frames(90)
	press("DebugSpawnView")
	await frames(20)
	check(people() == before + 20, "ten more in view: %d" % people())
	if out != "":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/%s_debug_spawn.png" % [out, args[0]])
	press("DebugVehicle1")
	await wait_for(func(d): return int(d.split(" ")[1]) >= before + 30, 4000, "the called bus sets ten people down")
	print("DEBUG_VISITORS_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
