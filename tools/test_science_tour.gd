# Science N after challenge 8. Isolated replay profile, --fixed-fps 10.
# OPENTPI_TOUR_PATH_ONLY=1 stops at P, before buying the site.
extends "res://tools/test_science_wateride.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	await frames(120)
	var park=JSON.parse_string(loader.CapturePark())
	if m.Number!=17 or m.ChallengeStage(8)!=4 or loader.ObstacleState(1702)!="solved":return stop("Science after the river")
	if not park.Staff.any(func(a):return a.Role=="Gardener" and a.Ability==14):return stop("logging")
	if not park.Staff.any(func(a):return a.Role=="Mechanic" and a.Ability==2):return stop("construction")
	var site=loader.get_node("rides/tourride")
	if site.get_meta("special_footprint",[]).size()!=35:return stop("High Flyer footprint")
	if site.get_meta("special_footprint",[]).any(func(t):return loader.ParkShadeAt(t)<1):return stop("High Flyer land")
	var tickets=m.GoldenTickets
	var shares=m.SharesOwned
	for i in 4:await key(KEY_DOWN)
	var paths=park.Paths.map(func(o):return Vector2i(o.Y,o.X-4))
	if Vector2i(79,30) not in paths:
		if not await use(label_button(["Path","Chemin"]),"path"):return false
		# The eight deck cells 62..69 on row 21 are already walkable.
		for leg in [[58,27,58,21],[58,21,61,21],[70,21,76,21],[76,21,76,30],[76,30,79,30]]:
			if not await stroke(leg):return false
		if not await use(label_button(["Select","Sélection"]),"select"):return false
		var ready=JSON.parse_string(loader.CapturePark())
		if ready.Paths.any(func(c):return c.Y>=62 and c.Y<=69 and c.X==25):return stop("bridge billed twice")
		shot("220_bridge")
		if not await save_checkpoint("P"):return false
	if OS.get_environment("OPENTPI_TOUR_PATH_ONLY")=="1":
		print("FLIGHT path ",loader.ParkTurn," ",m.GoldenTickets," ",m.SharesOwned)
		if m.GoldenTickets!=tickets or m.SharesOwned!=shares:return stop("bridge changed awards")
		return true
	await centre_palace(Vector2(80,26))
	if not park.Objects.any(func(o):return o.TypeId==1170):
		if not await open_palace(site):return false
		if m.GoldenTickets!=tickets-1:return stop("one ticket for the High Flyer")
		tickets=m.GoldenTickets
		var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
		for point in [Vector2i(80,19),Vector2i(76,19),Vector2i(76,21)]:
			if cursor.get("_tool")!=5 or not await tile(point):return stop("High Flyer queue")
		await frames(35)
		if cursor.get("_tool")!=0:return stop("High Flyer exit")
		if not await open_palace(site,106):return false
		var length=control("Duration")
		var capacity=control("Capacity")
		if not length or not capacity:return stop("High Flyer settings")
		print("FLIGHT settings ",length.min_value," ",length.value," ",capacity.value," ",capacity.max_value)
		for i in int(length.value-length.min_value):
			if not await use(control("DurationLess"),"shorten flight"):return false
		for i in int(9-capacity.value):
			if not await use(control("CapacityMore"),"seat"):return false
		if length.value!=20 or capacity.value!=9:return stop("20 seconds and nine seats")
		await key(KEY_ESCAPE)
		await frames(40)
		shot("221_station")
		if not await save_checkpoint("Q"):return false
	var accepted=m.ChallengeStage(22) in [2,3]
	var airborne=false
	var prior=-1
	for i in 400:
		var state=JSON.parse_string(loader.CapturePark())
		var matches=state.VisitorState.Rides.filter(func(r):return r.TypeId==1170)
		if matches.size()!=1 or not matches[0].Script.has("Tour"):return stop("one bound plane")
		var r=matches[0]
		var phase=0
		var seats=0
		if r.Script.Tour.Image:
			var image=Marshalls.base64_to_raw(r.Script.Tour.Image)
			if image.size()!=0x122c:return stop("complete island image")
			phase=image.decode_s32(0xdc)
			seats=image.decode_s32(0x48)
		if phase!=prior or i%12==0:
			print("FLIGHT race ",state.Turn," ",m.ChallengeStage(22)," ",m.ChallengeValue(22)," ",phase," ",seats," ",r.Ride.Customers," ",r.Ride.Queue.size()," ",r.Script.Machine.InstructionPointer)
			prior=phase
		if phase==3 and seats>0 and not airborne:
			shot("222_cruise")
			airborne=true
		if not accepted and m.ChallengeStage(22)==1 and r.Ride.Queue.size()>=9 and phase in [5,6,7,8]:
			if not await take_offer(m,22,"relations"):return false
			accepted=true
		if accepted and m.ChallengeStage(22) not in [2,3]:break
		await frames(24)
	if not airborne or m.ChallengeStage(22)!=4 or m.SharesOwned!=shares+400 or m.GoldenTickets!=tickets+1:return stop("High Flyer prize")
	shot("223_tour_win")
	if not await save_checkpoint("R"):return false
	print("FLIGHT won ",loader.ParkTurn," ",m.SharesOwned," ",m.GoldenTickets)
	return true
