# godot4 --path . --script res://tools/test_coaster_save.gd -- <park>
# A hand built track is saved with its ride and stands again after loading.
# Needs a window, an Inc data folder and a throwaway XDG_DATA_HOME.
extends SceneTree
var failures := 0
var loader: Node
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func frames(n: int):
	for i in n: await process_frame
func trains() -> Array:
	return loader.get_children().filter(func(n): return n.has_node("train"))
func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.set_value("campaign", "briefed", 0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await create_timer(9.0).timeout
	var controller: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "").to_lower() == "rocket": id = template.get_meta("dbg_catalog_id")
	loader.BuildOwnTrack = true
	controller.BeginPlacementById(id)
	var builder: Node
	for row in range(30, 90, 3):
		for column in range(30, 110, 3):
			if builder: break
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			await frames(1)
			builder = root.find_child("CoasterBuilder", true, false)
	check(builder != null and preload("res://tools/coaster_loop.gd").new().link(builder), "a track is built")
	check(builder.Finish(), "and linked")
	await frames(10)
	var funds: int = loader.ParkBalance
	var saved: String = loader.CapturePark()
	check('"Track"' in saved and '"Closed": true' in saved, "the save holds the track")
	var pylons := saved.count('"Level":')
	loader.LoadPark(saved)
	await create_timer(12.0).timeout
	check(trains().size() == 1, "one track stands after loading (%d)" % trains().size())
	var again: String = loader.CapturePark()
	check(again.count('"Level":') == pylons and '"Closed": true' in again, "with the same pylons")
	check(loader.ParkBalance == funds, "and nothing is paid twice")
	if trains().size() == 1:
		check(not trains()[0].get_node("train").Running, "its train waits at the station")
	print("FAILURES ", failures)
	quit(failures)
