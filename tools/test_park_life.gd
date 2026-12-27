# Godot .NET --fixed-fps 30 --script res://tools/test_park_life.gd -- science [/absolute/shots]
# Shops, a toilet and employees in a real park: visitors pay and buy, employees walk about.
# Needs a window (use a virtual display).
extends "res://tools/test_visitors.gd"

func click_tile(x: int, y: int):
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(2)
	await super(x, y)

# Place on the north edge of the path. Compare registered services rather
# than all placed objects, which include bins and buildings without counters.
func build(wad: String) -> bool:
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "").to_lower() == wad.to_lower(): id = template.get_meta("dbg_catalog_id")
	if id == "": return false
	var before := describe().count("| ride ")
	for column in range(47, 62):
		if not controller.BeginPlacementById(id): return false
		controller.HandleObjectPlacementClick(Vector2i(30, column))
		await frames(12)
		controller.SetTool(0)
		if describe().count("| ride ") > before:
			print("  ", wad, " built at 30,", column)
			return true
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
	var staff = root.find_child("giz_staff", true, false)
	if not staff or not staff.is_visible_in_tree(): return false
	await press(staff)
	await frames(5)
	var items = root.find_child("ToolbarPopup", true, false).find_children("*", "Button", true, false)
	if items.is_empty(): return false
	await press(items[0])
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
	# The first tile the park accepts near the path.
	for row in range(tile.x, tile.x + 12):
		for column in range(tile.y - 4, tile.y + 8):
			controller.HandleStaffPlacementClick(Vector2i(row, column))
			holder = loader.get_node_or_null("park_staff")
			if holder != null and holder.get_child_count() > before: return true
	return false

func used() -> int:
	var total := 0
	for part in describe().split(" used ").slice(1):
		total += int(part.get_slice(" ", 0))
	return total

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
	if park: await wait_for_park()
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	check(click(gates, "Open"), "the gates open")
	check(click(gates, "Edit entrance"), "the entrance screen opens")
	await frames(5)
	root.find_child("Entrance", true, false).find_child("Price", true, false).value = 10
	root.find_child("Entrance", true, false).hide()
	controller.SetTool(1)
	# An orthogonal stroke uses (map column, map row) here.
	for point in [Vector2i(23,47), Vector2i(31,47), Vector2i(31,47), Vector2i(31,61)]:
		controller.HandlePathClick(point, false)
	controller.SetTool(0)
	await frames(10)

	print("  before building: ", describe())
	check(await build("drinks"), "a drinks shop against the path")
	check(await build("floss"), "a candyfloss shop against the path")
	check(await build("fToilet") or await build("mToilet"), "a toilet against the path")
	for role in ["Handyman", "Mechanic", "Guard"]:
		check(await hire(role, Vector2i(31, 50)), "a %s is hired" % role)
	await frames(30)
	check("Handyman:" in describe(), "the employees are in the park: " + describe().get_slice("| litter", 1))
	await look(52, 29, "%s_life_0_built" % args[0])
	await wait_for(func(_d): return used() > 0, 20000, "a visitor buys or uses something")
	print("  ", describe())
	await look(52, 29, "%s_life_1_used" % args[0])
	await wait_for(func(_d): return used() > 5, 20000, "trade goes on")
	print("  ", describe())
	await look(50, 28, "%s_life_2_later" % args[0])
	print("PARK_LIFE_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
