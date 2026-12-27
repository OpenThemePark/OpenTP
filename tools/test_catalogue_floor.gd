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
	var files = loader.CoasterDesigns()
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
	var tested := 0
	var covered := {}
	var buried := 0
	for file in files:
		for turn in 4:
			var track = loader.DebugCatalogueTrack(file,turn,Vector2i(44,40))
			if not track:
				print("NO_PLACEMENT ",file.get_file()," ",turn)
				continue
			var station = track.get_meta("audit_station")
			if not preload("res://tools/coaster_clearance.gd").station_axis(loader.TrainOf(station),station,"coaster_station"):
				print("FAIL station direction ",file," ",turn)
				quit(1)
				return
			var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,track)
			if real.is_empty():
				print("FAIL no measurable terrain below ",file)
				quit(1)
				return
			tested += 1
			covered[file] = true
			buried += real.buried
			if turn == 0 or real.buried or file.get_file()=="Loop DOWN.cos":
				var pos: Vector3 = real.lowest
				var eye := Vector3(37,18,26)
				if file.get_file()=="Loop DOWN.cos": eye = Vector3(3,3,13).rotated(Vector3.UP,turn*PI/2)
				camera.look_at_from_position(pos+eye,pos+Vector3.UP*2)
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/"+file.get_file()+str(turn)+".png")
			if file.get_file()=="Loop DOWN.cos":
				for side in [0,1,2]:
					var alternative := [Vector3(-10,3,-4),Vector3(-2,3,-16),Vector3(13,2,1)][side] as Vector3
					camera.look_at_from_position(real.lowest+alternative.rotated(Vector3.UP,turn*PI/2),real.lowest+Vector3.UP*2)
					await process_frame
					await process_frame
					RenderingServer.force_draw(false)
					root.get_texture().get_image().save_png(args[1]+"/hollow_"+str(turn)+"_"+str(side)+".png")
			track.get_meta("audit_station").free()
			await process_frame
	print("CATALOGUE_FLOOR ",args[0]," tested ",tested," of ",files.size()*4," buried ",buried)
	quit(0 if covered.size() == files.size() and (args[0] == "water" or tested == files.size()*4) and tested > 0 and buried == 0 else 1)
