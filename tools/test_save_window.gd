# Godot .NET --fixed-fps 30 --script res://tools/test_save_window.gd -- [/absolute/shots]
# The save window writes a free play park into its own tab, loads it back and deletes it,
# then keeps campaign saves in the other tab. Needs a virtual display and a throwaway
# XDG_DATA_HOME, since it writes into user://saves.
extends SceneTree

var loader: Node
var out := ""
var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func menu() -> Node:
	return root.find_children("*", "CanvasLayer", true, false).filter(func(n): return n.has_method("OpenGameMenu"))[0]

func window() -> Control:
	return root.find_child("SaveWindow", true, false)

func part(name: String) -> Node:
	return window().find_child(name, true, false)

func open(label: String):
	menu().call("OpenGameMenu")
	await frames(5)
	var button = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.text == label)
	if button.is_empty():
		check(false, "pause menu has " + label)
		return
	button[0].pressed.emit()
	await frames(20)

func rows() -> Array:
	var found := []
	var item: TreeItem = part("Saves").get_root().get_first_child()
	while item:
		found.append(item)
		item = item.get_next()
	return found

func pick(index: int):
	rows()[index].select(0)
	await frames(5)

func placed() -> int:
	return loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint") and not n.is_queued_for_deletion()).size()

func start():
	var args = OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var french := false
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.set("LevelName", "science")
	loader.set("PreloadCatalog", true)
	root.add_child(scene)
	await frames(90)
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == "bellows": id = template.get_meta("dbg_catalog_id")
	var ride: Node3D = null
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			ride = loader.PlaceCatalogObjectAtTileById(id, row, column)
			if ride: break
		if ride: break
	check(ride != null, "ride placed")
	await frames(30)
	var objects := placed()

	menu().call("OpenGameMenu")
	await frames(5)
	french = not root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.text == "Sauvegarder").is_empty()
	var save_label := "Sauvegarder" if french else "Save"
	var load_label := "Charger" if french else "Load"

	await open(save_label)
	check(window().visible and rows().is_empty(), "the free tab starts empty")
	part("SaveName").text = "Mon parc"
	part("SaveName").text_changed.emit("Mon parc")
	part("CampaignTab").pressed.emit()
	await frames(5)
	check(part("Okay").disabled, "a free park is not saved in the campaign tab")
	part("FreeTab").pressed.emit()
	await frames(5)
	part("Okay").pressed.emit()
	await frames(20)
	var path := OS.get_user_data_dir() + "/saves/_free/science/Mon parc.otpsave"
	check(FileAccess.file_exists(path) and not window().visible and not paused, "free save written")

	await open(save_label)
	check(rows().size() == 1, "listed in the free tab")
	await pick(0)
	check(part("SaveName").text == "Mon parc", "a picked row gives its name")
	await shot("save_window")
	part("Okay").pressed.emit()
	await frames(10)
	check(part("Confirm").visible, "replacing asks first")
	part("Confirm").get_ok_button().pressed.emit()
	await frames(20)

	loader.call("Reload", "science")
	await frames(90)
	check(placed() < objects, "a fresh park has no ride (%d / %d)" % [placed(), objects])
	await open(load_label)
	await pick(0)
	await shot("load_window")
	part("Okay").pressed.emit()
	await frames(150)
	check(placed() == objects and not paused, "the park loads back (%d / %d)" % [placed(), objects])

	await open(load_label)
	part("CampaignTab").pressed.emit()
	await frames(5)
	check(rows().is_empty(), "free saves stay out of the campaign tab")
	part("FreeTab").pressed.emit()
	await frames(5)
	await pick(0)
	part("Delete").pressed.emit()
	await frames(10)
	part("Confirm").get_ok_button().pressed.emit()
	await frames(10)
	check(rows().is_empty() and not FileAccess.file_exists(path), "the bomb deletes the save")
	part("Cancel").pressed.emit()
	await frames(5)
	check(not window().visible and paused, "cancel returns to the pause menu")

	# A park reached through the lobby is a campaign park.
	paused = false
	loader.call("Reload", "lobby")
	await frames(90)
	loader.call("Reload", "science")
	await frames(90)
	await open(save_label)
	part("Okay").pressed.emit()
	await frames(20)
	var found := DirAccess.get_directories_at(OS.get_user_data_dir() + "/saves")
	check("OpenTP" in found, "campaign save goes to the player's folder %s" % str(found))
	await open(load_label)
	check(rows().size() == 1, "listed in the campaign tab")
	await shot("campaign_tab")
	print("FAILURES %d" % failures)
	quit(1 if failures else 0)
