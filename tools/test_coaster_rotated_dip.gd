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
	var failures:=0
	var tested:=0
	var types=loader.DebugCoasterTypes()
	for id in types:
		for turn in 4:
			var draft=loader.DebugRotatedDip(id,turn,Vector2i(44,40))
			if not draft:
				print("DIP_NO_SITE ",id," ",turn)
				failures+=1
				continue
			await process_frame
			var report:=preload("res://tools/coaster_floor_triangles.gd").measure(loader,draft)
			var station:Node3D=draft.get_meta("audit_station")
			var rail:Curve3D=draft.get_meta("debug_open_rail")
			var station_dir:Vector3=rail.get_point_position(3)-rail.get_point_position(1)
			station_dir.y=0
			var aim:=1.0
			for i in [5,6]:
				for v:Vector3 in [-rail.get_point_in(i),rail.get_point_out(i)]:
					v.y=0
					aim=minf(aim,v.normalized().dot(station_dir.normalized()))
			var good:bool=not report.is_empty() and report.minimum>0 and report.buried==0 and aim>0.999
			print("DIP_PROOF ",id," ",turn," level ",draft.get_meta("audit_high")," aim ",aim," floor ",report," valid ",good)
			if not good: failures+=1
			tested+=1
			if not report.is_empty() and (turn==0 or not good):
				var pos:Vector3=report.lowest
				var side:=station_dir.normalized().cross(Vector3.UP)
				camera.look_at_from_position(pos+side*70+Vector3.UP*5,pos)
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/dip_"+str(id)+"_"+str(turn)+".png")
			loader.ClearTrackDraft()
			station.queue_free()
			await process_frame
	print("DIP_SUMMARY ",args[0]," tested ",tested," failures ",failures)
	quit(0 if failures==0 and tested==types.size()*4 and tested>0 else 1)
