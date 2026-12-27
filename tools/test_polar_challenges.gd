# Xvfb, --fixed-fps 10. Use a fresh profile for each checkpoint paired with
# the Science travel save. All park edits use player input.
extends "res://tools/test_polar_expansion.gd"

func play_expanded(m,park):
	var saved_dir := "user://saves/Astra/water"
	var files := DirAccess.get_files_at(saved_dir)
	if files.size() != 1: return stop("one named Water save")
	var name := files[0]
	var expected = JSON.parse_string(FileAccess.get_file_as_string(saved_dir.path_join(name)))
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested"]:
		if park[field] != expected[field]: return stop("T0 after research "+field)
	for field in ["Visitors","Arrival","Vehicle","NextRide","Sales","Research","Rides"]:
		if park.VisitorState[field] != expected.VisitorState[field]: return stop("T0 after research "+field)
	if not loader.get_node("visitors").ResearchDone(2113): return stop("canoe research")
	if not await until(func(): return m.Number == 4,120,"mission 04 restored"): return
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_D, 9)
	await pan(KEY_Z, 5)
	shot("58_reloaded")
	if m.PromotionLevel!=3 or m.SharesOwned!=4900 or m.ChallengeStage(20)!=4: return stop("director history")
	match name:
		"Inc-O.otpsave": await place_wheel()
		"Inc-P.otpsave": await sell_drinks(m)
		"Inc-Q.otpsave": await hire_team(m)
		"Inc-R.otpsave":
			if "attendance" in OS.get_cmdline_user_args(): await attendance(m)
			else: await check_team(m,park)
		"Inc-T.otpsave": await complete_polar(m,park)
		_: return stop("unknown Water checkpoint")

func sell_drinks(m):
	if m.ChallengeStage(9)!=1 or m.ChallengeStage(3)!=1: return stop("two polar offers")
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not await polar_buy(cursor, "Shops", ["drink","boisson"], 2202, 26, [56,55,54,49,48,50,51,58], [27]): return
	if not await take_offer(m,9,"drink"): return
	for i in 112:
		await frames(36)
		if i%6==0: log_step("sales",str([m.ChallengeStage(3),m.ChallengeStage(9),m.ChallengeValue(3),m.ChallengeValue(9)]),loader.get_node("visitors").Describe())
		if m.ChallengeStage(9) not in [2,3]: break
	if m.ChallengeStage(9)!=4 or m.GoldenTickets!=3: return stop("thirty drinks")
	shot("59_drinks")
	if not await save_checkpoint("Q"): return
	print("POLAR_SALES challenge 9 won")
	quit(0)

func hire_team(m):
	if m.ChallengeStage(9)!=4 or m.ChallengeStage(3)!=1 or m.GoldenTickets!=3: return stop("challenge 9 and three tickets")
	await pan(KEY_Q,7)
	await pan(KEY_S,5)
	shot("60_plaza")
	for x in [49,55]:
		if not await hire_at("Entertainer",Vector2i(x,26)): return
	if not await hire_at("Handyman",Vector2i(47,25)): return
	var park = JSON.parse_string(loader.CapturePark())
	if not team_present(park): return stop("two entertainers and cleaner")
	if not await save_checkpoint("R"): return
	print("POLAR_TEAM hired")
	quit(0)

func team_present(park) -> bool:
	var roles=park.Staff.map(func(member): return member.Role)
	return roles.count("Entertainer")==2 and roles.count("Handyman")==1

func check_team(m,park):
	if not team_present(park) or m.ChallengeStage(9)!=4 or m.ChallengeStage(3)!=1 or m.GoldenTickets!=3: return stop("team and three tickets")
	var sales := 0
	for stand in park.VisitorState.Rides:
		if int(stand.TypeId)==2202: sales+=int(stand.Ride.Customers)
	if sales<88: return stop("preserved drink sales")
	await pan(KEY_Q,7)
	shot("60_plaza")
	if not await travel("science","AtlasPrevious",4): return
	await frames(36)
	if m.GoldenTickets!=3 or m.ChallengeStage(9)!=4: return stop("reward in Science")
	if not await travel("water","AtlasNext",3): return
	await frames(36)
	if m.GoldenTickets!=3 or m.ChallengeStage(9)!=4 or m.ChallengeStage(3)!=1: return stop("unique reward in Water")
	if not team_present(JSON.parse_string(loader.CapturePark())): return stop("team after travel")
	print("POLAR_TEAM and drinks after travel")
	quit(0)

func attendance(m):
	if m.ChallengeStage(9)!=4 or m.ChallengeStage(3)!=1 or m.GoldenTickets!=3 or m.PromotionLevel!=3 or m.SharesOwned!=4900: return stop("challenge 9 and three tickets")
	var guests=loader.get_node("visitors")
	await pan(KEY_Q,7)
	await pan(KEY_S,5)
	var peak:=0
	for i in 245:
		await frames(36)
		var total:=int(m.ChallengeValue(3))
		peak=maxi(total,peak)
		if i%12==0: log_step("attendance",str([total,peak]),guests.Describe())
		if total>=45: break
	if peak<45: return stop("attendance margin")
	shot("61_many")
	if not await save_checkpoint("S"): return
	if not await take_offer(m,3,"attendance"): return
	for i in 112:
		await frames(36)
		if i%6==0: log_step("attendance review",str([m.ChallengeStage(3),m.ChallengeValue(3)]),guests.Describe())
		if m.ChallengeStage(3) not in [2,3]: break
	if m.ChallengeStage(3)!=4 or m.GoldenTickets!=5: return stop("attendance won")
	shot("62_won")
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	if not await save_checkpoint("T"): return
	print("POLAR_WON ",m.Number," ",m.GoldenTickets)
	quit(0)


func complete_polar(m,park):
	if not team_present(park) or m.ChallengeStage(3)!=4 or m.ChallengeStage(9)!=4 or m.GoldenTickets!=5: return stop("two Water wins")
	if not await until(func(): return m.AwaitingStart, 200, "ready for Arabian"): return
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return
	shot("63_polar_ready")
	if not await use(control("mission_activate"), "proceed to Arabian"): return
	if not await until(func(): return m.Number==5, 1200, "mission 05"): return
	await frames(240)
	if not await until(func(): return root.get_camera_3d()==loader.get_parent().get_node("Camera"),1800,"gate"): return
	log_step("mission05", "Arabian",str([m.Number,m.GoldenTickets,m.SharesOwned]))
	shot("64_gate")
	if not await save_checkpoint("U"): return
	if not await travel("arabian","AtlasNext",1): return
	await frames(240)
	if not await until(func(): return root.get_camera_3d()==loader.get_parent().get_node("Camera"),1800,"Arabian arrival"): return
	if not m.Here or m.Number!=5 or m.PromotionLevel!=3 or m.ChallengeStage(3)!=4 or m.ChallengeStage(9)!=4: return stop("mission 05 in Arabian")
	shot("65_arabian")
	if not await save_checkpoint("V"): return
	print("ARABIAN_REPLAY unlocked ",loader.ParkShadeOrigin," ",m.GoldenTickets)
	quit(0)
