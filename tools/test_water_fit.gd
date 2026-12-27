extends "res://tools/test_campaign_replay.gd"

func run():
	var args := OS.get_cmdline_user_args()
	var level := "water"
	out = args[-1]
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

	var missing = {"Alpine Twister.cos": [1, 3], "Arctic Mission.cos": [1], "Blizzard.cos": [1, 3], "Flight Of Fright.cos": [1, 3], "Ice Lord.cos": [3], "Raging Beast.cos": [1, 3], "Runaway Sleigh.cos": [1, 3], "The Drop.cos": [1, 3], "The High Seas.cos": [1, 3], "Tidalwave.cos": [1, 3], "Cavalier des mers.cos": [1], "Roue de l'infortune.cos": [0, 1, 3]}
	var attempts:=0
	var count:=0
	for file in loader.CoasterDesigns():
		for rotation in missing.get(file.get_file(),[]):
			var turn:=int(rotation)
			attempts+=1
			var track=loader.DebugCatalogueTrack(file,turn,Vector2i(44,40))
			if not track:
				print("WATER_NO_SPACE ",file.get_file()," ",turn)
				continue
			var station=track.get_meta("audit_station")
			if not preload("res://tools/coaster_clearance.gd").station_axis(loader.TrainOf(station),station,"coaster_station"):
				return stop("station alignment")
			var real:=preload("res://tools/coaster_floor_triangles.gd").measure(loader,track)
			if real.is_empty() or real.buried!=0 or real.minimum<=0:return stop("rail contact")
			count+=1
			print("WATER_MORE ",file.get_file()," ",turn," ",real.minimum)
			station.free()
			await process_frame
	print("WATER_EXPANDED ",attempts," ",count)
	quit(0 if attempts==22 and count==22 else 1)
