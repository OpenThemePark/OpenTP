# Godot .NET --fixed-fps 30 --script res://tools/test_park_bankruptcy.gd -- science [/absolute/shots]
# A park that spends everything and keeps an employee goes bankrupt six months later.
# Needs a window (use a virtual display).
extends "res://tools/test_park_charges.gd"

func start():
	var args = OS.get_cmdline_user_args()
	var park_name: String = args[0]
	out = args[1] if args.size() > 1 else ""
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

	await open_hire()
	await tab("Guard")
	await hire_first()
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			if staff_nodes().is_empty(): controller.HandleStaffPlacementClick(Vector2i(row, column))
	check(staff_nodes().size() == 1, "one guard is hired")

	# Spend the rest: attractions first, then paths, both refused once unaffordable.
	var templates := loader.get_node("_placement_templates").get_children()
	for kind in ["rides", "sideshow", "sideshows", "shops", "features"]:
		for template in templates:
			if str(template.get_meta("dbg_catalog_subdir", "")).to_lower() != kind: continue
			# Refused once unaffordable or out of room.
			for copy in 6:
				if place(template.get_meta("dbg_catalog_id")) == null: break
				await frames(2)
	print("after building ", balance())
	for row in range(8, 120):
		if balance() < 10: break
		for column in range(8, 112, 8):
			for tiles in [8, 1]:
				controller.SetTool(1)
				controller.HandlePathClick(Vector2i(row, column))
				controller.HandlePathClick(Vector2i(row, column + tiles - 1))
		await frames(2)
	controller.SetTool(0)
	await frames(3)
	print("cash left ", balance())
	check(balance() >= 0, "spending never goes below zero")

	# The shops' running costs and the wage push the account into the red.
	Engine.time_scale = 16.0
	var months := 0
	var red_after := -1
	var month := month_name()
	var steps := 0
	while loader.get_node_or_null("GameEndScreen") == null and steps < 20000 and months < 30:
		await process_frame
		steps += 1
		if month_name() != month:
			month = month_name()
			months += 1
			if red_after < 0 and balance() < 0: red_after = months
	Engine.time_scale = 1.0
	await frames(30)
	check(red_after >= 1, "the account goes negative at month %d (%d)" % [red_after, balance()])
	check(loader.get_node_or_null("GameEndScreen") != null, "the park ends")
	# Six whole periods of 30 days after the first negative month close.
	check(months - red_after == 6, "six month closes later (%d)" % (months - red_after))
	await shot(park_name + "_bankrupt")

	loader.Reload(park_name)
	await frames(60)
	check(balance() == 50000 and loader.get_node_or_null("GameEndScreen") == null, "a reload starts a solvent park")
	print("PARK_BANKRUPTCY %s failures=%d" % [park_name, failures])
	quit(failures)
