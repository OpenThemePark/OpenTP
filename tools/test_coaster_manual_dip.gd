# Run in a disposable fresh park. Each placement uses the same unreserved tiles.
extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals",args[0],true)
	seen.set_value("campaign","briefed",0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 12: await process_frame
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
	var id := 1185 if args[0]=="science" else 4170
	var editor = loader.DebugManualCoaster(id,Vector2i(44,40))
	if not editor:
		print("FAIL no station on a free stretch")
		quit(1)
		return
	var initial:Vector2i=editor.EndTile+Vector2i(0,3 if id==1185 else 6)
	for dx in [0,3,11,14]:
		var tile := initial+Vector2i(0,dx)
		if dx in [0,14]: editor.ChangeLevel(3)
		elif dx==3: editor.ChangeLevel(-3)
		if not editor.AddPylon(tile):
			print("FAIL rejected pylon ",id," ",tile," available ",editor.ValidTiles())
			quit(1)
			return
		print("MANUAL_POINT ",id," ",editor.EndTile)
		await process_frame
	var draft = loader.DebugCurrentCoasterDraft()
	var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,draft)
	if real.is_empty():
		quit(1)
		return
	var p:Vector3=real.lowest
	camera.look_at_from_position(p+Vector3(-3,9,24),p)
	await process_frame
	await process_frame
	RenderingServer.force_draw(false)
	root.get_texture().get_image().save_png(args[1]+"/manual_"+args[0]+".png")
	print("MANUAL_FLOOR ",id," ",real.minimum," ",real.buried)
	quit(0 if real.buried==0 and real.minimum>0 else 1)
