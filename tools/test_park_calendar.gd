# Godot .NET --fixed-fps 30 --script res://tools/test_park_calendar.gd [-- <park> [/absolute/shots]]
# The park calendar and its HUD date: one day is about 5.7 s, the pause menu stops it and the
# game speed scales it. Screenshots need a window (use a virtual display).
extends SceneTree

const MONTHS := {
	"Jan": 1, "Feb": 2, "Fév": 2, "Mrt": 3, "Mar": 3, "Mär": 3, "Apr": 4, "Avr": 4,
}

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
	for down in [true, false]:
		var key := InputEventKey.new()
		key.keycode = code
		key.pressed = down
		root.push_input(key, true)
		await frames(2)

func shot(name: String):
	if out == "" or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func date() -> String:
	var label = root.find_child("Date", true, false)
	return label.Text if label != null else ""

# Days since 2000-01-01 for a "day.month.yy" label of the first months.
func day_number() -> int:
	var parts := date().split(".")
	if parts.size() != 3 or not MONTHS.has(parts[1]): return -1
	var before := [0, 31, 60, 91]
	return before[MONTHS[parts[1]] - 1] + int(parts[0]) - 1

func start():
	var args := OS.get_cmdline_user_args()
	var park: String = args[0] if args.size() > 0 else "science"
	out = args[1] if args.size() > 1 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = park
	root.add_child(scene)
	await frames(30)
	check(date() == "1.Jan.00", "%s opens on 1.Jan.00 (%s)" % [park, date()])
	await shot(park + "_date_opening")

	# 23.04 turns of 248 ms make a day: 171 frames at 30 fps.
	var before := day_number()
	await frames(342)
	var normal := day_number() - before
	check(normal >= 1 and normal <= 3, "about two days pass in 342 frames (%d)" % normal)

	# Escape first dismisses the mission briefing if it still owns the
	# keyboard. Wait for the playable camera and close the mail first.
	for i in 1500:
		var dismiss = root.find_child("mission_dismiss", true, false)
		if dismiss and dismiss.is_visible_in_tree():
			dismiss.pressed.emit()
			await frames(8)
			break
		await frames(1)
	await press(KEY_ESCAPE)
	check(paused, "escape pauses the game")
	var frozen := date()
	await frames(400)
	check(date() == frozen, "the date stands still while paused (%s -> %s)" % [frozen, date()])
	await press(KEY_ESCAPE)
	check(not paused, "escape resumes the game")

	Engine.time_scale = 2.0
	before = day_number()
	await frames(342)
	var double := day_number() - before
	check(double >= 3 and double <= 5, "double speed passes about four days (%d)" % double)

	Engine.time_scale = 16.0
	var steps := 0
	while steps < 900 and date().split(".")[1] == "Jan":
		await process_frame
		steps += 1
	var parts := date().split(".")
	check(parts[1] != "Jan" and int(parts[0]) <= 3 and parts[2] == "00", "January is followed by February (%s)" % date())
	Engine.time_scale = 1.0
	await shot(park + "_date_february")

	loader.Reload(park)
	await frames(30)
	check(date() == "1.Jan.00", "a reload opens the park on 1.Jan.00 again (%s)" % date())

	loader.Reload("lobby")
	await frames(120)
	var label = root.find_child("Date", true, false)
	check(label == null or not label.is_visible_in_tree(), "the lobby shows no date")

	print("PARK_CALENDAR failures=", failures)
	quit(1 if failures > 0 else 0)
