extends "res://tools/test_arabian200.gd"

func build(m,park):
	var kart=park.VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0]
	var circuit=park.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-4)[0]
	print("REPAIR start ",park.Turn," ",kart.Status," ",kart.Ride.Condition," ",circuit.State," ",circuit.Condition," ",circuit.Aboard)
	if kart.Status!=2 or circuit.State!=2 or circuit.Condition!=2 or circuit.Aboard!=4:return stop("saved breakdown in motion")
	if kart.Ride.Customers!=13 or kart.Ride.Takings!=325:return stop("no payment during breakdown")
	await centre_palace(Vector2(17,70))
	var repaired=false
	for i in 145:
		var data=JSON.parse_string(loader.CapturePark())
		kart=data.VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0]
		circuit=data.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-4)[0]
		if i%6==0:print("REPAIR progress ",data.Turn," ",kart.Status," ",circuit.State," ",circuit.Condition," ",kart.Ride.Customers," ",kart.Ride.Takings)
		if kart.Status==0 and circuit.Condition==0:repaired=true
		if repaired and kart.Ride.Customers>=17:break
		await frames(32)
	if not repaired or kart.Ride.Customers<17 or kart.Ride.Takings!=25*kart.Ride.Customers:return stop("saved passengers finish after repair")
	shot("224_kart_repair")
	if not await save_checkpoint("R"):return
	print("REPAIR complete ",loader.ParkTurn," ",kart.Ride.Customers," ",kart.Ride.Takings)
	quit(1 if failed else 0)
