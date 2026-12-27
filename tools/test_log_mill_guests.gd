extends "res://tools/test_log_mill.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=14 or m.Here or m.PromotionLevel!=4 or m.GoldenTickets!=3:return stop("mission 14 Science")
	await frames(120)
	var site=loader.get_node("rides/logmill")
	var train=loader.TrainOf(site)
	if not train or m.ChallengeValue(21)<60 or m.ChallengeStage(21)!=1:return stop("Log Mill offer")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_D,18)
	await pan(KEY_Z,38)
	var customers=0
	var aboard=false
	for i in 150:
		await frames(30)
		var data=JSON.parse_string(loader.CapturePark())
		var mill=data.VisitorState.Rides.filter(func(r):return r.TypeId==1180)[0]
		var stats=data.Campaign.filter(func(c):return c.Section=="offers-science" and c.Key=="21.second")
		var score=stats[0].Value if not stats.is_empty() else -1
		if i%6==0 or mill.Ride.Customers>customers:
			print("MILL WATCH ",data.Turn," ",mill.Ride.Queue.size()," ",mill.Train.Riders," ",mill.Train.Away," ",mill.Ride.Customers," ",mill.Ride.Takings," ",m.ChallengeValue(21)," ",score," ",mill.Status)
		if not aboard and not mill.Train.Riders.is_empty():
			aboard=true
			shot("115_ride")
			if not await save_checkpoint("Q"):return false
		customers=mill.Ride.Customers
		if customers>0 and score>=50:break
	if customers<1:return stop("mill passenger")
	if not await save_checkpoint("R"):return false
	shot("116_client")
	if not await take_offer(m,21,"customer satisfaction drive"):return false
	if not await save_checkpoint("T"):return false
	for i in 200:
		await frames(36)
		if i%6==0:
			var now=JSON.parse_string(loader.CapturePark())
			var ride=now.VisitorState.Rides.filter(func(r):return r.TypeId==1180)[0]
			print("MILL GOAL ",now.Turn," ",m.ChallengeStage(21)," ",ride.Ride.Customers," ",ride.Ride.Takings," ",now.Campaign.filter(func(c):return c.Section=="offers-science" and c.Key=="21.second"))
		if m.ChallengeStage(21) in [1,4]:break
	if m.ChallengeStage(21)!=4 or m.PromotionLevel!=5 or m.GoldenTickets!=4 or m.SharesOwned!=10900:return stop("promotion 5")
	if not await save_checkpoint("U"):return false
	shot("117_promotion")
	print("MILL_OK guest ",m.SharesOwned)
	return true
