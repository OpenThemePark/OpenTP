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
		blocks[tile] = true
		if str(node.get_meta("dbg_hoarding_variant")).begins_with("ho_end"): ends.append(tile)
	check(pieces > 50 and blocks.size() == pieces, "one piece per block (%d)" % pieces)
	# "row,column" from the park's first cell, as level files count; entrance column 48.
	ends.sort()
	check(ends == ["17,43", "17,51"], "the only ends frame the gate %s" % str(ends))

	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		var wad := str(template.get_meta("dbg_catalog_wad", "")).to_lower()
		if wad in ["litbin", "lbin", "atm", "ftoilet", "toilet"]: id = template.get_meta("dbg_catalog_id")
	if id == "":
		print("catalogue: ", loader.get_node("_placement_templates").get_children().map(
			func(t): return t.get_meta("dbg_catalog_wad", "")))
	check(id != "", "catalogue has a small item")
	# Map tiles; level files count rows from the park's first one, 4. At column 66
	# the land owned spans map rows 18 to 43.
	check(loader.PlaceCatalogObjectAtTileById(id, 26, 45) != null, "inside the fence")
	check(loader.PlaceCatalogObjectAtTileById(id, 43, 66) != null, "inside, just under the top run")
	check(loader.PlaceCatalogObjectAtTileById(id, 45, 66) == null, "not beyond the top run")
	check(loader.PlaceCatalogObjectAtTileById(id, 16, 66) == null, "not below the bottom run")
	check(loader.PlaceCatalogObjectAtTileById(id, 26, 10) == null, "not outside to the side")

	# What the player sees: the ground is dimmed outside the fence only.
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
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
	check(outside < inside * 0.6, "dimmed outside (%.2f against %.2f)" % [outside, inside])

	print("failures=", failures)
	quit(1 if failures > 0 else 0)
