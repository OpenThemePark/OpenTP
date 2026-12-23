# Godot .NET --headless --fixed-fps 30 --script res://tools/test_lobby_islands.gd
extends SceneTree

func _initialize() -> void:
	run.call_deferred()

# Inspect the actual water UVs and dinosaur vertices, independently of camera motion.
func sample(loader: Node) -> Dictionary:
	var result := {}
	for island in loader.get_node("terrain").get_children():
		if not island.has_meta("lobby_id"): continue
		var body := island.find_child("*_isle_MD2", false, false) as MeshInstance3D
		if body == null: continue
		var names := str(body.get_meta("SurfaceNames")).to_lower().split("|")
		var dino := []
		for i in names.size():
			if names[i] == "ripple":
				result[str(island.name)] = hash(body.mesh.surface_get_arrays(i)[Mesh.ARRAY_TEX_UV])
			elif island.name == "jungle" and names[i].begins_with("d_"):
				dino.append(body.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX])
		if not dino.is_empty(): result["dinosaur"] = hash(dino)
	return result

func run() -> void:
	var scene := (load("res://scenes/main.tscn") as PackedScene).instantiate()
	var loader := scene.get_node("LevelLoader")
	loader.LevelName = "lobby"
	root.add_child(scene)
	var failures := 0
	# Each original island clip lasts 100 ticks. Check again after two restarts.
	for cycle in 3:
		for i in 5: await process_frame
		var first := sample(loader)
		var changed := {}
		for j in 9:
			for i in 11: await process_frame
			var now := sample(loader)
			for key in first:
				if now.has(key) and first[key] != now[key]: changed[key] = true
		print("Lobby cycle ", cycle, " moving: ", changed.keys())
		for key in ["jungle", "hallow", "space", "fantasy", "dinosaur"]:
			if not changed.has(key):
				push_error("Missing or static lobby animation: " + key)
				failures += 1
	scene.queue_free()
	for i in 5: await process_frame
	quit(1 if failures else 0)
