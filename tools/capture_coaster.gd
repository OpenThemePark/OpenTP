# godot4 --path . --script res://tools/capture_coaster.gd -- <park> <out dir> [design index]
# Draws a coaster design and saves a picture. Needs a window and a throwaway XDG_DATA_HOME.
extends SceneTree
func _initialize(): run.call_deferred()
func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	await create_timer(9.0).timeout
	print("designs ", loader.CoasterDesigns().size())
	var index := int(args[2]) if args.size() > 2 else 0
	print("shown ", loader.ShowCoasterDesign(index, Vector2i(35, 55)))
	var camera := Camera3D.new()
	root.add_child(camera)
	var target: Vector3 = loader.MapTileCentre(Vector2i(41, 57))
	camera.look_at_from_position(target + Vector3(150, 130, 150), target)
	camera.current = true
	for i in 30: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/coaster_%s_%d.png" % [args[1], args[0], index])
	# A second picture from close by, to see the train move.
	var train = loader.get_node("coaster_preview/train")
	var before: float = train.Travelled
	await create_timer(1.0).timeout
	print("train moved ", train.Travelled - before)
	var car: Node3D = train.get_child(0)
	camera.look_at_from_position(car.global_position + Vector3(14, 26, 14), car.global_position)
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/coaster_%s_%d_train.png" % [args[1], args[0], index])
	quit()
