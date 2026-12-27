extends "res://tools/test_science_wateride.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	var plane=loader.get_node_or_null("ScienceFlight")
	if not plane or not plane.visible:return stop("plane visible on restore")
	var start=plane.global_position
	await frames(120)
	if m.ChallengeStage(22)!=4 or m.GoldenTickets!=3 or m.SharesOwned!=15300 or m.Awards!=6:return stop("High Flyer award restored")
	print("TOUR start ",start," ",plane.global_position)
	if plane.global_position.distance_to(start)<1:return stop("moving plane")
	for i in 4:await key(KEY_DOWN)
	var initial=JSON.parse_string(loader.CapturePark())
	var begin=initial.VisitorState.Rides.filter(func(r):return r.TypeId==1170)[0]
	if begin.Ride.Customers!=18 or begin.Ride.Takings!=630:return stop("saved fares")
	var observed=false
	for i in 100:
		var data=JSON.parse_string(loader.CapturePark())
		var flight=data.VisitorState.Rides.filter(func(r):return r.TypeId==1170)[0]
		var tour=flight.Script.Tour
		var bytes=Marshalls.base64_to_raw(tour.Image)
		if tour.Random!=data.VisitorState.Visitors.Random:return stop("park RNG")
		if i%6==0:print("TOUR live ",data.Turn," ",bytes.decode_s32(0xdc)," ",bytes.decode_s32(0x48)," ",flight.Ride.Customers," ",flight.Ride.Takings," ",plane.global_position)
		if not observed and bytes.decode_s32(0xdc)==3 and bytes.decode_s32(0x48)==9:
			await centre_palace(Vector2(plane.global_position.x,-plane.global_position.z)/10 + Vector2(0,10))
			# Flight turns depend on the park RNG. Track the live screen position
			# with the same park controls if the initial pan missed the plane.
			for attempt in 45:
				var camera=root.get_camera_3d()
				var at:Vector2=camera.unproject_position(plane.global_position)
				if not camera.is_position_behind(plane.global_position) and Rect2(260,175,1400,680).has_point(at):
					break
				if attempt==44:return stop("plane inside viewport")
				if absf(at.x-960)>absf(at.y-515):
					await pan(KEY_D if at.x>960 else KEY_Q,2)
				else:
					await pan(KEY_S if at.y>515 else KEY_Z,2)
			print("TOUR camera ",root.get_camera_3d().unproject_position(plane.global_position)," ",plane.global_position," ",plane.get_child_count())
			shot("224_flight")
			observed=true
		if flight.Ride.Customers>=27:
			if flight.Ride.Takings!=flight.Ride.Customers*35:return stop("one fare per passenger")
			print("TOUR disembarked ",data.Turn," ",flight.Ride.Customers," ",flight.Ride.Takings)
			break
		await frames(20)
		if i==99:return stop("nine riders landed")
	if not observed:return stop("cruise")
	if not await travel("water","AtlasNext",3):return false
	await frames(120)
	if loader.get_node_or_null("ScienceFlight"):return stop("old plane removed")
	if not await travel("arabian","AtlasNext",1):return false
	await frames(120)
	if not m.Here or m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=15300:return stop("all shares in Arabian")
	if not await save_checkpoint("S"):return false
	print("TOUR returned ",loader.ParkTurn," ",m.SharesOwned," ",m.GoldenTickets," ",m.Awards," ",loader.ParkBalance)
	return true
