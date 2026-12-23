# Godot .NET --fixed-fps 30 --script res://tools/test_weather.gd [-- /absolute/shots]
# Park weather from the debug menu: rain, storm with lightning, snow, clear.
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

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func start():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = "jungle"
	root.add_child(scene)
	# A pointer left in a corner would edge-scroll the park camera.
	Input.warp_mouse(Vector2(640, 360))
	var motion := InputEventMouseMotion.new()
	motion.position = Vector2(640, 360)
	Input.parse_input_event(motion)
	await frames(120)
	var environment: Environment = scene.get_node("WorldEnvironment").environment
	var adjusted := environment.adjustment_enabled
	var button := func(name: String): root.find_child("Weather" + name, true, false).pressed.emit()
	await shot("park_clear")
	for kind in ["Rain", "Storm", "Snow"]:
		button.call(kind)
		var weather = loader.find_child("ParkWeather", false, false)
		check(weather != null, kind + ": the debug menu reaches the park weather")
		await frames(150)
		var fall = weather.find_child("Precipitation*", false, false)
		check(fall.get_child_count() > 0, kind + ": precipitation falls")
		check(environment.adjustment_enabled or kind == "Snow", kind + ": the light changes")
		if kind == "Storm":
			var before: int = weather.Strikes
			for i in 600:
				await process_frame
				if weather.Strikes > before: break
			check(weather.Strikes > before, "storm: lightning strikes by itself")
			await frames(2)
			await shot("park_bolt")
		await shot("park_" + kind.to_lower())
	button.call("Clear")
	await frames(150)
	check(environment.adjustment_enabled == adjusted, "clear: the light is back")
	button.call("Storm")
	await frames(30)
	loader.Reload("science")
	await frames(60)
	check(environment.adjustment_enabled == adjusted and loader.find_child("ParkWeather", false, false) == null, "leaving the park takes its weather along")
	await shot("after")
	print("WEATHER failures=%d" % failures)
	quit(failures)
