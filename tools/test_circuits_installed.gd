extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	if m.GoldenTickets!=3 or m.Awards!=6 or m.SharesOwned!=14900 or m.ChallengeStage(27)!=4:return stop("saved awards after Science")
	for id in ["8","27"]:
		if not park.Campaign.any(func(c):return c.Section=="challenges" and c.Key==id and c.Value==1):return stop("won "+id)
	var kart=park.VisitorState.Rides.filter(func(r):return r.TypeId==3150)[0].Ride
	if kart.Customers<13 or kart.Takings!=kart.Customers*25:return stop("karting after relaunch")
	await centre_palace(Vector2(17,70))
	await frames(60)
	shot("220_circuits")
	print("CIRCUITS installed ",loader.ParkTurn," ",m.SharesOwned," ",kart.Customers," ",kart.Takings)
	quit(1 if failed else 0)
