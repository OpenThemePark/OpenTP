# godot4 --path . --script res://tools/test_obstacle_work.gd -- [/absolute/shots]   (throwaway XDG_DATA_HOME)
# Mission 1: the lake gets its works site on arrival, and clears when the mission is passed.
extends SceneTree
const LAKE := 1703
var failures := 0
var out := ""
var loader: Node
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])
func wait_state(state: String, limit: int) -> bool:
	for i in limit:
		if loader.ObstacleState(LAKE) == state: return true
		await process_frame
	return false
func frames(count: int):
	for i in count: await process_frame
func run():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.set_value("campaign", "mission", 1)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	await create_timer(12.0).timeout
	check(loader.ObstacleState(LAKE) == "standing", "no site before the research: '%s'" % loader.ObstacleState(LAKE))
	var work: Node = root.find_child("ParkMissions", true, false)
	for window in root.find_children("MissionDialog", "", true, false): window.Close()
	work.ForceResearched = true
	check(await wait_state("setting up", 600), "the works site goes up when the research ends")
	await frames(90)
	await shot("setup_playing")
	check(await wait_state("site", 3000), "the site stands, the lake not yet cleared")
	check(loader.OpenExpansions() == 1, "no land opens with the site")
	await frames(150)
	await shot("site")
	var missions := root.find_child("ParkMissions", true, false)
	var dialog := root.find_child("MissionDialog", true, false)
	# The briefing is put away; the park then says the work can start.
	var close: Button = root.find_child("mission_close", true, false)
	if close != null and close.is_visible_in_tree(): close.pressed.emit()
	await frames(5)
	missions.ForceReady = true
	await create_timer(4.0).timeout
	check(missions.AwaitingStart and not dialog.visible, "ready: the advisor says so, no window on its own")
	var tracker: Control = root.find_child("ObjectiveTracker", true, false)
	check(tracker != null, "the objective tracker exists")
	var fold: Button = root.find_child("objective_fold", true, false)
	var open_height := tracker.size.y
	check(open_height > 90, "it lists the conditions (%d px)" % open_height)
	await shot("tracker")
	fold.pressed.emit()
	await create_timer(1.0).timeout
	check(tracker.size.y < 90, "and folds to its title (%d px)" % tracker.size.y)
	fold.pressed.emit()
	await create_timer(1.0).timeout
	await shot("ready")
	dialog.Open()
	await frames(5)
	var activate: Button = root.find_child("mission_activate", true, false)
	check(activate != null and activate.is_visible_in_tree(), "with everything there, the mail offers to clear it")
	check(loader.ObstacleState(LAKE) == "site", "nothing clears on its own")
	root.find_child("mission_details", true, false).pressed.emit()
	await frames(5)
	await shot("assigned")
	activate = root.find_child("mission_activate", true, false)
	activate.pressed.emit()
	await frames(2)
	check(loader.ObstacleState(LAKE) == "solved", "passing the mission clears the lake")
	await frames(120)
	await shot("solving")
	await frames(2400)
	await shot("solved")
	check(loader.OpenExpansions() == 2, "its land opens")
	for window in root.find_children("MissionDialog", "", true, false): window.hide()
	for node in loader.get_node("obstacles").get_children():
		if node.get_meta("dbg_sam_id", 0) == LAKE or str(node.get_meta("dbg_sam_id", "")) == str(LAKE):
			print("standing lake visible ", node.visible)
			check(not node.visible, "the standing lake is gone")
	var park: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	for i in 90:
		park.set("_target", Vector3(380, 0, -170))
		park.set("_zoom", 3.0)
		await process_frame
	await shot("after")
	print("OBSTACLE_WORK_TEST failures=", failures)
	quit(1 if failures else 0)
