# Godot .NET --headless --fixed-fps 30 --script res://tools/test_uv_animation.gd
# Water and lava clips scroll texture coordinates (compact track flag 0x10000).
extends SceneTree

func _initialize():
	start.call_deferred()

func uvs(item):
	var all = PackedVector2Array()
	for mesh in item.find_children("*","MeshInstance3D",true,false):
		for i in mesh.mesh.get_surface_count():
			all.append_array(mesh.mesh.surface_get_arrays(i)[Mesh.ARRAY_TEX_UV])
	return all

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "jungle"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 6: await process_frame
	var failed = 0
	var tile = 40
	for id in ["features/lavspurt", "features/fountain", "features/mamfount", "upgrades/lavajump", "rides/wateride", "shops/coconut"]:
		var item
		for n in range(tile * 128 + 40, 128 * 128):
			item = loader.PlaceCatalogObjectAtTileById(id, n % 128, n / 128)
			if item: break
		if not item:
			print("NOT_PLACEABLE ", id)
			continue
		var moved = 0
		var previous = PackedVector2Array()
		for frame in 900:
			await process_frame
			if frame % 7 != 0: continue
			var now = uvs(item)
			if now.size() == previous.size():
				var changed = 0
				for i in now.size():
					if not now[i].is_equal_approx(previous[i]): changed += 1
				moved = maxi(moved, changed)
			previous = now
		if moved == 0: failed += 1
		print("UV ", id, " changed_vertices=", moved)
		item.queue_free()
		tile += 12
	print("UV_ANIMATION_TEST failed=", failed)
	quit(0 if failed == 0 else 1)
