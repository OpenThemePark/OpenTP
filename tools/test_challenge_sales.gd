# Godot .NET --fixed-fps 30 --script res://tools/test_challenge_sales.gd -- science [/absolute/shots]
# The hot dog challenge (2): offered once a hot dog shop stands, then counting its sales.
# Needs a window (use a virtual display) and a throwaway XDG_DATA_HOME.
extends "res://tools/test_park_life.gd"

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.set_value("campaign", "mission", 2)
	seen.set_value("campaign", "briefed", 2)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	check(click(gates, "Open"), "the gates open")
	check(click(gates, "Edit entrance"), "the entrance screen opens")
	await frames(5)
	root.find_child("Entrance", true, false).find_child("Price", true, false).value = 10
	root.find_child("Entrance", true, false).hide()
	controller.SetTool(1)
	for run in [[47, 19, 47, 27], [47, 27, 56, 27]]:
		await click_tile(run[0], run[1])
		await click_tile(run[2], run[3])
	controller.SetTool(0)
	await frames(10)
	check(await build("hotdog"), "a hot dog shop against the path")
	var missions = root.find_child("ParkMissions", true, false)
	missions.StepChallenges(4000)
	missions.StepChallenges(4010)
	check(missions.AcceptChallenge(2), "the hot dog challenge is offered and accepted")
	await wait_for(func(_d): return missions.ChallengeValue(2) > 0, 20000, "a sale counts")
	print("  sold ", missions.ChallengeValue(2), " | ", describe().get_slice("| ride ", 1))
	print("CHALLENGE_SALES_TEST failures=", failures)
	quit(1 if failures else 0)
