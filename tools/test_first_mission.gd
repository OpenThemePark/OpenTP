# godot4 --path . --script res://tools/test_first_mission.gd -- [/absolute/shots]   (throwaway XDG_DATA_HOME)
# Mission 0: visitors are its only condition; Proceed then films the park opening up.
extends SceneTree
var failures := 0
var out := ""
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])
func run():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 0)
	seen.set_value("campaign", "briefed", 0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	await create_timer(9.0).timeout
	var missions: Node = root.find_child("ParkMissions", true, false)
	var dialog = root.find_child("MissionDialog", true, false)
	await shot("m0_before")
	missions.ForceReady = true
	await create_timer(3.0).timeout
	check(missions.AwaitingStart, "met: nothing opens on its own")
	dialog.Open()
	await create_timer(1.0).timeout
	var proceed: Button = root.find_child("mission_activate", true, false)
	check(proceed != null and proceed.is_visible_in_tree(), "the mail offers to proceed")
	await shot("m0_proceed")
	proceed.pressed.emit()
	await create_timer(2.0).timeout
	check(loader.ObstacleState(1700) == "solved", "Proceed opens the park's fence: '%s'" % loader.ObstacleState(1700))
	await shot("m0_cinematic")
	check(loader.OpenExpansions() == 0, "no land opens while the gates are filmed")
	for i in 600:
		if loader.OpenExpansions() == 1: break
		await create_timer(0.2).timeout
	check(loader.OpenExpansions() == 1, "it opens once the shot is over")
	await create_timer(2.0).timeout
	await shot("m0_after")
	print("FIRST_MISSION_TEST failures=", failures)
	quit(1 if failures else 0)
