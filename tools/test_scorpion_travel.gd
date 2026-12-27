# Resume Scorpions S, travel to Water and back using the atlas.
extends "res://tools/test_arabian_scorpions.gd"

func build(m,park):
	if not reward(m):return stop("sponsorship result")
	if not await travel("water","AtlasPrevious",3):return
	await frames(120)
	if not reward(m) or m.Here:return stop("sponsorship in Water")
	var water=JSON.parse_string(loader.CapturePark())
	print("SCORPIONS water ",water.Turn," ",water.Staff.map(func(a):return a.Ability)," ",water.VisitorState.Visitors.People.size())
	for site in ["dbdrop","husky","slghswg"]:
		var target=loader.get_node("rides/"+site)
		print("SCORPIONS site ",site," ",target.global_position," ",target.get_meta("special_footprint"))
	if not await save_checkpoint("Y"):return
	if not await travel("arabian","AtlasNext",1):return
	var restored=JSON.parse_string(loader.CapturePark())
	if not restored.VisitorState.Bumpers.World.Rides.any(func(r):return r.Type==-15 and r.X==261120 and r.Y==210944):
		return stop("arena after travel")
	var previous=park.VisitorState.Rides.filter(func(r):return r.TypeId==3140)[0].Ride
	var ride=restored.VisitorState.Rides.filter(func(r):return r.TypeId==3140)[0].Ride
	if ride.Customers<previous.Customers or ride.Takings<previous.Takings:return stop("lost receipts")
	await frames(180)
	if not reward(m) or not m.Here:return stop("sponsorship after return")
	if not await save_checkpoint("Z"):return
	print("SCORPIONS round trip ",restored.Turn," ",ride.Customers," ",ride.Takings)
	quit(0)

func reward(m) -> bool:
	return m.Number==17 and m.ChallengeStage(30)==4 and m.GoldenTickets==2 and m.SharesOwned==11500
