# Godot .NET --headless --fixed-fps 30 --script res://tools/test_music.gd -- arabian
# The park music: the first track is from the calm group, tracks follow one another, and a
# skip draws a new one. Audio runs in real time, so this takes about a minute.
extends SceneTree

var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func track(music: Node) -> String:
	var words: PackedStringArray = music.DescribeMusic().split(" ")
	return words[3]

# Waits in real time until the test passes.
func until(test: Callable, seconds: float) -> bool:
	var end := Time.get_ticks_msec() + seconds * 1000
	while Time.get_ticks_msec() < end:
		if test.call(): return true
		await process_frame
	return false

func start():
	var args = OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0] if args.size() else "arabian"
	root.add_child(scene)
	# A lambda copies the locals it captures: it fills an array instead.
	var players: Array[Node] = []
	var found := func():
		for node in root.find_children("*", "Node", true, false):
			if node.has_method("DescribeMusic") and node.DescribeMusic().begins_with("group 1"):
				players.append(node)
				return true
		return false
	check(await until(found, 60), "the park starts on the first group")
	if players.is_empty():
		quit(1)
		return
	var music := players[0]
	print("  ", music.DescribeMusic())
	var first := track(music)
	check(music.DescribeMusic().begins_with("group 1 "), "its group is the calm one: " + first)
	check(await until(func(): return track(music) != first and track(music) != "", 70), "the next track follows on its own")
	print("  ", music.DescribeMusic())
	check(music.DescribeMusic().begins_with("group 1 "), "an empty park stays calm")
	var second := track(music)
	music.NextTrack()
	check(await until(func(): return track(music) != second and track(music) != "", 20), "a skip draws another track")
	print("  ", music.DescribeMusic())
	print("MUSIC_TEST failures=", failures)
	quit(1 if failures else 0)
