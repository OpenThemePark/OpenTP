# godot4 --path . --script res://tools/test_game_data.gd -- <out dir> [level[,level...]] [advisor id]
# Without a level: shows what a fresh start shows. Levels are loaded one after the other in one session.
extends SceneTree

func _initialize():
	run.call_deferred()

func shot(path: String):
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(path)

func frames(count: int):
	for i in count:
		await process_frame

func run():
	var args := OS.get_cmdline_user_args()
	var levels: PackedStringArray = args[1].split(",") if args.size() > 1 else PackedStringArray()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	if not levels.is_empty():
		loader.LevelName = levels[0]
	root.add_child(scene)
	await frames(90)
	if levels.is_empty():
		await shot(args[0] + "/start.png")
	for i in levels.size():
		if i > 0:
			loader.Reload(levels[i])
			await frames(90)
		print("LEVEL ", levels[i], " loaded: ", loader.CurrentLevel)
		await shot("%s/%d_%s.png" % [args[0], i, levels[i]])
		if args.size() > 2 and levels[i] != "menu":
			print("ADVISOR ", loader.CallAdvisor(int(args[2])))
			await frames(150)
			await shot("%s/%d_%s_advisor.png" % [args[0], i, levels[i]])
			loader.StopAdvisor()
	quit()
