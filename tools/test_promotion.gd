# godot4 --path . --script res://tools/test_promotion.gd   (throwaway XDG_DATA_HOME)
# Mission 2 waits for the manager's promotion, which the Safety Review challenge brings.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func progress(key: String, fallback):
	var file := ConfigFile.new()
	file.load("user://missions.cfg")
	return file.get_value("campaign", key, fallback)
func run():
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 2)
	seen.set_value("campaign", "briefed", 2)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	await create_timer(9.0).timeout
	var missions: Node = root.find_child("ParkMissions", true, false)
	check(not progress("completed", false), "mission 2 does not pass without the promotion")
	# The park days run by hand until the offer is up, then past the run.
	var day := 0
	while missions.ChallengeStage(14) != 1 and day < 9000:
		day += 10
		missions.StepChallenges(day)
	check(missions.ChallengeStage(14) == 1, "the Safety Review is offered (day %d)" % day)
	check(missions.AcceptChallenge(14), "and accepted")
	for i in 400:
		day += 1
		missions.StepChallenges(day)
		if progress("promotion", 0) > 0: break
	check(progress("promotion", 0) == 2, "winning it makes the player a manager")
	await create_timer(4.0).timeout
	check(missions.AwaitingStart and not progress("completed", false), "mission 2 is then ready to proceed")
	missions.Complete()
	check(progress("completed", false), "and passes")
	print("PROMOTION_TEST failures=", failures)
	quit(1 if failures else 0)
