# Godot .NET --fixed-fps 30 --script res://tools/test_research.gd -- science [/absolute/shots]
# A research lab, a scientist and a project from the lab window, then a training room and an
# employee sent to it. Needs a window (use a virtual display).
extends "res://tools/test_visitors.gd"

func click_tile(x: int, y: int):
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)
	await super(x, y)

func attractions() -> int:
	return loader.get_node("placed_objects").get_child_count() if loader.has_node("placed_objects") else 0

# Puts one object of this archive against the path, trying the tiles around it.
func build(wad: String) -> bool:
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "").to_lower() == wad.to_lower(): id = template.get_meta("dbg_catalog_id")
	if id == "": return false
	var before := attractions()
	# Against the path, on either side of it.
	for row in [30, 43, 29, 42]:
		for column in range(47, 70, 2):
			controller.BeginPlacementById(id)
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			await frames(2)
			if attractions() > before:
				await frames(10)
				if true:
					print("  ", wad, " built at ", row, ",", column)
					controller.SetTool(0)
					return true
				before = attractions()
	controller.SetTool(0)
	return false

func press(control: Control):
	var at: Vector2 = control.get_global_transform_with_canvas() * (control.size / 2.0)
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(3)
	for pressed in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = pressed
		button.position = at
		root.push_input(button, true)
		await frames(2)

func hire(role: String, tile: Vector2i) -> bool:
	for button in root.find_children("*", "TextureButton", true, false):
		if button.tooltip_text == "Staff": button.pressed.emit()
	await frames(5)
	for button in root.find_children("*", "Button", true, false):
		if button.text == "Hire Staff" and button.is_visible_in_tree(): button.pressed.emit()
	await frames(15)
	var dialog: Control = root.find_child("HireStaff", true, false)
	await press(dialog.find_child(role, true, false))
	await frames(8)
	var tree: Tree = dialog.find_child("Candidates", true, false)
	var item := tree.get_root().get_first_child() if tree.get_root() else null
	print("    hire ", role, " open ", dialog.is_visible_in_tree(), " candidate ", item.get_text(0) if item else "none")
	if item == null: return false
	item.select(0)
	await frames(3)
	await press(dialog.find_child("Hire", true, false))
	await frames(5)
	print("    after Hire, dialog open ", dialog.is_visible_in_tree())
	var holder = loader.get_node_or_null("park_staff")
	var before := 0 if holder == null else holder.get_child_count()
	# On the player's path, where an employee can walk from: far end first, away from the rooms.
	var tiles := loader.find_children("*", "MeshInstance3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x")) \
		.map(func(n): return Vector2i(n.get_meta("dbg_path_map_x"), n.get_meta("dbg_path_map_y"))) \
		.filter(func(v): return v.x >= 30 and v.x <= 36 and v.y >= 50)
	for tile_on_path in tiles:
		controller.HandleStaffPlacementClick(tile_on_path)
		holder = loader.get_node_or_null("park_staff")
		if holder != null and holder.get_child_count() > before: return true
	print("    no path tile accepted among ", tiles.size())
	return false

func count(words: String) -> int:
	return int(describe().get_slice(words + " ", 1).get_slice(" ", 0))

# Tries spots along the path until the room stands against it.
func room(wad: String, counted: String) -> bool:
	for attempt in 12:
		if not await build(wad): return false
		await frames(20)
		if count(counted) > 0: return true
	return false

func escape():
	for pressed in [true, false]:
		var key := InputEventKey.new()
		key.keycode = KEY_ESCAPE
		key.pressed = pressed
		root.push_input(key, true)
		await frames(2)

func open_window(menu: String, entry: String):
	for button in root.find_children("*", "TextureButton", true, false):
		if button.tooltip_text == menu: button.pressed.emit()
	await frames(5)
	for button in root.find_children("*", "Button", true, false):
		if button.text == entry and button.is_visible_in_tree(): button.pressed.emit()
	await frames(20)

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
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
	controller.SetTool(1)
	for run in [[47, 19, 47, 27], [47, 27, 56, 27]]:
		await click_tile(run[0], run[1])
		await click_tile(run[2], run[3])
	controller.SetTool(0)
	await frames(10)

	check(await room("resrch", "labs"), "a research lab against the path")
	check(await hire("Researcher", Vector2i(31, 50)), "a scientist is hired")
	await wait_for(func(d): return "Researcher:Working" in d, 6000, "the scientist reaches the lab")
	await open_window("Attract", "Research Lab")
	await shot("%s_research_1_empty" % args[0])
	var dialog: Node = root.find_child("ResearchStatus", true, false)
	while dialog and not (dialog.get_script() and dialog.get_script().resource_path.ends_with("IncResearchLabDialog.cs")):
		dialog = dialog.get_parent()
	check(dialog != null, "the Research Lab window opens")
	var buttons := dialog.find_children("*", "Control", true, false).filter(func(n): return n.has_signal("Pressed") and n.is_visible_in_tree())
	for button in buttons:
		if root.find_child("ResearchChoices", true, false) == null:
			button.emit_signal("Pressed")
			await frames(5)
	var choices: PopupMenu = root.find_child("ResearchChoices", true, false)
	print("    buttons ", buttons.size(), " choices ", choices != null)
	check(choices != null and choices.item_count > 0, "Start New Project lists what is left")
	if choices:
		await shot("%s_research_2_choices" % args[0])
		print("    first choices: ", choices.get_item_text(0), " / ", choices.get_item_text(1))
		choices.index_pressed.emit(0)
		choices.hide()
	var money := count("cash")
	await wait_for(func(_d): return count("research") > 0, 3000, "the project advances")
	await frames(400)
	await shot("%s_research_3_running" % args[0])
	check(count("cash") < money, "research is paid for")
	await escape()

	var built := await room("train_rm", "schools")
	print("    ", describe().get_slice("| labs", 1))
	check(built or count("schools") > 0, "a training room against the path")
	check(await hire("Handyman", Vector2i(31, 54)), "a cleaner is hired")
	await open_window("Staff", "Train Staff")
	await shot("%s_training" % args[0])
	print("RESEARCH_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
