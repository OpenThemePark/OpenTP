# Godot .NET --fixed-fps 30 --script res://tools/test_park_bankruptcy.gd -- science [/absolute/shots]
# A park that spends everything and keeps an employee goes bankrupt six months later.
# Needs a window (use a virtual display).
extends "res://tools/test_park_charges.gd"

func pave_and_remove(first: Vector2i, count: int):
	var last := first + Vector2i(0, count - 1)
	controller.SetTool(1)
	controller.HandlePathClick(first, false)
	controller.HandlePathClick(last, false)
	await frames(2)
	controller.SetTool(2)
	controller.HandleDeleteClick(first)
	controller.HandleDeleteClick(last)
	await frames(2)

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
	if park: await wait_for_park()

	await open_hire()
	await tab("Guard")
	await hire_first()
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			if staff_nodes().is_empty(): controller.HandleStaffPlacementClick(Vector2i(row, column))
	check(staff_nodes().size() == 1, "one guard is hired")

	# Rebuild a paid path until the next payroll will put the park into
	# debt. An empty 30-tile strip costs 300 in Science. Verify the debit
	# instead of assuming all candidate strokes are accepted.
	var start_tile := Vector2i(-1, -1)
	for row in range(35, 91):
		for column in range(34, 86, 4):
			var first := Vector2i(row, column)
			var before: int = loader.ParkBalance
			await pave_and_remove(first, 30)
			if before - loader.ParkBalance == 300:
				start_tile = first
				break
		if start_tile.x >= 0: break
	check(start_tile.x >= 0, "a paid path fits")
	for i in 200:
		if loader.ParkBalance < 10 or start_tile.x < 0: break
		await pave_and_remove(start_tile, mini(30, int(loader.ParkBalance / 10.0)))
	controller.SetTool(0)
	await frames(3)
	check(loader.ParkBalance >= 0 and loader.ParkBalance < 10, "spent the opening cash using paths (%d)" % loader.ParkBalance)

	# The guard's monthly wage puts the account into the red.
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
			if red_after < 0 and loader.ParkBalance < 0: red_after = months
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
