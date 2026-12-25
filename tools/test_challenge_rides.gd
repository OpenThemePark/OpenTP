# godot4 --path . --script res://tools/test_challenge_rides.gd -- <park> <object ids...>   (throwaway XDG_DATA_HOME)
# Lists which rides named by the promotion and share challenges visitors can use.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func run():
	var args := OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await create_timer(12.0).timeout
	for i in range(1, args.size()):
		var id: String = loader.CatalogIdOf(int(args[i]))
		var placed = null
		for y in [30, 40, 50, 60]:
			for x in [30, 38, 46, 54]:
				if placed == null and id != "": placed = loader.PlaceCatalogObjectAtTileById(id, x, y)
		await create_timer(2.0).timeout
		var usable: bool = placed != null and loader.TakesVisitors(placed)
		print("RIDE %s %s %s placed=%s usable=%s" % [args[0], args[i], id, placed != null, usable])
		if not usable: failures += 1
	print("CHALLENGE_RIDES unusable=", failures)
	quit()
