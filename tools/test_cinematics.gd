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

# A camera of the test's own, to see what stands there.
func look(item: Node, label: String):
	var box := AABB()
	for mesh in item.find_children("*", "MeshInstance3D", true, false):
		var part: AABB = mesh.global_transform * mesh.get_aabb()
		box = part if box.size == Vector3.ZERO else box.merge(part)
	var eye := Camera3D.new()
	root.add_child(eye)
	var centre := box.get_center()
	eye.look_at_from_position(centre + Vector3(0.6, 0.5, 1).normalized() * clampf(box.size.length(), 20, 60) * 1.5, centre)
	eye.make_current()
	for i in 30: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, label.replace(" ", "_")])
	eye.queue_free()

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
	scene.queue_free()
	await create_timer(1.0).timeout
	scene = await enter()
	await create_timer(3.0).timeout
	var gate = scene.get_node("LevelLoader/obstacles/NS2WWgate")
	check(gate.get_meta("obstacle_open", false), "the gate stands open after a reload")
	check(camera() != "ClipCamera", "without its shot")
	if out != "":
		await look(gate, "gate after reload")
	print("FAILURES ", failures)
	quit(failures)
