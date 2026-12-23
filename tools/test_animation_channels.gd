# Godot .NET --headless --fixed-fps 30 --script res://tools/test_animation_channels.gd
# Jungle objects that drive several animation channels on one mesh.
extends SceneTree

func _initialize():
	start.call_deferred()

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "jungle"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 6: await process_frame
	var failed = 0
	# Clips each script requests on separate channels.
	# Value: clips expected playing together. junspray idles with one hold clip on 3 channels.
	var cases = {"sideshow/hyenas": 3, "sideshow/junspray": 1, "rides/totem": 4}
	var tile = 40
	for id in cases:
		var item
		for n in range(tile * 128 + 40, 128 * 128):
			item = loader.PlaceCatalogObjectAtTileById(id, n % 128, n / 128)
			if item: break
		if not item:
			print("NO_PLACEMENT ", id)
			failed += 1
			continue
		var together = 0
		var seen = {}
		# The three hyenas sit 9 units apart and each has its own channel.
		var moved = {}
		var previous = []
		for frame in 3600:
			await process_frame
			var playing = []
			for clip in item.find_children("*_compact_anim","Node",true,false):
				if loader.IsAnimationPlaying(clip):
					var file = str(clip.get_meta("dbg_anim_file", "")).to_lower()
					playing.append(file)
					seen[file] = true
			together = maxi(together, playing.size())
			if id == "sideshow/hyenas" and playing.size() == 3:
				var now = []
				for mesh in item.find_children("*","MeshInstance3D",true,false):
					for i in mesh.mesh.get_surface_count():
						now.append_array(mesh.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX])
				if previous.size() == now.size():
					for v in now.size():
						if now[v].distance_to(previous[v]) > 0.01: moved[int(round(now[v].x / 9.0))] = true
				previous = now
		var passed = together >= cases[id] and (id != "sideshow/hyenas" or moved.size() >= 3)
		if id == "sideshow/hyenas": print("MOVING_GROUPS ", moved.keys())
		if not passed: failed += 1
		print("CHANNELS ", id, " max_together=", together, " seen=", seen.keys(), " passed=", passed)
		item.queue_free()
		tile += 12
	print("ANIMATION_CHANNEL_TEST failed=", failed)
	quit(0 if failed == 0 else 1)
