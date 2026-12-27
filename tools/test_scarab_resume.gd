extends "res://tools/test_science_drainage.gd"

func build(m,park):
	var kart=park.VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0].Ride
	var arena=park.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-4)[0]
	if kart.Customers!=9 or kart.Takings!=225 or arena.Vehicles!=4:return stop("saved kart race")
	if m.ChallengeStage(27)!=4 or m.SharesOwned!=14300 or m.GoldenTickets!=3:return stop("saved reward")
	var cam=root.get_camera_3d()
	var dx=19-cam.global_position.x/10
	var dy=68+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))
	shot("219_kart_resume")
	for i in 75:
		await frames(24)
		kart=JSON.parse_string(loader.CapturePark()).VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0].Ride
		if kart.Customers>=13:break
	if kart.Customers<13 or kart.Takings!=kart.Customers*25:return stop("finish saved race")
	if m.ChallengeStage(27)!=4 or m.GoldenTickets!=3 or m.SharesOwned!=14300:return stop("no repeated prize")
	print("SCARAB restored ",loader.ParkTurn," ",kart.Customers," ",kart.Takings," ",m.SharesOwned)
	if OS.get_environment("OPENTPI_VERIFY_INSTALL")=="1":
		quit(1 if failed else 0)
		return
	await super.build(m,park)
