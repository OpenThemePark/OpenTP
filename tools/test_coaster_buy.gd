# godot4 --path . --script res://tools/test_coaster_buy.gd -- <park> <out dir>
# Picks a coaster and one of its designs in the build window, places it, reloads it and removes the ride.
# Needs a window, an Inc data folder holding designs and a throwaway XDG_DATA_HOME.
extends SceneTree
var failures := 0
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func frames(n: int):
	for i in n: await process_frame
func shot(path: String):
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(path)
func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.set_value("campaign", "briefed", 0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await create_timer(9.0).timeout
	var controller: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	var dialog = root.find_children("*", "Control", true, false).filter(func(n):
		return n.get_script() and n.get_script().resource_path.ends_with("IncAttractDialog.cs"))[0]
	dialog.Open("rides")
	await frames(30)
	var found := false
	for tree in dialog.find_children("*", "Tree", true, false):
		if not tree.is_visible_in_tree() or not tree.get_root(): continue
		var item: TreeItem = tree.get_root().get_first_child()
		while item and not found:
			if item.get_first_child():
				tree.set_selected(item.get_first_child(), 0)
				tree.scroll_to_item(item)
				found = true
			item = item.get_next()
	check(found, "a coaster offers its designs")
	if found:
		await frames(60)
		await shot("%s/buy_%s.png" % [args[1], args[0]])
		dialog.ConfirmPlacement()
		await frames(10)
		var turns := int(OS.get_environment("OPENTPI_COASTER_TURNS")) % 4
		var file: String = loader.ChosenCoasterDesign
		var design := FileAccess.get_file_as_bytes(file)
		for step in turns:
			for pressed in [true,false]:
				var key := InputEventKey.new()
				key.keycode = KEY_W
				key.pressed = pressed
				root.push_input(key, true)
				await frames(2)
		print("DESIGN ",file.get_file()," turns ",turns," bytes ",design.size())
		var view := root.get_camera_3d()
		var original := view.global_transform
		view.set_process(false)
		var preview := root.find_child("cursor_preview",true,false)
		var centre := root.get_visible_rect().get_center()
		root.warp_mouse(centre)
		var motion := InputEventMouseMotion.new()
		motion.position = centre
		root.push_input(motion,true)
		var arrows: Array = []
		var arrow_tiles := []
		var funds: int = loader.ParkBalance
		var placed := false
		var tried := 0
		# The cursor is centred on the station. A three-cell stride misses the
		# narrow strip available for Alpine Twister in the starting Water park.
		var alpine := args[0]=="water" and file.get_file()=="Alpine Twister.cos" and turns==0
		var rows := range(25,34) if alpine else range(16,90,3)
		var columns := range(44,54) if alpine else range(16,110,3)
		for row in rows:
			for column in columns:
				if placed: break
				var spot := Vector2i(row,column)
				var target: Vector3 = loader.MapTileCentre(spot)
				view.look_at_from_position(target+Vector3(32,112,39),target)
				await frames(2)
				arrows = preview.get_children().filter(func(n):
					return n is MeshInstance3D and n.is_visible_in_tree() and n.get_surface_override_material(0) != null and n.get_surface_override_material(0).resource_name=="m_direct")
				if not arrows.is_empty():
					arrow_tiles=arrows.map(func(n):
						var fields := String(n.name).split("_")
						return Vector2i(int(fields[1]),int(fields[2])))
					print("DESIGN arrows ",spot," ",arrows.map(func(n): return [n.name,n.get_surface_override_material(0).get_shader_parameter("RotateQuarterTurns")]))
					await shot("%s/blueprint_%s.png" % [args[1], args[0]])
				controller.HandleObjectPlacementClick(spot)
				await frames(2)
				placed = loader.has_node("coaster")
				tried += 1
		view.global_transform = original
		view.set_process(true)
		check(arrows.size()==2 and arrows[0].get_surface_override_material(0)==arrows[1].get_surface_override_material(0),"both directional arrows visible with matching headings")
		check(placed, "the ride stands with its track")
		print("  spots tried ", tried)
		print("  paid ", funds - loader.ParkBalance)
		check(funds - loader.ParkBalance > 5000 and funds - loader.ParkBalance < 20000, "the ride and its track are paid once")
		if placed:
			check(loader.has_node("coaster/train"), "a train runs on it")
			var track = loader.get_node("coaster")
			var rides: Array = loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("track") and n.has_meta("footprint"))
			check(rides.size()==1,"a single station owns the design")
			if rides.size()!=1:
				quit(1)
				return
			var ride: Node3D = rides[0]
			var data = JSON.parse_string(loader.CapturePark())
			var plans: Array = data.Objects.filter(func(o): return o.get("Track") != null)
			check(plans.size()==1,"a saved design")
			if plans.size()!=1:
				quit(1)
				return
			var saved = plans[0]
			print("DESIGN angle ",saved.Angle," ride ",saved.TypeId," origin ",saved.TopLeft," pylons ",saved.Track.Pylons.size())
			check(int(saved.Angle)==(4-turns)%4*90,"saved station angle")
			check(design.size()>=12968 and design.decode_s32(140)==int(saved.TypeId),"catalogue object matches saved station")
			if design.size()>=12968:
				var count := design.decode_s32(12964)
				print("DESIGN source ",count," first ",design.decode_s32(12968)," ",design.decode_s32(12972))
				check(funds-loader.ParkBalance==design.decode_s32(144),"exact catalogue price")
				check(saved.Track.Pylons.size()==count+3,"three fixed station points before the design")
				if saved.Track.Pylons.size()==count+3:
					var oriented := true
					for i in count:
						var x := design.decode_s32(12968+10*i)
						var y := design.decode_s32(12972+10*i)
						var expected: Vector2i = [Vector2i(y,x),Vector2i(x,-y),Vector2i(-y,-x),Vector2i(-x,y)][turns]
						var actual = saved.Track.Pylons[3+i]
						if Vector2i(actual.X,actual.Y) != expected:
							print("DESIGN mismatch ",i," ",expected," ",actual)
							oriented = false
							break
					check(oriented,"all catalogue pylons follow the station")
			var markers = ride.get_meta("coaster_station", [])
			var track_markers = track.get_meta("coaster_station", [])
			check(markers.size()==3 and track_markers.size()==3,"station and track markers")
			if markers.size()==3 and track_markers.size()==3:
				var ends := [loader.MapTileAt(markers[0]),loader.MapTileAt(markers[2])]
				print("DESIGN ends ",ends," arrows ",arrow_tiles)
				check(ends[0]!=ends[1] and ends.all(func(cell):return arrow_tiles.has(cell)), "both fixed supports match the preview arrows")
				for i in 3:
					check(markers[i].distance_to(track_markers[i])<0.001,"rail meets station marker "+str(i))
			var camera := Camera3D.new()
			root.add_child(camera)
			var middle := Vector3.ZERO
			var parts: Array = loader.get_node("coaster").get_children().filter(func(n): return n is MeshInstance3D)
			for part in parts: middle += part.global_position
			middle /= parts.size()
			print("  track middle ", middle, " ride ", ride.name, " ", ride.global_position)
			camera.look_at_from_position(middle + Vector3(130, 140, 130), middle)
			camera.current = true
			await frames(30)
			await shot("%s/placed_%s.png" % [args[1], args[0]])
			if markers.size()==3:
				var axis: Vector3=(markers[2]-markers[0]).normalized()
				camera.look_at_from_position(markers[1]+axis.cross(Vector3.UP)*75+Vector3.UP*15,markers[1])
				await frames(2)
				await shot("%s/station_%s.png" % [args[1], args[0]])
			var snapshot: String = loader.CapturePark()
			var remaining: int = loader.ParkBalance
			camera.current = false
			loader.LoadPark(snapshot)
			await create_timer(12.0).timeout
			var reloaded = JSON.parse_string(loader.CapturePark())
			var after: Array = reloaded.Objects.filter(func(o): return o.get("Track") != null)
			check(after.size()==1 and after[0].Track==saved.Track and after[0].Angle==saved.Angle,"saved ride and track retain their orientation")
			check(loader.ParkBalance==remaining,"restore does not charge a second time")
			check(loader.has_node("coaster/train"),"train present after reloading")
			rides = loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("track") and n.has_meta("footprint"))
			if rides.size()!=1:
				check(false,"one station after restoring")
				quit(1)
				return
			ride=rides[0]
			ride.queue_free()
			await frames(5)
			check(not loader.has_node("coaster"), "the track goes with the ride")
	print("FAILURES ", failures)
	quit(failures)
