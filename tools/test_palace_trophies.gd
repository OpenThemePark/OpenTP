# Cold load G in the player build. Both rows should be visible without scrolling.
extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	var site=loader.get_node("rides/apcoast")
	if not loader.TrainOf(site) or not site.get_meta("track_edited",false) or not site.get_meta("track_month",false):return stop("restored record conditions")
	var rides=park.VisitorState.Rides.filter(func(r):return r.TypeId==3180)
	if rides.size()!=1 or rides[0].Ride.Customers<1:return stop("saved passengers")
	await centre_palace(Vector2(80,28))
	await frames(320)
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"awards"):return
	await frames(15)
	shot("207_six_awards")
	var panel: Control=control("AwardPanel")
	if not panel or m.Awards!=6:return stop("six awards")
	for title in ["Highest Coaster","Fastest Coaster","Cleanest Park","Most Decoration","Best Security","Best Staff Training"]:
		var labels=panel.find_children("*","Label",true,false).filter(func(label):return label.is_visible_in_tree() and label.text==title)
		if labels.size()!=1:return stop(title)
		var badge:TextureRect=labels[0].get_parent().get_child(1)
		if not badge.texture or not badge.is_visible_in_tree() or badge.size.y<=0:return stop("missing badge "+title)
		if not panel.get_global_rect().encloses(badge.get_global_rect()):return stop("clipped badge "+title)
	if m.ChallengeStage(29)!=4 or m.SharesOwned!=13850 or m.GoldenTickets!=3:return stop("single reward")
	var ride=JSON.parse_string(loader.CapturePark()).VisitorState.Rides.filter(func(r):return r.TypeId==3180)[0].Ride
	if ride.Customers<rides[0].Ride.Customers or ride.Takings!=ride.Customers*35:return stop("restored takings")
	print("TROPHIES confirmed ",loader.ParkTurn," ",m.Awards," ",ride.Customers," ",ride.Takings)
	quit(1 if failed else 0)
