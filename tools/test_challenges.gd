# godot4 --path . --script res://tools/test_challenges.gd -- <out dir>   (use a throwaway XDG_DATA_HOME)
# The science park's happiness challenge (13): offered by its latest day, accepted, prepared, run and lost in an empty park.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func button(name: String) -> Button:
	return root.find_child(name, true, false)
func row(title_index: int) -> String:
	var offers: Tree = root.find_child("mission_offers", true, false)
	var item := offers.get_root().get_first_child()
	while item and item.get_metadata(0) != title_index: item = item.get_next()
	return item.get_text(1) if item else ""
func run():
	var out := OS.get_cmdline_user_args()[0]
	DirAccess.remove_absolute("user://missions.cfg")
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 2)
	seen.set_value("campaign", "briefed", 2)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	scene.get_node("LevelLoader").LevelName = "science"
	root.add_child(scene)
	await create_timer(9.0).timeout
	var missions = root.find_child("ParkMissions", true, false)
	check(not missions.AcceptChallenge(13), "nothing to accept at the start")
	# One new offer every twenty days: walk on until this one's turn comes.
	var day := 4501
	while missions.ChallengeStage(13) != 1 and day < 4560:
		missions.StepChallenges(day)
		day += 5
	check(missions.AcceptChallenge(13), "offered by its latest day, then accepted")
	missions.StepChallenges(4600)
	missions.StepChallenges(4601)
	var progress := ConfigFile.new()
	progress.load("user://missions.cfg")
	check(progress.get_value("challenges", "13", true) == false, "lost with too few visitors")
	check(missions.AcceptChallenge(13), "and offered again")
	check(missions.GoldenTickets == 0, "no ticket for a loss")
	print("FAILURES ", failures)
	quit(failures)
