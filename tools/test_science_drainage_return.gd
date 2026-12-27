# H in Science after the new course. Resume through the main menu and return via Water.
extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	await frames(120)
	if m.Number!=17 or m.Here or m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=13850:return stop("Science progress")
	var park=JSON.parse_string(loader.CapturePark())
	var skills=park.Staff.filter(func(p):return p.Role=="Gardener").map(func(p):return int(p.Ability))
	skills.sort()
	if skills!=[10,12,13,13,14] or not park.Staff.any(func(p):return p.Role=="Mechanic" and p.Ability==2):return stop("restored qualifications")
	for name in ["wateride","tourride"]:
		var site=loader.get_node("rides/"+name)
		var cells=site.get_meta("special_footprint",[])
		print("RETURN site ",name," ",site.global_position," rotation ",site.rotation_degrees," ",cells)
		if cells.is_empty() or cells.any(func(t):return loader.ParkShadeAt(t)<1):return stop("site revealed")
	if not await travel("water","AtlasNext",3):return false
	await frames(120)
	if not await travel("arabian","AtlasNext",1):return false
	await frames(120)
	if not m.Here or m.GoldenTickets!=3 or m.Awards!=6 or m.SharesOwned!=13850 or m.ChallengeStage(29)!=4:return stop("return progress")
	var site=loader.get_node("rides/apcoast")
	if not site.get_meta("track_edited",false) or not site.get_meta("track_month",false) or not loader.TrainOf(site):return stop("track flags after travel")
	var ride=JSON.parse_string(loader.CapturePark()).VisitorState.Rides.filter(func(r):return r.TypeId==3180)[0]
	if ride.Speed!=90 or ride.Ride.Customers<1 or ride.Ride.Takings!=ride.Ride.Customers*35:return stop("retained palace train")
	print("RETURN confirmed ",loader.ParkTurn," ",m.Awards," ",ride.Ride.Customers," ",ride.Ride.Takings)
	return true
