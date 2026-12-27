# Paired campaign launch, Water after the third construction project.
extends "res://tools/test_polar_resume.gd"

func play_expanded(m,park):
	await frames(120)
	if m.Number!=14 or not m.Here or m.GoldenTickets!=4 or m.SharesOwned!=(7900 if m.ChallengeStage(24)==4 else 7400) or m.PromotionLevel!=4:return stop("saved Water progress")
	if m.ChallengeStage(12)!=4 or not loader.get_node("visitors").ResearchDone(2300):return stop("shooting gallery result")
	for n in ["dbdrop","husky","slghswg","wspout"]:
		var target=loader.get_node_or_null("rides/"+n)
		if not target:continue
		var tiles=target.get_meta("special_footprint",[])
		log_step(n,str(target.global_position),str([tiles.size(),tiles.filter(func(t):return loader.ParkShadeAt(t)<1).size(),target.get_children().map(func(c):return c.name)]))
	if park.Objects.any(func(o):return o.TypeId==2195):
		if m.ChallengeStage(24)!=4 or m.SharesOwned!=7900:return stop("saved Special Guests award")
		var whale=park.VisitorState.Rides.filter(func(r):return r.TypeId==2195)
		if whale.size()!=1 or whale[0].Ride.Customers<16 or whale[0].Ride.Takings!=25*whale[0].Ride.Customers:return stop("Whale customers and revenue")
		print("WHALE checkpoint ",whale[0].Ride.Customers," ",whale[0].Ride.Takings)
	if not m.HasAward(5) or m.Awards!=1 or m.HasAward(0) or m.HasAward(8):return stop("training award alone")
	for id in [2700,2704,2703,2702]:
		if loader.ObstacleState(id)!="solved":return stop("obstacle "+str(id))
	log_step("restored Water",str(park.Turn),loader.get_node("visitors").Describe())
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"awards"):return
	await frames(15)
	shot("103_awards")
	var names=root.find_children("*","Label",true,false).filter(func(label):return label.is_visible_in_tree() and label.text=="Best Staff Training")
	if names.size()!=1:return stop("training trophy")
	var icon=names[0].get_parent().get_child(1)
	if not (icon is TextureRect and icon.is_visible_in_tree() and icon.texture and icon.size.y>0):return stop("trophy texture")
	await key(KEY_ESCAPE)
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"):return
	shot("104_water")
	if not await use(control("mission_dismiss"),"dismiss"):return
	if not await travel("science","AtlasPrevious",4):return
	await frames(120)
	var science=JSON.parse_string(loader.CapturePark())
	if m.Number!=14 or m.Here or not m.HasAward(5) or m.GoldenTickets!=4:return stop("campaign on returning to Science")
	if not science.VisitorState.Rides.any(func(r):return r.TypeId==1140 and r.Ride.Customers>=129):return stop("preserved arena")
	var site=loader.get_node_or_null("rides/logmill")
	if site==null:return stop("logmill")
	var fixed=site.get_meta("special_footprint",[])
	log_step("logmill",str(site.global_position),str([fixed.size(),fixed.filter(func(t):return loader.ParkShadeAt(t)<1).size(),m.ChallengeStage(21)]))
	shot("105_science")
	if not await save_checkpoint("Z"):return
	print("WATER_TARGET 14")
	quit(0)
