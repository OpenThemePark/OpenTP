extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	await frames(120)
	if m.Here or m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=14900 or m.ChallengeStage(8)!=4:return stop("saved Waterwheel reward")
	var state=JSON.parse_string(loader.CapturePark())
	var ride=state.VisitorState.Rides.filter(func(r):return r.TypeId==1160)[0]
	var circuit=state.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-5)[0]
	if ride.Speed!=75 or circuit.SpeedPercent!=75 or ride.Ride.Customers<20 or ride.Ride.Takings!=ride.Ride.Customers*25:return stop("Waterwheel speed and takings")
	print("RIVER restored ",loader.ParkTurn," ",ride.Ride.Customers," ",ride.Ride.Takings," ",circuit.SpeedPercent)
	if not await travel("water","AtlasNext",3):return false
	await frames(120)
	if not await travel("arabian","AtlasNext",1):return false
	await frames(120)
	if not m.Here or m.GoldenTickets!=3 or m.Awards!=6 or m.SharesOwned!=14900 or m.ChallengeStage(27)!=4 or m.ChallengeStage(29)!=4:return stop("return progress")
	var rides=JSON.parse_string(loader.CapturePark()).VisitorState.Rides
	var kart=rides.filter(func(r):return r.TypeId==3150)[0].Ride
	if kart.Customers<13 or kart.Takings!=kart.Customers*25:return stop("karting after travel")
	var palace=rides.filter(func(r):return r.TypeId==3180)[0]
	if palace.Speed!=90 or palace.Ride.Customers<1 or palace.Ride.Takings!=palace.Ride.Customers*35:return stop("retained palace train")
	if not await save_checkpoint("O"):return false
	print("RIVER home ",loader.ParkTurn," ",m.SharesOwned," ",kart.Customers," ",kart.Takings)
	return true
