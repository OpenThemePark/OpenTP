# Disposable data only. -- science|water|extended <empty capture dir>
# The third case uses the expanded Water save of test_water_fit.gd.
extends "res://tools/test_campaign_replay.gd"

func run():
	var args := OS.get_cmdline_user_args()
	var park := args[0]
	out = args[-1]
	if park == "extended":
		await resume_water()
		if failed: return
	else:
		var seen := ConfigFile.new()
		seen.set_value("arrivals",park,true)
		seen.set_value("campaign","briefed",0)
		seen.save("user://missions.cfg")
		var scene = load("res://scenes/main.tscn").instantiate()
		loader = scene.get_node("LevelLoader")
		loader.LevelName = park
		loader.PreloadCatalog = true
		root.add_child(scene)
		await frames(12)
	var science := park == "science"
	var design := "Loop DOWN.cos" if science else "Roue de l'infortune.cos"
	var anchors := [Vector2i(27,44),Vector2i(26,53),Vector2i(44,47),Vector2i(44,42)] if science else [Vector2i(56,76),Vector2i(59,94),Vector2i(31,49),Vector2i(63,84)]
	var turns := [0,1,2,3] if science else ([2] if park == "water" else [0,1,3])
	for file in loader.CoasterDesigns():
		if file.get_file() != design: continue
		var bytes := FileAccess.get_file_as_bytes(file)
		if bytes.size() < 12968: return stop("catalogue bytes")
		for turn in turns:
			var anchor: Vector2i = anchors[turn]
			var track = loader.DebugCatalogueTrack(file,turn,anchor)
			if not track: return stop("PC81 placement at "+str(anchor))
			var station = track.get_meta("audit_station")
			var train = loader.TrainOf(station)
			if not train: return stop("train")
			var markers: PackedVector3Array = train.get_meta("debug_rail_markers")
			var n := bytes.decode_s32(12964)
			if markers.size() != n+3: return stop("station and all .cos markers")
			var pos := 12968+10*n
			var ground_count := 0
			for i in n:
				var x := bytes.decode_s32(12968+10*i)
				var y := bytes.decode_s32(12972+10*i)
				var flag := bytes.decode_s32(pos)
				var kind := bytes.decode_s32(pos+4)
				var yaw: float = bytes.decode_float(pos+8)-turn*PI/2
				var phase := bytes.decode_float(pos+12)
				pos += 28+4*bytes.decode_s32(pos+24)
				if kind == 0: ground_count += 1
				if i+3 not in ([21,22] if science else [36,37]): continue
				var tile: Vector2i = anchor + [Vector2i(y,x),Vector2i(x,-y),Vector2i(-y,-x),Vector2i(-x,y)][turn]
				print("PYLON_CONTACT ",design," ",turn," ",i+3," ",tile)
				if not inspect_pylon(track,tile,(flag & 64)!=0,yaw,phase,markers[i+3]): return
			var plates: Array = track.find_children("PylonGround","MeshInstance3D",true,false)
			if plates.size() != ground_count+2: return stop("one plate per ground support, plus both station supports %d/%d" % [plates.size(),ground_count+2])
			print("PYLON_PLATES ",design," ",turn," ",plates.size())
			station.free()
			await process_frame
		print("PYLON_OK ",park," ",turns.size()*2)
		quit(0)
		return
	stop("missing design "+design)

func inspect_pylon(track: Node3D,tile: Vector2i,loop: bool,yaw: float,phase: float,marker: Vector3) -> bool:
	var name_md2 := "looppylon.md2" if loop else "stdpylon.md2"
	var centre: Vector3 = loader.MapTileCentre(tile)
	var axis := Vector3(sin(yaw),0,-cos(yaw))
	for support in track.get_children():
		if not support is MeshInstance3D or str(support.get_meta("dbg_model","")).to_lower() != name_md2: continue
		var delta: Vector3 = support.global_position-centre
		delta.y = 0
		if delta.length() > 0.002: continue
		var plate := support.get_node_or_null("PylonGround") as MeshInstance3D
		if not plate: continue
		if not plate.is_visible_in_tree() or not plate.mesh: return stop("hidden plate")
		var material := plate.get_surface_override_material(0) as ShaderMaterial
		if not material or not material.get_shader_parameter("Color") is Texture2D: return stop("plate texture")
		var points: PackedVector3Array = plate.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		if points.size()!=5 or plate.mesh.get_faces().size()!=12: return stop("four triangles")
		var low := INF
		var high := -INF
		var error := 0.0
		for i in 5:
			var p := plate.to_global(points[i])
			var reference := centre if i==4 else centre+Vector3(5 if i&1 else -5,0,-5 if i&2 else 5)
			if Vector2(p.x-reference.x,p.z-reference.z).length() > 0.002: return stop("plate inherited yaw")
			var gap: float = loader.DebugGroundClearance(p)
			if not is_finite(gap): return stop("terrain")
			error = maxf(error,absf(gap-0.01))
			if i==4: continue
			low = minf(low,p.y-gap)
			high = maxf(high,p.y-gap)
		var datum: float = support.global_position.y-(low+high)*0.5
		var dot_axis := axis.dot(-support.global_basis.z.normalized())
		var expected := Vector3(centre.x,(low+high)*0.5+90.0*phase+(5.641917 if loop else 8.729181),centre.z)
		if loop: expected -= 5.5562115*axis
		print("PYLON_MEASURE plate ",error," datum ",datum," axis ",dot_axis," head ",marker.distance_to(expected))
		if error > 0.003 or absf(datum)>0.003 or dot_axis<0.99999 or marker.distance_to(expected)>0.003: return stop("foot or head mismatch")
		return true
	return stop("missing support/plate "+str(tile))

func resume_water():
	var level := "water"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel==level,600,"park"):return
	var source := "user://saves/Astra/"+level
	var expected=JSON.parse_string(FileAccess.get_file_as_string(source.path_join(DirAccess.get_files_at(source)[0])))
	var actual=JSON.parse_string(loader.CapturePark())
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if actual[field]!=expected[field]:return stop("first frame "+field)
	await frames(120)
