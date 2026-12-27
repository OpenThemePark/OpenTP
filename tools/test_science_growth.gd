# Resume the named Science save after the river works, with the other parks
# in their travel slots. Inputs only, --fixed-fps 10.
extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=10 or not m.Here or m.GoldenTickets!=2 or m.SharesOwned!=7400 or m.PromotionLevel!=4: return stop("mission 10 progress")
	var park=JSON.parse_string(loader.CapturePark())
	var skills=park.Staff.map(func(a):return int(a.Ability))
	if skills.count(2)!=2 or skills.count(13)!=2 or loader.ObstacleState(1702)!="solved": return stop("river crew")
	for id in [3,9,14,20,28]:
		if m.ChallengeStage(id)!=4: return stop("recorded win "+str(id))
	if not park.VisitorState.Bumpers.World.Rides.any(func(r):return r.Type==-11 and r.Vehicles==6): return stop("lake boats")
	await frames(120)
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"): return false
	shot("88_mission10")
	if not await use(control("mission_dismiss"),"dismiss"): return false
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,8)
	shot("89_science")
	log_step("Science",str([m.ChallengeStage(13),m.ChallengeValue(13)]),loader.get_node("visitors").Describe())
	print("SCIENCE_GROWTH mission 10 restored")
	return true
