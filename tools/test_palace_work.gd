extends "res://tools/test_palace_research.gd"

func build(m,park):
	var site=loader.get_node("rides/apcoast")
	if not check_palace(site,m,park):return
	var lab=loader.get_node("visitors")
	if m.ChallengeValue(29)!=3:return stop("three loops before improving the train")
	if m.ChallengeStage(29)==1:
		if not await take_offer(m,29,"rival"):return
		print("PALACE accepted ",loader.ParkTurn," ",m.ChallengeStage(29))
	if m.ChallengeStage(29) not in [2,3]:return stop("challenge accepted")
	for stage in [1,2]:
		var known=JSON.parse_string(loader.CapturePark()).VisitorState.Research.get("Upgrades",[])
		if not known.any(func(s):return s.ObjectId==3180 and s.Level>=stage):
			var paid=lab.ResearchPaid
			if not await study(3180,stage):return
			if not await until(func():return lab.ProjectPercent(0)<0,5000,"level researched"):return
			if lab.ResearchPaid-paid!=100:return stop("research fees")
		if m.SharesOwned!=13250 or m.GoldenTickets!=1:return stop("no prize for research alone")
		await centre_palace(Vector2(80,28))
		var current=palace()
		var upgrade=current.Ride.get("Upgrade",{})
		if upgrade.get("Level",0)>=stage:continue
		if not upgrade.get("Requested",false):
			if not await open_palace(site,106):return
			shot("202_order"+str(stage))
			if not await use(control("Upgrade"),"order upgrade"):return
			if not await use(control("Done"),"dismiss ride"):return
		var waiting=palace()
		print("PALACE order ",stage," ",loader.ParkTurn," ",waiting.Status," ",waiting.Ride.get("Upgrade",{})," ",loader.ParkBalance)
		if waiting.Status!=4 or not waiting.Ride.get("Upgrade",{}).get("Requested",false):return stop("hoarding and pending work")
		var work=false
		for i in 200:
			await frames(24)
			var snap=JSON.parse_string(loader.CapturePark())
			var ride=snap.VisitorState.Rides.filter(func(r):return r.TypeId==3180)[0]
			var assignees=snap.Staff.filter(func(p):return p.Role=="Mechanic" and p.Duty.RideId==ride.Ride.Id)
			if assignees.size()>1:return stop("unique worker")
			if assignees.size()==1 and int(assignees[0].Duty.State)==3 and not work:
				work=true
				print("PALACE working ",stage," ",snap.Turn," ",assignees[0].Duty.Timer," ",assignees[0].Motivation)
				shot("203_work"+str(stage))
				if stage==1 and not upgrade.get("Requested",false) and not await save_checkpoint("D"):return
			if ride.Ride.get("Upgrade",{}).get("Level",0)==stage:
				print("PALACE upgraded ",stage," ",snap.Turn," ",ride.Status," ",ride.Speed," ",ride.Train.Variables," ",ride.Ride.Customers," ",loader.ParkBalance)
				if ride.Status!=0 or ride.Speed!=[75,90][stage-1] or ride.Train.Variables.VAR_CAPACITY!=4+stage:return stop("work effects")
				break
			if i%20==0:print("PALACE waiting ",snap.Turn," ",assignees.size()," ",ride.Ride.Customers)
			if i==199:return stop("worker reached site")
		if stage==1 and m.ChallengeStage(29)==4:return stop("no prize at intermediate level")
	if not await until(func():return m.ChallengeStage(29) in [1,4],500,"challenge decided"):return
	if m.ChallengeStage(29)==1:
		var entries=JSON.parse_string(loader.CapturePark()).Campaign
		print("PALACE expiry ",loader.ParkTurn," ",entries.filter(func(e):return e.Key.begins_with("29.")))
		if not entries.any(func(e):return e.Key=="29.losses" and e.Value==1):return stop("first loss")
		if m.SharesOwned!=13250 or m.GoldenTickets!=1:return stop("no prize at expiry")
		if not await save_checkpoint("F"):return
		if not await use(control("giz_park"),"park"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"):return
		if not await use(control("mission_challenges"),"challenges"):return
		var tree:Tree=control("mission_offers")
		var options=tree.get_root().get_children().filter(func(row):return "rival" in row.get_text(0).to_lower())
		if options.size()!=1:return stop("rival after expiry")
		await scroll_to_challenge(tree,options[0])
		shot("204_lost")
		await click(tree.get_global_transform_with_canvas()*tree.get_item_area_rect(options[0],0).get_center())
		if not await use(control("mission_accept"),"try again"):return
		if not await use(control("mission_dismiss"),"dismiss"):return
		if not await until(func():return m.ChallengeStage(29)==4,500,"challenge 29 retry"):return
	if m.SharesOwned!=13850 or m.GoldenTickets!=3:return stop("600 shares and two tickets")
	shot("204_reward")
	if not await save_checkpoint("E"):return
	print("PALACE won ",loader.ParkTurn," ",m.SharesOwned," ",m.GoldenTickets)
	quit(1 if failed else 0)

func palace():
	return JSON.parse_string(loader.CapturePark()).VisitorState.Rides.filter(func(r):return r.TypeId==3180)[0]
