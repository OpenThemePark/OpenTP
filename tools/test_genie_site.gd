extends "res://tools/test_arabian_campaign.gd"

func finances(m,park):
	var target = loader.get_node("rides/g-spnr")
	var fixed = target.get_meta("special_footprint",[])
	print("GENIE shade ",fixed.filter(func(t):return loader.ParkShadeAt(t)<1).size()," ",target.get_meta("dbg_catalog_id","missing"))
	if target.has_meta("footprint"):
		await operate(m,park)
		return
	if not park.Staff.any(func(a):return a.Ability==13):
		for i in 4: await key(KEY_DOWN)
		await pan(KEY_Z,4)
		if not await hire_at("Gardener",Vector2i(45,26)): return
		await frames(24)
		if not await use(control("giz_staff"), "staff"): return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2], "training"): return
		await frames(8)
		var options=root.find_children("*","OptionButton",true,false).filter(func(o):return o.is_visible_in_tree() and o.item_count>0 and o.get_item_id(0)==10)
		if options.size()!=1 or options[0].disabled or not await use(options[0],"gardener"): return stop("gardener course")
		var popup: PopupMenu=options[0].get_popup()
		var item:=popup.get_item_index(13)
		if not popup.visible or item<0: return stop("excavation")
		await click(Vector2(popup.position)+Vector2(popup.size.x/2.0,popup.size.y*(0.5+item)/popup.item_count))
		await frames(7)
		await key(KEY_ESCAPE)
		for i in 75:
			await frames(36)
			if JSON.parse_string(loader.CapturePark()).Staff.any(func(a):return a.Ability==13): break
		if not JSON.parse_string(loader.CapturePark()).Staff.any(func(a):return a.Ability==13): return stop("excavation qualified")
		if not await save_checkpoint("A"): return
	else:
		for i in 4: await key(KEY_DOWN)
		await pan(KEY_Z,4)
	if not await open_genie(target): return
	if m.GoldenTickets!=2: return stop("one ticket for Genie")
	if not await save_checkpoint("B"): return
	print("ARABIAN_PLAY genie open")
	quit(0)

func open_genie(target) -> bool:
	await pan(KEY_Q,21)
	await pan(KEY_S,6)
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for pt in [Vector2i(20,14),Vector2i(28,14)]:
		if not await tile(pt): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	var cam = root.get_camera_3d()
	var at = cam.unproject_position(target.global_position)
	print("SITE_REPLAY camera ",cam.global_position," ", at)
	shot("51_genie")
	if not Rect2(40,40,1840,910).has_point(at): return stop("camera")
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(3)
	for down in [true,false]:
		var mouse := InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_RIGHT
		mouse.pressed = down
		mouse.position = at
		mouse.global_position = at
		root.push_input(mouse,true)
		await frames(3)
	var popup: PopupMenu = root.find_child("ObjectMenu",true,false)

	shot("52_open")
	if not popup or not popup.visible: return stop("menu")
	for i in popup.item_count: print("SITE_REPLAY menu ",popup.get_item_id(i), " ",popup.get_item_text(i), " ", popup.is_item_disabled(i))
	var row := popup.get_item_index(101)
	if row < 0 or popup.is_item_disabled(row): return stop("build genie")
	await click(Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (1.5 + row) / (popup.item_count + 1)))
	await frames(20)
	shot("53_queue")
	var data = JSON.parse_string(loader.CapturePark())
	print("SITE_REPLAY placed ",data.Objects.back())
	if not data.Objects.any(func(o): return o.TypeId == 3109): return stop("genie registered")
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	for pt in [Vector2i(20,15),Vector2i(20,14)]:
		if cursor.get("_tool")==5 and not await tile(pt): return false
	print("GENIE tool ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if cursor.get("_tool")==6:
		await pan(KEY_Z,5)
		for pt in [Vector2i(25,24),Vector2i(25,14)]:
			if pt.y==14: await pan(KEY_S,5)
			if cursor.get("_tool")==6 and not await tile(pt): return false
	if cursor.get("_tool")!=0: return stop("exit connected")
	shot("77_genie")
	return true

func operate(m,park):
	if m.ChallengeStage(28)==4:
		await recover(m,park)
		return
	if m.GoldenTickets!=2 or park.VisitorState.Rides.size()!=1 or park.VisitorState.Rides[0].TypeId!=3109: return stop("Genie restored")
	if park.GateOpenRequested:
		await promotion(m,loader.get_node("visitors"))
		return
	var visitors=loader.get_node("visitors")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	await pan(KEY_Q,21)
	await pan(KEY_S,6)
	shot("78_genie")
	for place in loader.get_node("obstacles").get_children():
		if place.has_meta("bridge_deck"): print("GENIE deck ",place.name," ",place.has_meta("obstacle_open")," ",place.get_meta("bridge_deck"))
	if not await use(label_button(["Path","Chemin"]),"path"): return
	for pt in [Vector2i(28,14),Vector2i(29,14)]:
		if not await tile(pt): return
	await pan(KEY_D,9)
	for pt in [Vector2i(29,14),Vector2i(29,20)]:
		if not await tile(pt): return
	await pan(KEY_Z,6)
	for pt in [Vector2i(29,20),Vector2i(29,22),Vector2i(29,22),Vector2i(30,22)]:
		if not await tile(pt): return
	if not await use(label_button(["Select","Sélection"]),"select"): return
	if not await use(label_button(["Path","Chemin"]),"east path"): return
	for pt in [Vector2i(44,26),Vector2i(40,26),Vector2i(40,26),Vector2i(40,22),Vector2i(40,22),Vector2i(35,22)]:
		if not await tile(pt): return
	if not await use(label_button(["Select","Sélection"]),"select"): return
	var saved=JSON.parse_string(loader.CapturePark())
	var walk=saved.Paths.map(func(p):return Vector2i(p.Y,p.X-4))
	print("GENIE paths ",walk)
	for x in range(31,35):
		if not loader.IsOpenDeck(Vector2i(26,x)): return stop("bridge deck")
		walk.append(Vector2i(x,22))
	var reachable:=[Vector2i(47,26)]
	for pt in reachable:
		for step in [Vector2i.UP,Vector2i.DOWN,Vector2i.LEFT,Vector2i.RIGHT]:
			if pt+step in walk and pt+step not in reachable: reachable.append(pt+step)
	if Vector2i(20,14) not in reachable or Vector2i(20,24) not in reachable: return stop("genie to entrance")
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"): return
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_1,49)
	await key(KEY_0,48)
	await key(KEY_ENTER)
	if not await use(control("OpenPark"),"open"): return
	await key(KEY_ESCAPE)
	if not await until(func(): return visitors.GatesOpen, 180,"open"): return
	for i in 50:
		await frames(36)
		var data=JSON.parse_string(loader.CapturePark())
		var count=data.VisitorState.Rides[0].Ride.Customers
		if i%10==0: log_step("Genie",str([m.ChallengeStage(28),m.ChallengeValue(28),count]),visitors.Describe())
		if m.ChallengeStage(28)==1 and (count>0 or i>12): break
	if m.ChallengeStage(28)!=1: return stop("challenge 28")
	if not await save_checkpoint("C"): return
	await promotion(m,visitors)

func promotion(m,visitors):
	if not await take_offer(m,28,"sickness"): return
	for i in 115:
		await frames(36)
		if i%9==0: log_step("Genie review",str([m.ChallengeStage(28),m.ChallengeValue(28)]),visitors.Describe())
		if m.ChallengeStage(28) not in [2,3]: break
	if m.ChallengeStage(28)!=4 or m.PromotionLevel!=4 or m.GoldenTickets!=4 or m.SharesOwned!=7400: return stop("promotion 4")
	shot("79_promotion")
	if not await save_checkpoint("D"): return
	print("ARABIAN_PLAY genie promotion")
	quit(0)

func recover(m,park):
	if m.PromotionLevel!=4 or m.GoldenTickets!=4 or m.SharesOwned!=7400 or not park.GateOpenRequested: return stop("director and four tickets")
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"): return
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_3,51)
	await key(KEY_2,50)
	await key(KEY_ENTER)
	if price.value!=32: return stop("admission 32")
	await key(KEY_ESCAPE)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	shot("80_open")
	for i in 555:
		await frames(60)
		if i%10==0: log_step("bank",str(m.AwaitingStart),loader.get_node("visitors").Describe())
		if m.AwaitingStart: break
	if not m.AwaitingStart: return stop("50000 and four golden tickets")
	var genie=JSON.parse_string(loader.CapturePark()).VisitorState.Rides[0].Ride
	if not genie.Customers>0: return stop("Genie has actual customers")
	if not await save_checkpoint("E"): return
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"): return
	shot("81_balance")
	if not await use(control("mission_activate"),"proceed"): return
	if not await until(func():return m.Number==8,1200,"mission 08"): return
	await frames(120)
	if not await save_checkpoint("F"): return
	print("ARABIAN_PLAY mission 08 ",m.GoldenTickets)
	quit(0)
