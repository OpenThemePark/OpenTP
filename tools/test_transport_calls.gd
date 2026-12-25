# Godot .NET --headless --fixed-fps 30 --script res://tools/test_transport_calls.gd -- [park of either game]
# No transport shows until the arrival calls one; a small first load comes by bus, which
# leaves the park again.
extends SceneTree

var failures := 0

func _initialize(): start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func start():
	DirAccess.remove_absolute("user://missions.cfg")
	var args = OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0] if args.size() > 0 else "science"
	root.add_child(scene)
	for i in 30: await process_frame
	var vehicles := {}
	for name in ["bus", "heli", "mono", "seaplane", "ferry"]:
		var item = loader.get_node_or_null("features/" + name)
		if item: vehicles[name] = item
	var shown := func() -> Array: return vehicles.keys().filter(func(n): return vehicles[n].visible)
	check(shown.call().is_empty(), "no transport before a call %s" % [shown.call()])
	var seen := {}
	var came := -1.0
	var left := -1.0
	for frame in 30 * 600:
		await process_frame
		var now: Array = shown.call()
		check_one(now)
		for name in now: seen[name] = true
		if came < 0 and not now.is_empty(): came = frame / 30.0
		if came >= 0 and now.is_empty():
			left = frame / 30.0
			break
	check(came >= 0, "a transport is called after %.0f s" % came)
	check(seen.keys() == ["bus"], "the first load comes by bus %s" % [seen.keys()])
	check(left >= 0, "and leaves after %.0f s" % left)
	# The bigger loads and the way home call the other two.
	var park_visitors = loader.find_child("visitors", true, false)
	for kind in [2, 3]:
		park_visitors.set("_vehicle", 0)
		for vehicle in vehicles.values(): vehicle.visible = false
		park_visitors.call("CallVehicle", kind)
		var names: Array = shown.call()
		var script = vehicles[names[0]].get_node(names[0] + "_rse") if names.size() == 1 else null
		var stopped := false
		for frame in 30 * 60:
			await process_frame
			if script and script.GetVar(1) == 2:
				stopped = true
				break
		check(stopped, "vehicle %d arrives %s" % [kind, names])
	print("FAILURES ", failures)
	quit(failures)

var doubled := false
func check_one(now: Array):
	if now.size() > 1 and not doubled:
		doubled = true
		check(false, "one vehicle at a time %s" % [now])
