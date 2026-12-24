# Godot .NET --fixed-fps 30 --script res://tools/test_cinematics.gd -- [/absolute/shots]
# The first arrival on a campaign park flies its camera once; completing the last mission
# before a new park opens the gate to it. Needs a window (use a virtual display).
extends SceneTree

var failures := 0
var out := ""

func _initialize(): start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func camera() -> String:
	var current := root.get_camera_3d()
	return current.name if current else ""

# Waits for the scripted camera to show, then reports how long it stayed.
func flight(label: String):
	var seen := false
	for i in 600:
		await process_frame
		if camera() == "ClipCamera":
			seen = true
			break
	check(seen, label)
	if not seen: return
	for i in 90: await process_frame
	if out != "":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/%s.png" % [out, label.replace(" ", "_")])
	for i in 3000:
		if camera() != "ClipCamera": break
		await process_frame
	check(camera() != "ClipCamera", label + " ends")

func enter() -> Node:
	var scene = load("res://scenes/main.tscn").instantiate()
	scene.get_node("LevelLoader").LevelName = "science"
	root.add_child(scene)
	await create_timer(1.0).timeout
	return scene

func start():
	var args = OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	DirAccess.remove_absolute("user://missions.cfg")
	var scene = await enter()
	await flight("the arrival camera flies")
	scene.queue_free()
	await create_timer(1.0).timeout

	# Mission 3 is the last one before the water park.
	var progress := ConfigFile.new()
	progress.load("user://missions.cfg")
	check(progress.get_value("arrivals", "science", false), "the arrival is remembered")
	progress.set_value("campaign", "mission", 2)
	progress.set_value("campaign", "briefed", 2)
	progress.set_value("campaign", "completed", false)
	progress.set_value("campaign", "gate", 2)
	progress.save("user://missions.cfg")
	scene = await enter()
	await flight("the gate to the water park opens")
	progress.load("user://missions.cfg")
	check(progress.get_value("campaign", "gate", -1) == 0, "and only once")
	print("FAILURES ", failures)
	quit(failures)
