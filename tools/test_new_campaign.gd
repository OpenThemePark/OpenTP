# godot4 --path . --script res://tools/test_new_campaign.gd   (throwaway XDG_DATA_HOME)
# A new player of the personnel file starts at the first mission, whatever was saved before.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func run():
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 5)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "wIntro"
	root.add_child(scene)
	# The miniature only turns once the intro has ended.
	await create_timer(45.0).timeout
	var file: Node = root.find_child("IncPersonnelFileDialog", true, false)
	if file == null:
		for node in root.find_children("*", "Control", true, false):
			var script = node.get_script()
			if script and script.resource_path.ends_with("IncPersonnelFileDialog.cs"): file = node
	check(file != null, "the personnel file exists")
	if file:
		file.Open(null)
		await create_timer(1.0).timeout
		var name: LineEdit = file.find_child("PlayerName", true, false)
		for i in 4:
			if name.visible: break
			(file.find_child("Profile%d" % i, true, false) as Button).pressed.emit()
			await create_timer(0.2).timeout
		name.text = "Tester"
		name.text_changed.emit("Tester")
		name.text_submitted.emit("Tester")
		var out := OS.get_cmdline_user_args()
		await create_timer(1.0).timeout
		check(root.find_child("TravelFade", true, false) != null, "the miniature turns before the park")
		if out.size() > 0:
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/travel.png" % out[0])
		await create_timer(9.0).timeout
		check(root.find_child("TravelFade", true, false) == null, "and the fade is gone")
		check(loader.CurrentLevel == "science", "in the science park")
		var missions = root.find_child("ParkMissions", true, false)
		check(missions.Number == 0 and not missions.Completed, "the new player is at the first mission")
		# The arrival flight comes before the briefing. An older sidecar belongs to
		# the previous session and must survive the new player's first briefing.
		for i in 300:
			if root.find_child("MissionDialog", true, false).is_visible_in_tree(): break
			await create_timer(0.5).timeout
		var snapshot = JSON.parse_string(loader.CapturePark())
		check(snapshot.Campaign.any(func(v): return v.Section == "campaign" and v.Key == "briefed" and v.Value == 0), "and is briefed on it")
		var previous := ConfigFile.new()
		check(previous.load("user://missions.cfg") == OK and previous.get_value("campaign", "mission", -1) == 5, "old sidecar preserved")
	print("NEW_CAMPAIGN_TEST failures=", failures)
	quit(1 if failures else 0)
