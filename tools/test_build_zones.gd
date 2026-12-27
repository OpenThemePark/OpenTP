# Godot .NET --fixed-fps 30 --script res://tools/test_build_zones.gd -- science
# Nothing is built on an obstacle or on locked land, and locked land is dimmed.
extends SceneTree

var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

# The map tile (row, column) under a world point.
func map_tile(loader, point: Vector3) -> Vector2i:
	return Vector2i(floori(-point.z / 10.0), floori(point.x / 10.0)) + loader.ParkShadeOrigin

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 30: await process_frame

	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == "atm": id = template.get_meta("dbg_catalog_id")
	# Tiles as (row, column).
	check(id != "", "ATM present in the catalogue")
	var initial_balance = loader.ParkBalance
	check(loader.PlaceCatalogObjectAtTileById(id, 44, 55) == null, "nothing on the fallen tree")
	check(loader.PlaceCatalogObjectAtTileById(id, 26, 34) == null, "nothing on the lake, in the open zone")
	check(loader.PlaceCatalogObjectAtTileById(id, 20, 70) == null, "nothing on locked land")
	check(initial_balance > 0 and loader.ParkBalance == initial_balance, "no debit for refused positions")
	check(loader.PlaceCatalogObjectAtTileById(id, 33, 43) != null, "open grass still takes it")

	# The boundary walls are part of base.MD2, whose idle clip moves no vertex.
	var ground: MeshInstance3D = loader.get_node("terrain/base_MD2")
	var dim := 0
	var lit := 0
	for surface in ground.mesh.get_surface_count():
		var arrays = ground.mesh.surface_get_arrays(surface)
		for i in arrays[Mesh.ARRAY_VERTEX].size():
			var point: Vector3 = ground.global_transform * arrays[Mesh.ARRAY_VERTEX][i]
			if point.y > 5 and point.x > 0 and point.x < 950 and point.z < -600 and point.z > -840:
				if loader.ParkShadeAt(map_tile(loader, point)) < 0.6: dim += 1
				else: lit += 1
	check(dim > 100 and dim > lit * 10, "walls on locked land are dimmed (%d dim, %d lit)" % [dim, lit])

	# Every expansion but the river one: its bank stays shut, the far side opens.
	loader.SelectPreviewMission(9)
	for i in 10: await process_frame
	for row in [38, 39]:
		check(loader.PlaceCatalogObjectAtTileById(id, row, 80) == null, "nothing on the locked bank, row %d" % row)
	check(loader.PlaceCatalogObjectAtTileById(id, 50, 80) != null, "the opened side takes it")

	print("failures=", failures)
	quit(1 if failures > 0 else 0)
