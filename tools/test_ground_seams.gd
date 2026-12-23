# Godot .NET --fixed-fps 30 --script res://tools/test_ground_seams.gd -- science
# Ground plates must meet the floor around them: any step or inset shows the sky.
extends SceneTree

var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

# Height of the highest face under or over a point of a mesh, or NAN.
func height(mesh: MeshInstance3D, x: float, z: float) -> float:
	var faces: PackedVector3Array = mesh.mesh.get_faces()
	var best := NAN
	for i in range(0, faces.size(), 3):
		var a: Vector3 = mesh.global_transform * faces[i]
		var b: Vector3 = mesh.global_transform * faces[i + 1]
		var c: Vector3 = mesh.global_transform * faces[i + 2]
		var hit = Geometry3D.ray_intersects_triangle(Vector3(x, 100, z), Vector3.DOWN, a, b, c)
		if hit == null: hit = Geometry3D.ray_intersects_triangle(Vector3(x, 100, z), Vector3.DOWN, a, c, b)
		if hit != null and hit.y < 1.0 and (is_nan(best) or hit.y > best): best = hit.y
	return best

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 30: await process_frame

	# The bridge's east bank is authored 0.12 under the floor.
	var bridge: MeshInstance3D = loader.get_node("obstacles/Bridge/bridge_MD2")
	for z in [-190.3, -209.5, -228.0]:
		var y := height(bridge, 700.01, z)
		check(absf(y + 0.01) < 0.03, "bridge plate meets the floor at z=%.1f (y %.3f)" % [z, y])

	# The hvbumps model stops 0.027 short of its grid line.
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == "hvbumps": id = template.get_meta("dbg_catalog_id")
	var ride: Node3D = null
	for row in range(30, 100):
		for column in range(40, 100):
			ride = loader.PlaceCatalogObjectAtTileById(id, row, column)
			if ride: break
		if ride: break
	check(ride != null, "hvbumps placed")
	if ride:
		var low := Vector2(1e9, 1e9)
		for point in ride.get_meta("plate_points"):
			low = low.min(Vector2(point.x, point.z))
		check(absf(low.x - snappedf(low.x, 10.0)) < 0.005 and absf(low.y - snappedf(low.y, 10.0)) < 0.005,
			"hvbumps plate starts on the grid lines (%s)" % low)

	print("failures=", failures)
	quit(1 if failures > 0 else 0)
