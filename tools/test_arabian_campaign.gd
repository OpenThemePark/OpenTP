# Use the mission 05 Arabian save with both older parks as travel saves.
extends "res://tools/test_water_swamp.gd"

func run():
	if OS.get_cmdline_user_args()[0] == "resume":
		await super.run()
		return
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return
	var m = root.find_child("ParkMissions",true,false)
	var park = JSON.parse_string(loader.CapturePark())

	var dir := "user://saves/Astra/arabian"
	var expected=JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(DirAccess.get_files_at(dir)[0])))
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if park[field]!=expected[field]: return stop("T0 Arabian "+field)
	var current:=5
	for entry in park.Campaign:
		if entry.Section=="campaign" and entry.Key=="mission": current=int(entry.Value)
	if not await until(func(): return m.Number==current, 120, "Arabian mission restored"): return
	if current==8:
		await back_to_science(m,park)
		return
	if current==7:
		await frames(120)
		await finances(m,park)
		return
	if current==6:
		await frames(120)
		await boulders(m,park)
		return
	if m.GoldenTickets!=5 or m.PromotionLevel!=3 or m.SharesOwned!=4900 or m.ChallengeStage(3)!=4 or m.ChallengeStage(9)!=4: return stop("polar awards after reload")
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	shot("66_Arabian")
	if park.Objects.is_empty(): await works(m)
	else: await crew(m)

func works(m):
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	if not await use(label_button(["Path", "Chemin"]), "path"): return
	for pt in [Vector2i(47,20),Vector2i(47,26),Vector2i(44,26),Vector2i(51,26)]:
		if not await tile(pt): return
	shot("67_path")
	if not await use(label_button(["Select", "Sélection"]), "select"): return
	if not await room_and_hire(false): return
	if not await start_first_project(): return
	var visitors=loader.get_node("visitors")
	if not await until(func(): return visitors.ResearchDone(3700),3500,"rocks research"): return
	shot("68_rocks")
	if not await save_checkpoint("W"): return
	print("ARABIAN_PLAY rocks research")
	quit(0)

func crew(m):
	if not loader.get_node("visitors").ResearchDone(3700): return stop("rocks after reload")
	if not await room_and_hire(true,"Handyman"): return
	for x in [46,47,48,49]:
		if not await hire_at("Mechanic",Vector2i(x,26)): return
		await frames(24)
	var park = JSON.parse_string(loader.CapturePark())
	log_step("crew","four engineers",str(park.Staff.map(func(a):return [a.Role,a.Experience])))
	if park.Staff.size()!=6: return stop("six staff")
	if not await save_checkpoint("X"): return
	await train(m)

func train(m,again:=false):
	if not await use(control("giz_staff"), "staff"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2], "training"): return
	await frames(8)
	shot("69_training")
	var jobs := [0,0,0,2,2] if again else [8,3,3,6,6]
	for index in jobs.size():
		if jobs[index]==0: continue
		var options = root.find_children("*","OptionButton",true,false).filter(func(o):
			return o.is_visible_in_tree() and o.item_count > 0 and o.get_item_id(0) in [1,7])
		if options.size()!=5 or options[index].disabled: return stop("available course "+str(index))
		if not await use(options[index],"course "+str(jobs[index])): return
		var popup: PopupMenu = options[index].get_popup()
		var item := popup.get_item_index(jobs[index])
		if not popup.visible or item<0: return stop("course popup")
		var at := Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (0.5 + item) / popup.item_count)
		log_step("course", popup.get_item_text(item), str(at))
		await click(at)
		await frames(7)
	shot("70_courses")
	await key(KEY_ESCAPE)
	if not await until(func():return m.AwaitingStart, 4000, "rock team trained"): return
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return
	shot("71_rock_team")
	if not await use(control("mission_activate"), "clear rocks"): return
	if again:
		if not await until(func():return m.Number==7,2400,"mission 07"): return
		if m.GoldenTickets!=3 or loader.ObstacleState(3701)!="solved": return stop("boulders cleared for one ticket")
		await frames(75)
		shot("74_mission07")
		if not await save_checkpoint("Z"): return
		print("ARABIAN_PLAY mission 07")
		quit(0)
		return
	if not await until(func(): return m.Number==6,2400,"mission 06"): return
	if m.GoldenTickets!=4 or loader.ObstacleState(3700)!="solved": return stop("rock cleared for one ticket")
	await frames(75)
	shot("72_cleared")
	if not await save_checkpoint("Y"): return
	print("ARABIAN_PLAY rock cleared")
	quit(0)

func boulders(m,park):
	if m.GoldenTickets!=4 or loader.ObstacleState(3700)!="solved" or m.SharesOwned!=4900: return stop("first rocks after reload")
	var abilities=park.Staff.map(func(worker):return int(worker.Ability))
	if abilities!=[0,8,3,3,6,6]: return stop("trained crew "+str(abilities))
	var visitors=loader.get_node("visitors")
	if not await start_first_project(): return
	if not await until(func():return visitors.ResearchDone(3701),3500,"boulder research"): return
	shot("73_boulders")
	await train(m,true)

func finances(m,park):
	var abilities=park.Staff.map(func(worker):return int(worker.Ability))
	if abilities!=[0,8,3,3,2,2] or m.GoldenTickets!=3 or m.PromotionLevel!=3 or m.SharesOwned!=4900: return stop("mission 07 crew and rewards "+str(abilities))
	if not loader.get_node("visitors").ResearchDone(3701) or loader.ObstacleState(3701)!="solved": return stop("second rock after load")
	for item in loader.find_children("*","Node3D",true,false):
		if item.has_meta("special_footprint"): print("FIXED ",item.name," ",item.global_position," ",item.get_meta("special_footprint"))
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	shot("75_park")
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return
	shot("76_balance")
	if not await use(control("mission_dismiss"),"dismiss"): return
	if not await use(control("giz_attract"), "attractions"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0], "catalogue"): return
	await frames(12)
	for t in root.find_children("*","Tree",true,false):
		if not t.get_root(): continue
		for row in t.get_root().get_children():
			print("CHOICE ",t.name," ",row.get_text(0)," ",row.get_text(1))
	await key(KEY_ESCAPE)
	print("ARABIAN_PLAY mission 07 restored")
	quit(0)

# From the actual 08 checkpoint in Arabian. Check the park clocks as
# soon as the atlas hands the controls back to the player.
func back_to_science(m,park):
	if m.GoldenTickets!=4 or m.SharesOwned!=7400 or m.PromotionLevel!=4 or m.ChallengeStage(28)!=4: return stop("Genie reward restored")
	if park.VisitorState.Rides.size()!=1 or park.VisitorState.Rides[0].TypeId!=3109: return stop("Genie saved")
	var ride=park.VisitorState.Rides[0].Ride
	if ride.Customers<1 or ride.Takings!=25*ride.Customers: return stop("Genie sales")
	await frames(120)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	await pan(KEY_Q,21)
	shot("82_Genie")
	if not await travel("water","AtlasPrevious",3): return
	var water=JSON.parse_string(loader.CapturePark())
	if water.Turn<10906 or water.Turn>10910 or water.Staff.size()!=7 or water.Objects.size()!=9: return stop("Water resumed")
	await frames(60)
	if m.Number!=8 or m.GoldenTickets!=4 or m.ChallengeStage(28)!=4 or m.ChallengeStage(9)!=4: return stop("Water progress")
	shot("83_Water")
	if not await travel("science","AtlasPrevious",4): return
	var science=JSON.parse_string(loader.CapturePark())
	if science.Turn<8763 or science.Turn>8767 or science.Staff.size()!=5 or science.Objects.size()!=6: return stop("Science resumed")
	if not science.VisitorState.Bumpers.World.Rides.any(func(r):return r.Type==-11 and r.Vehicles==6): return stop("lake boats")
	await frames(90)
	if m.Number!=8 or not m.Here or m.GoldenTickets!=4 or m.PromotionLevel!=4 or m.SharesOwned!=7400: return stop("mission 08 in Science")
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"): return
	shot("84_trees")
	if not await use(control("mission_dismiss"),"dismiss"): return
	if not await save_checkpoint("G"): return
	print("ARABIAN_PLAY three parks restored")
	quit(0)
