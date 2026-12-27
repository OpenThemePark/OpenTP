# Godot .NET --fixed-fps 30 --script res://tools/test_park_finance.gd -- science bellows [/absolute/shots]
# The park account: what building, queueing, paving and demolishing cost, and what a park
# without money refuses. Needs a window (use a virtual display): clicks go through the viewport.
extends "res://tools/test_ride_queue.gd"

const PATH_CELL := 10   # Costs.PathCell of levels/Standard.sam
const QUEUE_CELL := 25  # Costs.QueueCell

func balance() -> int:
	var money = root.find_child("Money", true, false)
	return int(str(money.Text).replace("$ ", "")) if money else -1

func attractions() -> Array:
	return loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("footprint") and not n.is_queued_for_deletion())

func place(id: String, from_row: int) -> Vector2i:
	for row in range(from_row, 110, 2):
		for column in range(30, 100, 2):
			var before := attractions().size()
			if not controller.BeginPlacementById(id): return Vector2i(-1, -1)
			controller.HandleObjectPlacementClick(Vector2i(row, column))
			if attractions().size() > before: return Vector2i(row, column)
	return Vector2i(-1, -1)

# Two real clicks of the path tool, forgetting any stroke left open by a refused one.
func draw(a: Vector2i, b: Vector2i):
	controller.SetTool(1)
	await click(a)
	await click(b)

func stroke(row: int, column: int, tiles: int):
	controller.SetTool(1)
	controller.HandlePathClick(Vector2i(row, column), false)
	controller.HandlePathClick(Vector2i(row, column + tiles - 1), false)
	await frames(2) # The HUD follows the account.

func tear(row: int, column: int, tiles: int):
	controller.SetTool(2)
	controller.HandleDeleteClick(Vector2i(row, column))
	controller.HandleDeleteClick(Vector2i(row, column + tiles - 1))
	await frames(2)

func start():
	var args = OS.get_cmdline_user_args()
	out = args[2] if args.size() > 2 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == args[1]: id = template.get_meta("dbg_catalog_id")
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
	if park: await wait_for_park()
	check(id != "" and controller != null and park != null, "ride, cursor and camera found")
	check(balance() == 50000, "the park opens with InitialCash: %d" % balance())

	var anchor := place(id, 40)
	await frames(10)
	var price := 50000 - balance()
	check(anchor.x >= 0 and price > 0 and queue_nodes().size() == 1, "the ride costs %d, its queue entrance nothing" % price)

	var first: Node3D = queue_nodes()[0]
	var start_tile := Vector2i(first.get_meta("dbg_path_map_x"), first.get_meta("dbg_path_map_y"))
	level = first.global_position.y
	origin = Vector2(first.global_position.x - start_tile.y * 10, first.global_position.z + start_tile.x * 10)
	var away := Vector2i.ZERO
	for step in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		await click(start_tile + step * 2)
		if queue_nodes().size() == 3:
			away = step
			break
	check(away != Vector2i.ZERO, "two queue tiles drawn")
	check(balance() == 50000 - price - 2 * QUEUE_CELL, "they cost %d each: %d" % [QUEUE_CELL, balance()])
	await shot("finance_0_ride_and_queue")

	# A plain path next to the queue.
	controller.SetTool(1)
	var before := balance()
	var paths := path_count()
	var side := Vector2i(away.y, away.x)
	var from := Vector2i.ZERO
	for offset in [3, -3, 6, -6, 9, -9]:
		from = start_tile + away * 2 + side * offset
		await draw(from, from + away * 3)
		if path_count() > paths: break
	var laid := path_count() - paths
	check(laid > 0 and balance() == before - laid * PATH_CELL, "%d path tiles cost %d each: %d" % [laid, PATH_CELL, balance()])
	before = balance()
	await draw(from, from + away * 3)
	check(balance() == before, "drawing over a path costs nothing")

	controller.SetTool(2)
	await click(from)
	await click(from + away * 3)
	await frames(5)
	check(path_count() == paths and balance() == before, "tearing paths up refunds nothing")

	# A new, unused ride is bought back in full, with its queue.
	var body: Vector2i = attractions()[0].get_meta("footprint")[0]
	await click(body)
	await click(body)
	await frames(10)
	check(attractions().is_empty() and queue_nodes().is_empty(), "the ride and its queue are gone")
	check(balance() == 50000 - laid * PATH_CELL, "a new ride is refunded in full: %d" % balance())
	controller.SetTool(0)

	# Spend nearly everything: paths cost money every time they are drawn again.
	var row := -1
	var column := -1
	for candidate_row in range(30, 110):
		for candidate_column in range(30, 100, 4):
			var had := balance()
			await stroke(candidate_row, candidate_column, 30)
			if had - balance() == 30 * PATH_CELL:
				row = candidate_row
				column = candidate_column
			await tear(candidate_row, candidate_column, 30)
			if row >= 0: break
		if row >= 0: break
	check(row >= 0, "a free 30-tile stroke at %d,%d" % [row, column])
	var rounds := 0
	# Down to less than 30 tiles, the stretch known to be free.
	while row >= 0 and balance() >= 30 * PATH_CELL and rounds < 400:
		var tiles: int = mini(30, (balance() - 30 * PATH_CELL) / PATH_CELL + 1)
		await stroke(row, column, tiles)
		await tear(row, column, tiles)
		rounds += 1
	var left := balance()
	check(left >= 0 and left < price, "%d left after %d strokes" % [left, rounds])
	check(not controller.BeginPlacementById(id), "the catalogue refuses an unaffordable ride")
	var rides := attractions().size()
	controller.HandleObjectPlacementClick(anchor)
	check(attractions().size() == rides and balance() == left, "and nothing is built")

	# A stroke dearer than the balance is refused whole, one that costs it all is not.
	var tiles_left := left / PATH_CELL
	var paths_before := path_count()
	await stroke(row, column, tiles_left + 1)
	check(path_count() == paths_before and balance() == left, "a %d-tile stroke with %d left lays nothing" % [tiles_left + 1, left])
	if tiles_left > 1:
		await stroke(row, column, tiles_left)
		check(balance() == left - tiles_left * PATH_CELL, "a %d-tile stroke spends it: %d" % [tiles_left, balance()])
	await shot("finance_1_broke")

	loader.Reload(args[0])
	await frames(30)
	check(balance() == 50000, "reloading the park restores the account: %d" % balance())
	print("PARK_FINANCE %s failures=%d" % [args[0], failures])
	quit(failures)
