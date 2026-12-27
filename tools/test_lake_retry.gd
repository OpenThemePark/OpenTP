# Science mission 04. Resume Astra's original K before the lake's first passenger.
# Use the status button, let the review fail, then serve a passenger and retry.
extends "res://tools/test_inc_special_site.gd"

func losses() -> int:
	for row in JSON.parse_string(loader.CapturePark()).Campaign:
		if row.Section == "offers-science" and row.Key == "20.losses": return int(row.Value)
	return -1

func change_lake(open: bool) -> bool:
	var site = loader.get_node("rides/vict_hs")
	var at := root.get_camera_3d().unproject_position(site.global_position)
	print("LAKERETRY toggle ",open," ",at," ",loader.ParkTurn)
	if not root.get_visible_rect().has_point(at): return stop("visible lake")
	await click(at)
	await frames(9)
	var ride = control("Ride")
	if not ride: return stop("lake ride panel")
	var button = ride.find_child("Open",true,false)
	if not await use(button,"reopen lake" if open else "close lake"):return false
	await key(KEY_ESCAPE)
	await frames(6)
	var r = JSON.parse_string(loader.CapturePark()).VisitorState.Rides.filter(func(x):return x.TypeId==1110)[0]
	print("LAKERETRY status ",r.Status," customers ",r.Ride.Customers)
	return (r.Status==0)==open or stop("lake status")

func check_promotion() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	await frames(10)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"):return false
	if m.ChallengeStage(20)==4:
		if losses()!=1 or m.PromotionLevel!=3: return stop("restored completed review")
		var before = [m.GoldenTickets,m.SharesOwned]
		await frames(160)
		print("LAKERETRY restored ",loader.ParkTurn," ",before," ",losses())
		return [m.GoldenTickets,m.SharesOwned]==before and losses()==1 or stop("no repeated prize")
	if m.ChallengeStage(20)!=1 or losses()!=0 or m.ChallengeValue(20)>=20: return stop("lake offered before first sale")
	var tickets: int=m.GoldenTickets
	var shares: int=m.SharesOwned
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	await pan(KEY_Q,21)
	await pan(KEY_S,6)
	if not await change_lake(false):return false
	if not await take_offer(m,20,"pranks"):return false
	if m.ChallengeStage(20)!=2:return stop("lake preparation")
	print("LAKERETRY accepted ",loader.ParkTurn," ",tickets," ",shares)
	var reviewed := false
	for i in 2100:
		await frames(1)
		var stage: int=m.ChallengeStage(20)
		if stage==3: reviewed=true
		if stage not in [2,3]:break
	print("LAKERETRY lost ",loader.ParkTurn," ",m.ChallengeStage(20)," ",losses()," ",m.ChallengeValue(20)," ",reviewed)
	if m.ChallengeStage(20)!=1 or losses()!=1 or m.SharesOwned!=shares or m.GoldenTickets!=tickets or m.PromotionLevel!=2:return stop("loss without reward and reoffer")
	shot("challenge20_loss")
	if not await change_lake(true):return false
	if not await observe_lake():return false
	if not await promote():return false
	if losses()!=1 or m.GoldenTickets!=tickets+1 or m.SharesOwned!=shares+2000:return stop("exactly one promotion reward")
	print("LAKERETRY won ",loader.ParkTurn," ",m.PromotionLevel," ",m.GoldenTickets," ",m.SharesOwned," ",losses())
	return true
