# godot4 --path . --script res://tools/test_last_mission.gd   (throwaway XDG_DATA_HOME)
# Mission 17 reads the shares held and the awards won.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func run():
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "arabian", true)
	seen.set_value("campaign", "mission", 17)
	seen.set_value("campaign", "briefed", 17)
	seen.set_value("campaign", "shares", 14300)
	for award in 6: seen.set_value("awards", str(award), true)
	seen.set_value("awards", "6", false)
	seen.set_value("awards", "8", true)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	scene.get_node("LevelLoader").LevelName = "arabian"
	root.add_child(scene)
	await create_timer(12.0).timeout
	var missions: Node = root.find_child("ParkMissions", true, false)
	check(missions.SharesOwned == 15300, "every share prize and the initial holding: %d" % missions.SharesOwned)
	check(missions.Awards == 6, "six awards")
	check(missions.HasAward(5) and not missions.HasAward(6) and not missions.HasAward(8), "only earned in-range trophies")
	missions.Complete()
	await create_timer(3.0).timeout
	var end := root.find_children("*", "Control", true, false).filter(func(n):
		var script = n.get_script()
		return script and script.resource_path.ends_with("GameEndScreen.cs"))
	var layers := root.find_children("*", "Node", true, false).filter(func(n):
		var script = n.get_script()
		return script and script.resource_path.ends_with("GameEndScreen.cs"))
	check(end.size() + layers.size() > 0, "passing it ends the game")
	print("LAST_MISSION_TEST failures=", failures)
	quit(1 if failures else 0)
