# Godot .NET --fixed-fps 30 --script res://tools/test_park_staff.gd -- science [/absolute/shots]
# The hiring pool: Staff > Hire Staff from the bottom bar, a candidate placed with a real click,
# cancelling, the research lab condition and a reload. Needs a window (use a virtual display).
extends "res://tools/test_ride_queue.gd"

const ROLES := ["Handyman", "Gardener", "Mechanic", "Entertainer", "Guard", "Researcher"]

func dialog() -> Control:
	return root.find_child("HireStaff", true, false)

func tree() -> Tree:
	return root.find_child("Candidates", true, false)

func rows() -> Array:
	var list := []
	var item: TreeItem = tree().get_root().get_first_child() if tree().get_root() else null
	while item:
		list.append(item)
		item = item.get_next()
	return list

# The bottom bar, then the entry of its bubble.
func open_hire():
	var staff = root.find_child("giz_staff", true, false)
	if not staff or not staff.is_visible_in_tree():
		check(false, "staff button available")
		return
	await press(staff)
	await frames(5)
	var items = root.find_child("ToolbarPopup", true, false).find_children("*", "Button", true, false)
	if items.is_empty():
		check(false, "staff popup contains Hire Staff")
		return
	await press(items[0])
	await frames(20)

# A real mouse press and release on the middle of a control.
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

func tab(role: String):
	await press(dialog().find_child(role, true, false))
	await frames(8)

func hire_first() -> String:
	var item: TreeItem = rows()[0]
	var name := item.get_text(0)
	item.select(0)
	await frames(5)
	await press(dialog().find_child("Hire", true, false))
	await frames(5)
	if dialog().is_visible_in_tree():
		var over := root.gui_get_hovered_control()
		print("     click did not reach Hire, pointer over ", over.get_path() if over else "nothing", " ", over.get_global_rect() if over else "")
	return name

func staff_nodes() -> Array:
	var holder = loader.get_node_or_null("park_staff")
	return [] if holder == null else holder.get_children().filter(func(n): return not n.is_queued_for_deletion())

func names() -> Array:
	return rows().map(func(item): return item.get_text(0))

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
	if park: await wait_for_park()

	await open_hire()
	check(dialog() != null and dialog().is_visible_in_tree(), "Hire Staff opens from the bottom bar")
	if not dialog() or not dialog().is_visible_in_tree():
		quit(1)
		return
	var counts := {}
	for role in ROLES:
		await tab(role)
		counts[role] = rows().size()
		if rows().size() > 0:
			rows()[0].select(0)
			await frames(10)
			await shot("%s_hire_%s" % [park_name, role])
	print("candidates ", counts)
	# Five of each but four researchers, who need a research lab to be listed.
	check(counts["Handyman"] == 5 and counts["Gardener"] == 5 and counts["Mechanic"] == 5 and counts["Guard"] == 5, "the opening pool of Standard.sam")
	check(counts["Entertainer"] == 5 and counts["Researcher"] == 0, "entertainers listed, researchers wait for a lab")

	# Cancelling keeps the candidate.
	await tab("Guard")
	var before := names()
	var chosen := await hire_first()
	check(not dialog().is_visible_in_tree(), "hiring closes the screen")
	await escape()
	check(not paused, "escape only drops the candidate, without opening the pause menu")
	await open_hire()
	await tab("Guard")
	check(names() == before and staff_nodes().is_empty(), "escape keeps %s in the pool" % chosen)

	# The first one is put down by the click handler on the first tile it accepts, which gives
	# the tile grid; the others by real clicks on the tiles next to it.
	var anchor := Vector2i(-1, -1)
	await tab("Guard")
	var probe := await hire_first()
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			controller.HandleStaffPlacementClick(Vector2i(row, column))
			if staff_nodes().size() == 1:
				anchor = Vector2i(row, column)
				break
		if anchor.x >= 0: break
	check(anchor.x >= 0, "%s stands on a free tile %s" % [probe, anchor])
	var hired := staff_nodes().size()
	if anchor.x >= 0:
		var first: Node3D = staff_nodes()[0]
		level = first.global_position.y
		origin = Vector2(first.global_position.x - anchor.y * 10, first.global_position.z + anchor.x * 10)
	var next := 1
	for role in ["Handyman", "Entertainer", "Mechanic", "Gardener"]:
		if not dialog().is_visible_in_tree(): await open_hire()
		await tab(role)
		before = names()
		chosen = await hire_first()
		if dialog().is_visible_in_tree():
			print("     no sprite for ", role, " in ", park_name)
			dialog().get_parent().CloseDialog()
			await frames(5)
			continue
		var had := staff_nodes().size()
		var tile := anchor
		# Neighbours may hold scenery: move along until one click is accepted.
		for attempt in 6:
			tile = anchor + Vector2i(0, next)
			next += 1
			await click(tile)
			if staff_nodes().size() > had: break
		check(staff_nodes().size() == had + 1, "a click puts %s %s on tile %s" % [role, chosen, tile])
		if staff_nodes().size() > had:
			hired += 1
			var node: Node3D = staff_nodes()[staff_nodes().size() - 1]
			check(node.global_position.distance_to(world(tile)) < 6.0, "%s stands where the click landed" % role)
			await open_hire()
			await tab(role)
			check(not names().has(chosen) and names().size() == before.size() - 1, "%s left the pool" % chosen)
	if dialog().is_visible_in_tree():
		await escape()
	check(hired >= 4, "%d employees placed" % hired)
	if anchor.x >= 0:
		park.set("_target", world(anchor + Vector2i(0, 2)))
		await shot(park_name + "_staff_in_park")

	loader.Reload(park_name)
	await frames(60)
	check(staff_nodes().is_empty(), "a reload empties the park of staff")
	await open_hire()
	await tab("Guard")
	check(rows().size() == 5, "and draws a new pool: %d guards" % rows().size())
	print("PARK_STAFF %s failures=%d" % [park_name, failures])
	quit(failures)
