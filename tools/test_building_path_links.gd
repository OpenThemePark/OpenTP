# Inc, isolated copy of the Arabian campaign save at turn 22165 (K).
# Godot .NET --fixed-fps 30 --script res://tools/test_building_path_links.gd -- /absolute/output
# Set OPENTPI_EXPECT_UNLINKED=1 only to verify the baseline on the older build.
extends "res://tools/test_campaign_replay.gd"

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"), "campaign"): return
	if not await use(control("tile1"), "Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button([player]), player): return
	if not await use(control("EnterGame"), "resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return

	var park = JSON.parse_string(loader.CapturePark())
	var expected = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/arabian/Arabian.otpsave"))
	if expected == null or expected.Turn != 22165: return stop("requires Arabian K at turn 22165")
	for field in ["Turn", "Account", "Campaign", "Paths", "Objects", "Staff", "GateOpenRequested", "VisitorState"]:
		if park[field] != expected[field]: return stop("T0 Arabian " + field)
	await frames(120)

	# Arabian.tct PathTex: 0 squ1, 1 end1, 2 str1, 4 tju1, 9 cnr1.
	# Each isolated room stub must open toward +row. Shop doors on
	# the through path add a third arm. Tiles by walls stay straight.
	var baseline := OS.get_environment("OPENTPI_EXPECT_UNLINKED") == "1"
	var checks := [
		[26, 51, "an_end1", 2, "an_squ1", 0],
		[26, 44, "an_end1", 2, "an_squ1", 0],
		[30, 45, "an_tju1", 1, "an_str1", 1],
		[30, 50, "an_tju1", 1, "an_str1", 1],
		[30, 43, "an_tju1", 1, "an_str1", 1],
		[30, 52, "an_cnr1", 2, "an_end1", 3],
		[30, 44, "an_str1", 1, "an_str1", 1],
		[30, 49, "an_str1", 1, "an_str1", 1],
		[30, 51, "an_str1", 1, "an_str1", 1],
	]
	var invalid := 0
	for entry in checks:
		var tile = loader.find_child("path_%d_%d_*" % [entry[0], entry[1]], true, false)
		var texture := "" if not tile else str(tile.get_meta("dbg_path_texture_suffix", "")).to_lower()
		var turns := -1 if not tile else int(tile.get_meta("dbg_path_rotation_turns", -1))
		var slot := 4 if baseline else 2
		print("DOOR_PATH ", entry[0], ",", entry[1], " ", texture, " ", turns, " expected ", entry[slot], " ", entry[slot + 1])
		if texture != entry[slot] or turns != entry[slot + 1]: invalid += 1

	var cam := Camera3D.new()
	loader.add_child(cam)
	cam.fov = 52
	cam.make_current()
	for shot_data in [["train", Vector3(450,4,-245), Vector3(-19,13,48)], ["lab", Vector3(515,4,-245), Vector3(18,13,50)]]:
		cam.position = shot_data[1] + shot_data[2]
		cam.look_at(loader.to_global(shot_data[1]))
		await frames(2)
		shot(shot_data[0])
	print("DOOR_PATH baseline=", baseline, " checks=", checks.size(), " failures=", invalid)
	quit(1 if invalid else 0)
