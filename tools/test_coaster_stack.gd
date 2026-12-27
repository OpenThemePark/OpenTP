# Disposable Science park. Compare every .cos level against its rendered
# orientation, base, animated splice and track contact in all four turns.
extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals","science",true)
	seen.set_value("campaign","briefed",0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 12:await process_frame
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
	var tested := 0
	for file in loader.CoasterDesigns():
		if file.get_file() not in ["Log Racer.cos","The Chute.cos"]:continue
		var bytes := FileAccess.get_file_as_bytes(file)
		for turn in 4:
			var track = loader.DebugCatalogueTrack(file,turn,Vector2i(44,40))
			if not track:
				print("STACK_NO_PLACEMENT ",file," ",turn)
				quit(1)
				return
			var station = track.get_meta("audit_station")
			var train = loader.TrainOf(station)
			var points:PackedVector3Array=train.get_meta("debug_rail_markers")
			var focus := audit(track,bytes,points,turn)
			if not focus.is_finite():
				print("STACK_FAIL ",file," ",turn)
				quit(1)
				return
			if turn == 0:
				camera.look_at_from_position(focus+Vector3(32,13,39),focus)
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/stack_"+file.get_file()+".png")
			station.free()
			await process_frame
			tested+=1
	print("STACK_RENDER_OK ",tested)
	quit(0 if tested == 8 else 1)

func audit(track:Node3D, bytes:PackedByteArray, points:PackedVector3Array, turn:int)->Vector3:
	var count := bytes.decode_s32(12964)
	if points.size()!=3+count:return Vector3.INF
	var pos := 12968+10*count
	var groups:={}
	for j in count:
		var cell:=Vector2i(bytes.decode_s32(12968+j*10),bytes.decode_s32(12972+j*10))
		var k:=bytes.decode_s32(pos+4)
		var yaw:=bytes.decode_float(pos+8)-turn*PI/2
		var phase:=bytes.decode_float(pos+12)
		if not groups.has(cell):groups[cell]={}
		groups[cell][k]=[j+3,yaw,phase]
		pos+=28+4*bytes.decode_s32(pos+24)
	var checked:=0
	var worst:=0.0
	var minimum:=1.0
	var largest:=-1.0
	var focus:=Vector3.INF
	for cell in groups:
		var floors:Dictionary=groups[cell]
		if floors.size()==1:continue
		var previous:=0.0
		var previous_yaw:=0.0
		for k in floors.size():
			var entry:Array=floors[k]
			var point:=points[entry[0]]
			var yaw:float=entry[1]
			var phase:float=entry[2]
			var base:=point.y-11.0-phase*90.014183
			if k>0:
				worst=maxf(worst,absf(base-previous))
				var angle:=absf(angle_difference(yaw,previous_yaw))
				if angle>largest:
					largest=angle
					focus=point-Vector3.UP*18
			previous=base+32.719471+phase*90.004295
			previous_yaw=yaw
			var found:=0
			for part in track.get_children():
				if not part is MeshInstance3D or str(part.get_meta("dbg_model","")).to_lower()!="pylon.md2":continue
				# Rectangle11 has a corner origin. The local marker lies at X=5.04238.
				var p:Vector3=part.to_global(Vector3(5,0,-5))
				if absf(p.y-base)>.01 or Vector2(p.x-point.x,p.z-point.z).length()>.05:continue
				var heading:Vector3=-part.global_basis.z.normalized()
				minimum=minf(minimum,heading.dot(Vector3(sin(yaw),0,-cos(yaw))))
				var high:=-INF
				var low:=INF
				for v:Vector3 in part.mesh.get_faces():
					high=maxf(high,v.y)
					low=minf(low,v.y)
				worst=maxf(worst,absf(low-.009995))
				var expected:=9.977322+90*phase if k==floors.size()-1 else 32.295715+90.004295*phase
				worst=maxf(worst,absf(high-expected))
				found+=1
			if found!=1:
				print("STACK_MISSING ",cell," level ",k," base ",base," instances ",found)
				return Vector3.INF
			checked+=1
	print("STACK_LEVELS ",checked," turn ",turn," worst ",worst," min_dot ",minimum," largest_turn_deg ",rad_to_deg(largest))
	return focus if checked in [15,16] and worst<.002 and minimum>.99999 else Vector3.INF
