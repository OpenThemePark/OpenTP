# Launch Jouer-Polaire.sh with --script res://tools/test_polar_resume.gd -- <shots>
extends "res://tools/test_water_travel.gd"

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
	if not await until(func(): return loader.CurrentLevel == "water", 600, "polar"): return
	var m = root.find_child("ParkMissions",true,false)
	var park = JSON.parse_string(loader.CapturePark())
	if loader.get_node("visitors").ResearchDone(2113):
		await play_expanded(m,park)
		return
	var director: bool = park.Turn == 3217
	var built: bool = park.Turn == 3094 or director
	if built:
		var file := "user://saves/Astra/water/Polaire-Ouvert.otpsave"
		if director: file = file.get_base_dir().path_join("Inc-04.otpsave")
		var expected = JSON.parse_string(FileAccess.get_file_as_string(file))
		for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested"]:
			if park[field] != expected[field]: return stop("T0 polar "+field)
		for field in ["Visitors","Arrival","Vehicle","NextRide","Sales","Research","Rides"]:
			if park.VisitorState[field] != expected.VisitorState[field]:
				print("POLAR_DIFF ",JSON.stringify(park.VisitorState[field]))
				return stop("T0 polar "+field)
		if park.Account.Balance != (43099 if director else 43069) or park.VisitorState.Visitors.People.size() != 15: return stop("polar visitors")
		if park.VisitorState.Rides.map(func(s): return int(s.Ride.Customers)) != [2,(6 if director else 5),4,4,0]: return stop("polar customers")
	else:
		if park.Account.Balance != 48674 or park.Turn != 1701 or park.Paths.size() != 15: return stop("saved Water")
		if park.Staff.map(func(s): return int(s.Ability)) != [0,11,12]: return stop("two trained gardeners")
	if not loader.get_node("visitors").ResearchDone(2700): return stop("swamp research")
	# The park is restored synchronously. ParkMissions observes the level on its next update.
	if not await until(func(): return m.Number == 4, 120, "mission 04 restored"): return
	if m.Number != 4 or m.PromotionLevel != (3 if director else 2) or m.SharesOwned != (4900 if director else 2900) or m.GoldenTickets != 1: return stop("saved progress")
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	shot("01_water")
	if director:
		await play_director(m)
		return
	if built:
		await play_open(m)
		return
	await play_polar()

func play_open(m):
	if m.ChallengeStage(3) != 1: return stop("offer 3 restored")
	var visitors = loader.get_node("visitors")
	log_step("polar resume","eight drinks before reload",visitors.Describe())
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 8)
	shot("04_reopen")
	for i in 35:
		await frames(36)
		var rides = JSON.parse_string(loader.CapturePark()).VisitorState.Rides
		if rides[2].Ride.Customers + rides[3].Ride.Customers > 8:
			print("POLAR_RESUME new drink sold after restart")
			quit(0)
			return
	return stop("another drink after resume")

func play_polar():
	var m = root.find_child("ParkMissions",true,false)
	var park: Dictionary
	if not await travel("science","AtlasPrevious",4): return
	await frames(60)
	park = JSON.parse_string(loader.CapturePark())
	if park.Objects.size() != 5 or park.Staff.size() != 3 or gardener().Ability != 10: return stop("saved Science")
	if m.Number != 4 or m.GoldenTickets != 1 or m.ChallengeStage(14) != 4: return stop("progress after return")
	shot("02_science")
	if not await travel("water","AtlasNext",3): return
	await frames(100)
	park = JSON.parse_string(loader.CapturePark())
	if park.Objects.size() != 2 or park.Staff.size() != 3 or m.Number != 4 or m.GoldenTickets != 1: return stop("independent Water")
	shot("03_return")
	print("POLAR_RESUME round trip")
	quit(1 if failed else 0)

func play_director(m):
	if m.ChallengeStage(3) != 1 or m.ChallengeStage(20) != 4: return stop("two challenge records")
	if not await travel("science","AtlasPrevious",4): return
	var park = JSON.parse_string(loader.CapturePark())
	# The Atlas click releases after eight frames. The loader logs the exact restored turn.
	if park.Turn < 8763 or park.Turn > 8767 or park.Account.Balance != 44794: return stop("science clock and cash")
	if park.VisitorState.Rides.size()!=4 or park.VisitorState.Rides[3].Ride.Customers != 18: return stop("lake customer history")
	if not park.VisitorState.Bumpers.World.Rides.any(func(r): return r.Type == -11 and r.Vehicles == 6): return stop("boats recovered")
	await frames(55)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Q,21)
	shot("05_science_lake")
	if not await travel("water","AtlasNext",3): return
	await frames(50)
	if m.Number != 4 or m.PromotionLevel != 3 or m.GoldenTickets != 1 or m.SharesOwned != 4900 or m.ChallengeStage(3) != 1: return stop("director after travel")
	if not await use(control("giz_attract"), "attractions"): return
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "laboratory"): return
	if not await use(control("ResearchStart"), "start"): return
	var projects: Tree = control("ResearchProjects")
	if not projects: return stop("project list")
	for row in projects.get_root().get_children():
		print("POLAR_PROJECT ",row.get_text(0)," ",row.get_text(2)," ",row.get_text(4))
	print("POLAR_RESUME director round trip")
	quit(0)

func play_expanded(_m,_park):
	stop("Use test_polar_challenges for a researched Water save")
