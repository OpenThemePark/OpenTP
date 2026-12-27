# godot4 --path . --script res://tools/test_land_expansion.gd   (use a throwaway XDG_DATA_HOME)
# The park opens the land of completed missions, on arrival and as a mission is passed.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
var loader: Node
func run():
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 1)
	seen.set_value("campaign", "briefed", 1)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	await create_timer(9.0).timeout
	var before: int = loader.OpenExpansions()
	check(before == 1, "arriving at mission 1, the land of mission 0 is open (%d)" % before)
	var missions: Node = root.find_child("ParkMissions", true, false)
	missions.Complete()
	# The land lights up once the clearing has been filmed.
	for i in 600:
		if loader.OpenExpansions() == 2: break
		await create_timer(0.2).timeout
	var after: int = loader.OpenExpansions()
	check(after == 2, "passing mission 1 opens its land (%d)" % after)
	print("LAND_EXPANSION_TEST failures=", failures)
	quit(1 if failures else 0)
