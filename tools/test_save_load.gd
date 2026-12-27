# Godot .NET --fixed-fps 30 --script res://tools/test_save_load.gd -- [/absolute/shots]
# wIntro's personnel file loads an original TPWS, the pause menu writes an OpenTP save, and
# that save loads back the same park. Needs a window (use a virtual display) and a throwaway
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
	# Look at what the save had built.
	var built = loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint"))
	var camera = loader.get_parent().get_node_or_null("Camera")
	if camera != null and not built.is_empty():
		var middle := Vector3.ZERO
		for node in built: middle += node.global_position
		# A pointer left in a corner scrolls the park away.
		root.warp_mouse(Vector2(640, 360))
		await frames(5)
		camera.call("FocusOn", middle / built.size())
		for i in 3: camera.call("ZoomOutStep")
		await frames(60)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func dialog() -> Control:
	return root.find_child("PersonnelFile", true, false)

func wait_level(name: String):
	for i in 1800:
		await process_frame
		if loader.CurrentLevel == name: break
	await frames(90)

func saves() -> PopupMenu:
	return dialog().find_child("SaveList", true, false)

# Opens the profile's tab and picks the first listed save containing `text`.
func load_save(profile: int, text: String) -> bool:
	# The tab is found by player name: the install's own profiles move the slots.
	for i in 4:
		var tab = dialog().find_child("Profile%d" % i, true, false)
		if tab.text == "OpenTP": profile = i
	dialog().find_child("Profile%d" % profile, true, false).pressed.emit()
	await frames(10)
	var list := saves()
	for i in list.item_count:
		if list.get_item_text(i).to_lower().begins_with(text.to_lower()):
			list.index_pressed.emit(i)
			list.hide()  # a real click closes the popup, which otherwise holds the camera
			return true
	for i in list.item_count: print("     listed: ", list.get_item_text(i))
	return false

func count(holder_name: String) -> int:
	var holder = loader.get_node_or_null(holder_name)
	return 0 if holder == null else holder.get_children().filter(func(n): return not n.is_queued_for_deletion()).size()

func placed() -> int:
	return loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint") and not n.is_queued_for_deletion()).size()

func own_saves(dir: String) -> Array:
	var found := []
	var access := DirAccess.open(dir)
	if access == null: return found
	for sub in access.get_directories(): found.append_array(own_saves(dir + "/" + sub))
	for file in access.get_files():
		if file.ends_with(".otpsave"): found.append(dir + "/" + file)
	return found

func confirm_save(name: String):
	await frames(20)
	var window = root.find_child("SaveWindow", true, false)
	var field: LineEdit = window.find_child("SaveName", true, false)
	field.text = name
	field.text_changed.emit(name)
	window.find_child("Okay", true, false).pressed.emit()
	await frames(30)

func start():
	var args = OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.set("LevelName", "wIntro")
	root.add_child(scene)
	await wait_level("wIntro")
	var menu = root.find_children("*", "CanvasLayer", true, false).filter(func(n): return n.has_method("OpenGameMenu"))[0]
	# The intro opens the personnel file by itself only after its speech.
	menu.call("OpenGameMenu")
	await frames(5)
	var button = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.text in ["Load", "Charger"])
	button[0].pressed.emit()
	await frames(30)
	check(dialog().visible, "personnel file opens in wIntro")

	# Optional separate run against a copied pre-v2 park. Never write into that profile.
	if args.size() > 1 and args[0] == "legacy":
		out = args[1]
		var files := own_saves(OS.get_user_data_dir() + "/saves")
		if files.size() != 1:
			quit(1)
			return
		var bytes := FileAccess.get_file_as_string(files[0])
		var old = JSON.parse_string(bytes)
		check(old.Version == 1, "version 1 witness")
		check(await load_save(1, files[0].get_file().get_basename()), "legacy park listed")
		await wait_level("science")
		await shot("legacy")
		var now = JSON.parse_string(loader.CapturePark())
		check(now.Level == old.Level and now.Turn >= old.Turn, "same park and calendar")
		check(now.Objects.size() == old.Objects.size() and now.Paths.size() == old.Paths.size(), "legacy objects and paths")
		check(now.Staff.size() == old.Staff.size(), "legacy staff")
		check(FileAccess.get_file_as_string(files[0]) == bytes, "legacy file unchanged")
		print("FAILURES %d" % failures)
		quit(1 if failures else 0)
		return
	# Profile tab 1 is 2OpenTP (slot = folder prefix).
	check(await load_save(1, "autosave"), "original autosave listed")
	await wait_level("science")
	await shot("loaded-tpws")
	var objects := placed()
	var staff := count("park_staff")
	print("     objects %d, staff %d" % [objects, staff])
	check(objects >= 10, "original objects restored")
	check(staff == 5, "original staff restored")

	var data := OS.get_user_data_dir()
	menu = root.find_children("*", "CanvasLayer", true, false).filter(func(n): return n.has_method("OpenGameMenu"))[0]
	menu.call("OpenGameMenu")
	await frames(5)
	var save = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.text.to_lower().replace("\n", " ") in ["save game", "sauvegarder jeu", "sauvegarder partie", "sauvegarder"])
	if save.is_empty():
		save = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and ("save" in b.text.to_lower() or "sauve" in b.text.to_lower()))
	save[0].pressed.emit()
	await confirm_save("first")
	var written := own_saves(data + "/saves")
	check(written.size() == 1, "OpenTP save written")
	if written.is_empty():
		quit(1)
		return
	var first: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(written[0]))

	loader.call("Reload", "wIntro")
	await wait_level("wIntro")
	menu.call("OpenGameMenu")
	await frames(5)
	button = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.text in ["Load", "Charger"])
	button[0].pressed.emit()
	await frames(30)
	check(await load_save(1, written[0].get_file().get_basename()), "OpenTP save listed")
	await wait_level("science")
	await shot("loaded-otpsave")
	check(placed() == objects, "same object count (%d)" % placed())
	check(count("park_staff") == staff, "same staff count")

	# Saving the reloaded park gives the same content.
	await create_timer(1.1).timeout
	menu = root.find_children("*", "CanvasLayer", true, false).filter(func(n): return n.has_method("OpenGameMenu"))[0]
	menu.call("OpenGameMenu")
	await frames(5)
	save = root.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and ("save" in b.text.to_lower() or "sauve" in b.text.to_lower()))
	save[0].pressed.emit()
	await confirm_save("second")
	written = own_saves(data + "/saves")
	written.sort()
	check(written.size() == 2, "second save written")
	if written.size() == 2:
		var second: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(written[1]))
		check(first.Account.AdmissionFee == second.Account.AdmissionFee, "admission fee unchanged")
		check(first.Level == second.Level, "Level unchanged")
		# Time ran between these writes. Check the roster here and the complete
		# in-flight duties at the exact reload turn in test_campaign_replay.
		var roster := func(park):
			var workers = park.Staff.duplicate(true)
			for worker in workers: worker.erase("Duty")
			return workers
		check(roster.call(first) == roster.call(second), "staff roster unchanged")
		check(first["Paths"].size() == second["Paths"].size(), "paths unchanged (%d / %d)" % [first["Paths"].size(), second["Paths"].size()])
		check(first["Objects"].size() == second["Objects"].size(), "objects unchanged (%d / %d)" % [first["Objects"].size(), second["Objects"].size()])
		var queued := func(d): return d["Objects"].filter(func(o): return not o["Queue"].is_empty()).size()
		check(queued.call(first) == queued.call(second) and queued.call(first) > 0, "queues unchanged (%d)" % queued.call(second))
	print("FAILURES %d" % failures)
	quit(1 if failures else 0)
