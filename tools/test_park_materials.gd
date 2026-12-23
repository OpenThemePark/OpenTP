extends SceneTree

# Run headless with OGData mounted. Check the log for MISS and unresolved frame
# offsets as well, since those diagnostics come from the C# parser and renderer.
func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	for park in ["science", "jungle", "hallow", "fantasy", "space", "water", "arabian"]:
		if park != "science":
			loader.Reload(park)
		for frame in 3:
			await process_frame
		if loader.CurrentLevel != park:
			push_error("Failed to load " + park)
			quit(1)
			return
		if park == "science" and not check_awards(loader):
			quit(1)
			return
		print("DONE ", park)
	quit()

func check_awards(loader: Node) -> bool:
	var textures := []
	for index in 8:
		var icon = loader.BuildUiMd2DefaultPreviewNode("award.MD2", index)
		var meshes = icon.find_children("*", "MeshInstance3D", true, false)
		var single = meshes.size() == 1 and meshes[0].mesh.get_surface_count() == 1
		var material = meshes[0].get_active_material(0) if single else null
		icon.free()
		if not material is StandardMaterial3D or not material.albedo_texture or textures.has(material.albedo_texture):
			push_error("Expected one distinct textured surface for award %d" % index)
			return false
		textures.append(material.albedo_texture)
	return true
