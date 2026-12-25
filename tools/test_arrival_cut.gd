# godot4 --path . --script res://tools/test_arrival_cut.gd -- [/absolute/shots]   (throwaway XDG_DATA_HOME)
# A new park opens on its arrival flight, not on the park view.
extends SceneTree
func _initialize(): run.call_deferred()
func run():
	var args := OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	var park_view := 0
	var flying := false
	for i in 90:
		await process_frame
		var camera := root.get_camera_3d()
		if camera and camera.name == "Camera": park_view += 1
		elif camera:
			flying = true
			break
	await RenderingServer.frame_post_draw
	if args.size() > 0: root.get_texture().get_image().save_png("%s/arrival.png" % args[0])
	var ok := flying and park_view <= 3
	print(("ok   " if ok else "FAIL ") + "flight after %d frames of the park view" % park_view)
	print("ARRIVAL_CUT_TEST failures=", 0 if ok else 1)
	quit(0 if ok else 1)
