extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=10 or not m.Here or m.PromotionLevel!=4 or m.GoldenTickets!=5 or m.ChallengeStage(13)!=4:return stop("target checks")
	var live = JSON.parse_string(loader.CapturePark()).VisitorState
	var first=live.Rides.filter(func(r):return r.TypeId==1140)[0].Ride.Customers
	await frames(120)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,8)
	shot("96_growth")
	print("TARGET_RESTORED ",first)
	for i in 360:
		await frames(48)
		if i%6==0: log_step("target",str(m.AwaitingStart),loader.get_node("visitors").Describe())
		if m.AwaitingStart:break
		if i in [55,125,205,300]:
			var now=JSON.parse_string(loader.CapturePark()).VisitorState
			if not now.Rides.any(func(r):return r.TypeId==1140 and r.Ride.Customers>first):return stop("bumper cycle")
			if not await save_checkpoint(["O","P","Q","R"][[55,125,205,300].find(i)]):return false
	if not await save_checkpoint("S"):return false
	if not m.AwaitingStart:return stop("mission target")
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"): return false
	shot("97_ready")
	if not await use(control("mission_activate"),"proceed"): return false
	if not await until(func():return m.Number==11,1200,"mission 11"): return false
	await frames(120)
	shot("98_next")
	if not await save_checkpoint("T"):return false
	print("SCIENCE_TARGET 11")
	return true
