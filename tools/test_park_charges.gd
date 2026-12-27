# Godot .NET --fixed-fps 30 --script res://tools/test_park_charges.gd -- science
# The month close: running costs of the open attractions and the wage of each employee.
# Needs a window (use a virtual display).
extends "res://tools/test_park_staff.gd"

# Upgrades[0].RunningCost of the balloon shop; no jungle object sets one.
const BALLOON_COST := {"science": 20, "jungle": 0}

func balance() -> int:
	var money = root.find_child("Money", true, false)
	var text := str(money.Text)
	return int(text.replace("-", "").replace("$ ", "")) * (-1 if text.begins_with("-") else 1)

func attractions() -> Array:
	return loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint") and not n.is_queued_for_deletion())

func place(id: String) -> Node3D:
	for row in range(40, 110, 3):
		for column in range(48, 100, 3):
			var before := attractions()
			if not controller.BeginPlacementById(id): return null
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			var added := attractions().filter(func(n): return not before.has(n))
			if added.size() == 1:
				controller.SetTool(0)
				return added[0]
	return null

func month_name() -> String:
	return root.find_child("Date", true, false).Text.split(".")[1]

# What the next month change takes from the account.
func next_month() -> int:
	await frames(3)
	var before := balance()
	var month := month_name()
	Engine.time_scale = 16.0
	var steps := 0
	while steps < 2000 and month_name() == month:
		await process_frame
		steps += 1
	Engine.time_scale = 1.0
	await frames(3)
	check(month_name() != month, "%s is over" % month)
	return before - balance()

func start():
	var park_name: String = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = park_name
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	if park: await wait_for_park()
	var templates := loader.get_node("_placement_templates").get_children()
	var rides := templates.filter(func(t): return str(t.get_meta("dbg_catalog_subdir", "")).to_lower() == "rides")
	var shops := templates.filter(func(t): return str(t.get_meta("dbg_catalog_subdir", "")).to_lower() == "shops")

	check(await next_month() == 0, "an empty park pays nothing")

	# A ride whose queue is not connected has never been open.
	var ride := place(rides[0].get_meta("dbg_catalog_id"))
	check(ride != null, "%s is built" % rides[0].get_meta("dbg_catalog_wad"))
	var unopened := await next_month()
	check(unopened == 0, "a ride never opened pays nothing (%d)" % unopened)

	var shop := place(shops[0].get_meta("dbg_catalog_id"))
	check(shop != null, "%s is built" % shops[0].get_meta("dbg_catalog_wad"))
	var running := await next_month()
	check(running == BALLOON_COST[park_name], "an open shop pays its authored running cost (%d)" % running)

	await open_hire()
	await tab("Guard")
	var wage := int(rows()[0].get_text(1).trim_suffix("$"))
	var name := await hire_first()
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			if staff_nodes().is_empty(): controller.HandleStaffPlacementClick(Vector2i(row, column))
	check(staff_nodes().size() == 1 and wage > 0, "%s is hired for %d a month" % [name, wage])
	var both := await next_month()
	check(both == running + wage, "shop and wage are debited together (%d)" % both)

	loader.SetRideStatus(shop, 1) # RideStatus.Closed
	var shut := await next_month()
	check(shut == wage, "a shut shop pays nothing (%d)" % shut)

	loader.Reload(park_name)
	await frames(60)
	check(balance() == 50000, "a reload restores the account: %d" % balance())
	var after := await next_month()
	check(after == 0, "and forgets the employees and their wages (%d)" % after)
	print("PARK_CHARGES %s failures=%d" % [park_name, failures])
	quit(failures)
