# Godot .NET --fixed-fps 30 --script res://tools/test_fences.gd -- jungle
# The World themes' fence: one piece per 2x2 block, open only at the gate, and
# nothing is built outside it.
extends SceneTree

var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func check_gate(loader, blocks: Dictionary):
	var gate = loader.get_node("features/gates").find_children("*", "MeshInstance3D", true, false)[0]
	var opening: AABB = gate.global_transform * gate.get_aabb()
	for tile in ["17,43", "17,51"]:
		var rail = blocks.get(tile)
		check(rail != null, "gate rail at " + tile)
		if rail:
			var bounds: AABB = rail.global_transform * rail.get_aabb()
			check(bounds.grow(0.01).intersects(opening), "rail reaches the gate at " + tile)

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "jungle"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 30: await process_frame

	var blocks := {}
	var ends := []
	var pieces := 0
	for node in loader.find_children("*", "Node3D", true, false):
		if not node.has_meta("dbg_hoarding_variant"): continue
		pieces += 1
		var tile: String = node.get_meta("dbg_hoarding_anchor")
		blocks[tile] = node
		if str(node.get_meta("dbg_hoarding_variant")).begins_with("ho_end"): ends.append(tile)
	check(pieces > 50 and blocks.size() == pieces, "one piece per block (%d)" % pieces)
	# "row,column" from the park's first cell, as level files count; entrance column 48.
	check(ends.is_empty(), "no disconnected fence ends")
	check_gate(loader, blocks)

	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		var wad := str(template.get_meta("dbg_catalog_wad", "")).to_lower()
		if wad in ["litbin", "lbin", "atm", "ftoilet", "toilet"]: id = template.get_meta("dbg_catalog_id")
	if id == "":
		print("catalogue: ", loader.get_node("_placement_templates").get_children().map(
			func(t): return t.get_meta("dbg_catalog_wad", "")))
	check(id != "", "catalogue has a small item")
	# Map tiles; level files count rows from the park's first one, 4. At column 66
	# the south rail starts on map row 43.
	check(loader.PlaceCatalogObjectAtTileById(id, 26, 45) != null, "inside the fence")
	check(loader.PlaceCatalogObjectAtTileById(id, 42, 66) != null, "inside, just under the top run")
	check(loader.PlaceCatalogObjectAtTileById(id, 45, 66) == null, "not beyond the top run")
	check(loader.PlaceCatalogObjectAtTileById(id, 16, 66) == null, "not below the bottom run")
	check(loader.PlaceCatalogObjectAtTileById(id, 26, 10) == null, "not outside to the side")

	# What the player sees: the ground is dimmed outside the fence only.
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
	camera.cull_mask &= ~(1 << 19)  # shaded as the park's own cameras
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 500
	camera.far = 4000
	camera.look_at_from_position(Vector3(300, 1000, -260), Vector3(300, 0, -260), Vector3(0, 0, -1))
	for i in 10: await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	var scale := image.get_height() / 500.0
	var light := func(x: float, z: float) -> float:
		var at := Vector2(image.get_size()) / 2 + Vector2(x - 300, z + 260) * scale
		var total := 0.0
		for dx in range(-6, 7):
			for dy in range(-6, 7): total += image.get_pixel(int(at.x) + dx, int(at.y) + dy).get_luminance()
		return total / 169
	var inside: float = light.call(420.0, -260.0)
	var outside: float = light.call(150.0, -260.0)
	check(outside < inside * 0.7, "dimmed outside (%.2f against %.2f)" % [outside, inside])
	var road: float = light.call(480.0, -100.0)
	camera.look_at_from_position(Vector3(300, 1000, -260), Vector3(300, 0, -260), Vector3(0, 0, -1))
	var verge: float = light.call(360.0, -100.0)
	check(verge > inside * 0.7, "the entrance esplanade stays lit (%.2f, road %.2f)" % [verge, road])

	# "Buy Land": a 2x2 cursor, free to the tile; two of its places frame the land.
	var from := Vector2i(43, 63)
	var to := from + Vector2i(8, 8)
	check(loader.LandRectangle(from, from).size() == 4, "the cursor is 2x2")
	check(loader.LandRectangle(from, from + Vector2i(1,1)).size() == 4, "snap to same corner")
	check(not loader.CanBuyLand(from, from + Vector2i(2, 6)), "gap of two rejected")
	check(not loader.CanBuyLand(Vector2i(45, 63), Vector2i(51, 71)), "not away from the park")
	check(loader.CanBuyLand(from, from + Vector2i(4,4)), "two by two paid interior")
	check(loader.CanBuyLand(to, from), "reverse drag")
	var cash: int = loader.ParkBalance
	check(loader.BuyLand(from, to), "bought")
	check(loader.ParkBalance == cash-3600, "six by six at one hundred per cell")
	check(loader.CanBuyLand(from, to), "reconfirming this outline is valid at zero cost")
	check(loader.BuyLand(from, to) and loader.ParkBalance==cash-3600, "no double debit")
	check(loader.PlaceCatalogObjectAtTileById(id, 49, 68) != null, "inside the new rail")
	check(loader.PlaceCatalogObjectAtTileById(id, 51, 68) == null, "not on the new rail")
	check(loader.PlaceCatalogObjectAtTileById(id, 53, 68) == null, "not beyond it")
	ends.clear()
	var after := 0
	var seen := {}
	for node in loader.find_children("*", "Node3D", true, false):
		if not node.has_meta("dbg_hoarding_variant"): continue
		after += 1
		seen[node.get_meta("dbg_hoarding_anchor")] = node
		if str(node.get_meta("dbg_hoarding_variant")).begins_with("ho_end"): ends.append(node.get_meta("dbg_hoarding_anchor"))
	check(after > pieces and seen.size() == after, "the fence goes round it (%d then %d pieces)" % [pieces, after])
	check(ends.is_empty(), "no disconnected fence ends after buying land")
	check_gate(loader, seen)
	for i in 5: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://land_bought.png")

	print("failures=", failures)
	quit(1 if failures > 0 else 0)
