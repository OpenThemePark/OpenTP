extends "res://tools/test_science_wateride.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	var shares=m.SharesOwned
	var tickets=m.GoldenTickets
	await frames(120)
	for i in 4:await key(KEY_DOWN)
	await centre_palace(Vector2(37,61))
	if not await open_palace(loader.get_node("rides/wateride"),106):return false
	var length=control("Duration")
	var speed=control("Speed")
	if not length or not speed:return stop("duration and speed")
	print("RIVER settings ",length.min_value," ",length.value," ",speed.value," ",speed.max_value)
	for i in int(length.value-length.min_value):
		if not await use(control("DurationLess"),"shorten course"):return false
	for i in int(minf(75,speed.max_value)-speed.value):
		if not await use(control("SpeedMore"),"accelerate"):return false
	shot("217_water_speed")
	await key(KEY_ESCAPE)
	await frames(24)
	var entered=false
	for i in 225:
		var state=JSON.parse_string(loader.CapturePark())
		var ride=state.VisitorState.Rides.filter(func(r):return r.TypeId==1160)[0].Ride
		var circuit=state.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-5)[0]
		if i%6==0:print("RIVER race ",state.Turn," ",m.ChallengeStage(8)," ",m.ChallengeValue(8)," ",ride.Customers," ",ride.Queue.size()," ",circuit.State," ",circuit.Vehicles," ",circuit.get("SpeedPercent",-1))
		if not entered and m.ChallengeStage(8)==1 and ride.Queue.size()>=4:
			if not await take_offer(m,8,"popularity"):return false
			entered=true
		if entered and m.ChallengeStage(8) not in [2,3]:break
		await frames(24)
	if m.ChallengeStage(8)!=4 or m.SharesOwned!=shares+600 or m.GoldenTickets!=tickets+1:return stop("water circuit prize")
	shot("218_river_win")
	if not await save_checkpoint("N"):return false
	print("RIVER won ",loader.ParkTurn," ",m.SharesOwned," ",m.GoldenTickets)
	return true
