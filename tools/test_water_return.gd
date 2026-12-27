# Science after the growth objective, then Water mission 11. Run the
# three-park profile with -- resume Astra <screens> at --fixed-fps 10.
extends "res://tools/test_polar_resume.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=11 or m.Here or m.GoldenTickets!=5 or m.PromotionLevel!=4 or m.ChallengeStage(13)!=4:return stop("mission 11 in Science")
	var science=JSON.parse_string(loader.CapturePark())
	if science.Account.Balance<80000 or science.VisitorState.Visitors.People.size()<200:return stop("growth retained")
	if not science.VisitorState.Rides.any(func(r):return r.TypeId==1140 and r.Ride.Customers>=129):return stop("paying Hover Bumpers")
	await frames(120)
	shot("99_science")
	if not await travel("water","AtlasNext",3):return false
	var polar=JSON.parse_string(loader.CapturePark())
	if polar.Objects.size()!=9 or polar.Staff.size()!=7 or not loader.get_node("visitors").ResearchDone(2113):return stop("Water recovered")
	await frames(120)
	if m.Number!=11 or not m.Here or m.GoldenTickets!=5 or m.ChallengeStage(13)!=4:return stop("bridge in Water")
	shot("100_water")
	if not await save_checkpoint("V"):return false
	print("WATER_RETURN 11")
	return true
