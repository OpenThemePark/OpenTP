# godot4 --path . --script res://tools/test_training_room.gd -- <park> <catalog id>   (throwaway XDG_DATA_HOME)
# Every park's training room is recognised: the water park names its archive differently.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func run():
	var args := OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await create_timer(12.0).timeout
	check(not loader.HasTrainingRoom(), "%s starts without a training room" % args[0])
	var placed = null
	for y in [30, 40, 50, 60]:
		for x in [30, 38, 46, 54]:
			if placed == null: placed = loader.PlaceCatalogObjectAtTileById(args[1], x, y)
	check(placed != null, "%s can be built" % args[1])
	check(loader.HasTrainingRoom(), "it counts as the training room")
	print("TRAINING_ROOM_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
