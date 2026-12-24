# Godot .NET --fixed-fps 30 --script res://tools/test_park_windows.gd -- science [/absolute/shots]
# Every management window from the bottom bar, then staff fire and patrol, a loan taken and
# repaid, and the map. Needs a window (use a virtual display).
extends "res://tools/test_park_staff.gd"

# Menu (bottom bar tooltip), entry, window title expected to show, screenshot name.
const SCREENS := [
	["Attract", "Attraction Finance Controls", "attraction_finance"],
	["Staff", "Train Staff", "training"],
	["Staff", "Staff Finance Controls", "staff_wages"],
	["Visitors", "Visitor Statistics", "visitor_statistics"],
	["Finance", "Financial Statistics", "finance_statistics"],
	["Finance", "Share Portfolio", "shares"],
	["Park", "Park Gates", "park_gates"],
	["Park", "Park Statistics", "park_statistics"],
	["Park", "Challenges", "challenges"],
	["Maps", "Park Map", "park_map"],
	["Maps", "Overview Map", "overview_map"],
	["Attract", "Research Lab", "research_lab"],
]

func menu(gizmo: String, entry: String):
	for button in root.find_children("*", "TextureButton", true, false):
		if button.tooltip_text == gizmo: button.pressed.emit()
	await frames(5)
	for button in root.find_children("*", "Button", true, false):
		if button.text == entry and button.is_visible_in_tree():
			check(not button.disabled, "%s is wired" % entry)
			button.pressed.emit()
			break
	await frames(20)

func named(node_name: String) -> Node:
	var found := root.find_children(node_name, "", true, false).filter(func(n): return not n.is_queued_for_deletion() and n.is_visible_in_tree())
	return found[0] if found.size() > 0 else null

func closes() -> int:
	return root.find_children("Close", "Button", true, false).filter(func(b): return b.is_visible_in_tree()).size()

func items(table: Tree) -> Array:
	return table.get_root().get_children()

func start():
	var args = OS.get_cmdline_user_args()
	var park_name: String = args[0]
	out = args[1] if args.size() > 1 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = park_name
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	# The briefing opens a few seconds after arrival.
	await create_timer(9.0).timeout
	var intro = root.find_child("MissionDialog", true, false)
	check(intro != null and intro.visible, "the briefing opened on arrival")
	await escape()

	# Three employees on the ground to have something to list.
	await open_hire()
	await tab("Guard")
	await hire_first()
	var anchor := Vector2i(-1, -1)
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			controller.HandleStaffPlacementClick(Vector2i(row, column))
			if staff_nodes().size() == 1:
				anchor = Vector2i(row, column)
				break
		if anchor.x >= 0: break
	for role in ["Handyman", "Mechanic"]:
		await open_hire()
		await tab(role)
		await hire_first()
		for step in range(1, 8):
			var had := staff_nodes().size()
			controller.HandleStaffPlacementClick(anchor + Vector2i(0, step))
			if staff_nodes().size() > had: break
	check(staff_nodes().size() == 3, "three employees placed")

	await menu("Staff", "List All Staff")
	var table: Tree = named("Staff")
	check(table != null and items(table).size() == 3, "the staff list shows them")
	check(closes() == 1, "one close button")
	items(table)[0].select(0)
	await frames(10)
	check(named("StaffName") != null and named("Fire") != null, "the card of the chosen employee")
	await shot(park_name + "_staff_list")

	# Patrol area: two corners.
	named("SetPatrol").pressed.emit()
	await frames(10)
	park.set("_target", world(anchor))
	await frames(10)
	await click(anchor + Vector2i(-3, -3))
	root.warp_mouse(park.unproject_position(world(anchor + Vector2i(3, 3))))
	await frames(10)
	await shot(park_name + "_patrol_edit")
	await click(anchor + Vector2i(3, 3))
	await frames(5)
	check(root.find_child("PatrolEditor", true, false) == null, "the second corner closes the editor")
	await menu("Staff", "List All Staff")
	items(named("Staff"))[0].select(0)
	await frames(10)
	check(not named("ClearPatrol").disabled, "the employee has a patrol area")
	await shot(park_name + "_staff_patrol_set")

	# Fire, after the confirmation.
	named("Fire").pressed.emit()
	await frames(5)
	await shot(park_name + "_staff_fire")
	named("ConfirmYes").pressed.emit()
	await frames(20)
	check(items(named("Staff")).size() == 2 and staff_nodes().size() == 2, "the fired employee is gone")
	await escape()
	check(named("Staff") == null and not paused, "escape closes the window without pausing")

	for screen in SCREENS:
		await menu(screen[0], screen[1])
		await frames(10)
		# The mission window names its close button its own way.
		if screen[1] != "Challenges":
			check(closes() == 1, "%s: one close button" % screen[1])
		await shot("%s_%s" % [park_name, screen[2]])
		# Let visitors in, for the lists at the end.
		if screen[1] == "Park Gates":
			named("OpenPark").pressed.emit()
			await frames(10)
		await escape()
		check(closes() == 0 and not paused, "%s closes" % screen[1])

	await menu("Finance", "Loans")
	var loans: Tree = named("Loans")
	check(loans != null and items(loans).size() > 0, "loans are offered")
	var before := money()
	items(loans)[0].select(0)
	await frames(5)
	await shot(park_name + "_loans_available")
	named("TakeLoan").pressed.emit()
	await frames(5)
	named("ConfirmYes").pressed.emit()
	await frames(20)
	check(money() != before, "taking a loan pays it in: %s then %s" % [before, money()])
	named("OutstandingLoans").pressed.emit()
	await frames(20)
	check(items(named("Loans")).size() == 1, "the loan is outstanding")
	await shot(park_name + "_loans_outstanding")
	await escape()

	for wait in 40:
		await menu("Visitors", "List All Visitors")
		if items(named("Visitors")).size() > 0: break
		await escape()
		await create_timer(3.0).timeout
	check(named("Visitors") != null and items(named("Visitors")).size() > 0, "visitors are listed")
	items(named("Visitors"))[0].select(0)
	await frames(10)
	await shot(park_name + "_visitor_list")
	await escape()
	print("PARK_WINDOWS %s failures=%d" % [park_name, failures])
	quit(failures)

# The balance line under the loans.
func money() -> String:
	for label in root.find_children("*", "Label", true, false):
		if label.text.begins_with("Bank Balance") and label.is_visible_in_tree(): return label.text
	return ""
