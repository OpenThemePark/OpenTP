extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	var site=loader.get_node("rides/gokarts")
	await centre_palace(Vector2(19,68))
	if not await open_palace(site,106):return
	var length=control("Duration")
	if not length or not length.is_visible_in_tree():return stop("kart duration")
	print("SCARAB settings ",length.min_value," ",length.value," ",length.max_value," ",control("Speed").value)
	if not await use(control("DurationMore"),"extra lap"):return
	shot("215_extra_lap")
	if length.value!=4:return stop("four laps")
	await key(KEY_ESCAPE)
	await frames(24)
	print("SCARAB new rating ",m.ChallengeValue(27))
	if m.ChallengeStage(27)==1 and not await take_offer(m,27,"performance"):return
	for i in 200:
		if i%6==0:
			var state=JSON.parse_string(loader.CapturePark())
			var ride=state.VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0].Ride
			var circuit=state.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-4)[0]
			print("SCARAB race ",state.Turn," ",m.ChallengeStage(27)," ",m.ChallengeValue(27)," ",ride.Customers," ",ride.Queue.size()," ",circuit.State," ",circuit.Vehicles," ",ride.get("Satisfaction",-1))
		if m.ChallengeStage(27) not in [2,3]:break
		await frames(24)
	if m.ChallengeStage(27)!=4 or m.SharesOwned!=14300 or m.GoldenTickets!=3:return stop("Scarabs victory")
	shot("216_scarab_win")
	if not await save_checkpoint("L"):return
	print("SCARAB won ",loader.ParkTurn," ",m.SharesOwned," ",m.GoldenTickets)
	quit(1 if failed else 0)
