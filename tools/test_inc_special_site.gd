# -- resume Astra <shots> in Science, or -- <shots> from Water after mission 03.
extends "res://tools/test_polar_resume.gd"

func play_open(m):
	if m.ChallengeStage(3) != 1: return stop("polar offer before travel")
	if not await travel("science","AtlasPrevious",4): return
	if not await check_promotion(): return
	if not await promote(): return
	if not await travel("water","AtlasNext",3): return
	await frames(120)
	if m.Number != 4 or m.PromotionLevel != 3 or m.GoldenTickets != 1 or m.SharesOwned != 4900: return stop("promotion after return")
	if m.ChallengeStage(20) != 4 or m.ChallengeStage(3) != 1: return stop("independent challenges")
	if not await save_checkpoint("N"): return
	print("SITE_REPLAY mission 04, promotion 3 in Water")
	quit(0)


func check_promotion() -> bool:
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return false
	var target = loader.get_node_or_null("rides/vict_hs")
	if not target: return stop("vict_hs")
	if target.has_meta("footprint"): return await promote()
	var fixed = target.get_meta("special_footprint",[])
	var dark = fixed.filter(func(t): return loader.ParkShadeAt(t)<1)
	print("SITE_REPLAY ",target.global_position," shade ",dark.size()," ",fixed," anchor ", target.get_meta("dbg_catalog_id","missing"))
	print("SITE_REPLAY children ", target.get_children().map(func(n): return n.name))
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	if JSON.parse_string(loader.CapturePark()).Staff.filter(func(p): return p.Ability == 12).size() == 2: return await lake(target)

	for x in [52,53]:
		if not await use(control("giz_staff"), "staff"): return false
		if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "hire"): return false
		var ready := false
		for attempt in 15:
			if not await use(control("Gardener"), "gardener"): return false
			var people: Tree = control("Candidates")
			if people.get_root().get_first_child():
				if not await choose_row(people,people.get_root().get_first_child()): return false
				if not await use(control("Hire"), "hire gardener"): return false
				if not await tile(Vector2i(x,27)): return false
				ready = true
				break
			if not await use(control("Mechanic"), "wait for gardener"): return false
			await frames(120)
		if not ready: return stop("gardener refill")
		await frames(24)
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2], "training"): return false
	await frames(8)
	shot("50_science_training")
	for index in [1,2]:
		var options = root.find_children("*","OptionButton",true,false).filter(func(o):
			return o.is_visible_in_tree() and o.item_count > 0 and o.get_item_id(0) == 10)
		if options.size() != 3 or not await use(options[index], "gardener"): return stop("three gardeners")
		var popup: PopupMenu = options[index].get_popup()
		var item := popup.get_item_index(12)
		if not popup.visible or item < 0: return stop("course")
		var at := Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (0.5 + item) / popup.item_count)
		log_step("ability menu", popup.get_item_text(item), str(at))
		await click(at)
		await frames(7)
	if not await use(control("Close"),"leave training"): return false
	await frames(12)
	for index in 80:
		if JSON.parse_string(loader.CapturePark()).Staff.filter(func(p): return p.Ability == 12).size() == 2: break
		await frames(45)
	if JSON.parse_string(loader.CapturePark()).Staff.filter(func(p): return p.Ability == 12).size() != 2: return stop("two landscapers")
	if not await save_checkpoint("J"): return false
	return await lake(target)

func lake(target) -> bool:
	await pan(KEY_Q, 21)
	await pan(KEY_S,6)
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for pt in [Vector2i(19,14),Vector2i(28,14)]:
		if not await tile(pt): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	var cam = root.get_camera_3d()
	var at = cam.unproject_position(target.global_position)
	print("SITE_REPLAY camera ",cam.global_position," ", at)
	shot("51_science")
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
	if row < 0 or popup.is_item_disabled(row): return stop("build boats")
	await click(Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (1.5 + row) / (popup.item_count + 1)))
	await frames(20)
	shot("53_queue")
	var data = JSON.parse_string(loader.CapturePark())
	print("SITE_REPLAY placed ",data.Objects.back())
	if not data.Objects.any(func(o): return o.TypeId == 1110): return stop("lake registered")
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	for pt in [Vector2i(19,15),Vector2i(19,14),Vector2i(20,14),Vector2i(19,14)]:
		if cursor.get("_tool")==0: break
		if not await tile(pt): return false
	print("SITE_REPLAY tool ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	shot("54_jetty")
	if cursor.get("_tool")!=0: return stop("exit connected")
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for pt in [Vector2i(28,14),Vector2i(29,14)]:
		if not await tile(pt): return false
	await pan(KEY_D,9)
	for pt in [Vector2i(29,14),Vector2i(29,20)]:
		if not await tile(pt): return false
	await pan(KEY_Z,6)
	for pt in [Vector2i(29,20),Vector2i(42,20),Vector2i(42,20),Vector2i(42,27)]:
		if not await tile(pt): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	shot("55_lake_path")
	var saved = JSON.parse_string(loader.CapturePark())
	var walk = saved.Paths.map(func(p): return Vector2i(p.Y,p.X-4))
	print("SITE_REPLAY walk ",walk)
	print("SITE_REPLAY objects ",saved.Objects.back())
	print("SITE_REPLAY arena ",saved.VisitorState.get("Bumpers",{}).get("Bindings"))
	var reachable := [Vector2i(47,27)]
	for p in reachable:
		for step in [Vector2i.UP, Vector2i.DOWN, Vector2i.LEFT, Vector2i.RIGHT]:
			if p+step in walk and p+step not in reachable: reachable.append(p+step)
	if Vector2i(20,16) not in reachable: return stop("lake exit to gate")
	if not await save_checkpoint("K"): return false
	return await observe_lake()

func observe_lake() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	for i in 95:
		await frames(36)
		var snap = JSON.parse_string(loader.CapturePark()).VisitorState
		var boat = snap.Rides.filter(func(r): return r.TypeId == 1110)
		if boat.size()!=1: return stop("one simulated lake")
		var ride = boat[0].Ride
		if i % 8 == 0: print("SITE_REPLAY boat ",ride.Customers," ",ride.Queue," ",m.ChallengeStage(20)," ",m.ChallengeValue(20)," ",loader.get_node("visitors").Describe())
		if ride.Customers > 0 and m.ChallengeValue(20)>=20:
			if not await save_checkpoint("L"): return false
			print("SITE_REPLAY passenger ",ride.Customers," ",m.ChallengeValue(20))
			return true
	return stop("passenger and satisfaction")

func promote() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if m.ChallengeStage(20) != 1: return stop("lake offered")
	print("SITE_REPLAY resumed ",m.ChallengeValue(20)," ",loader.get_node("visitors").Describe())
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return false
	if not await use(control("mission_challenges"), "challenges"): return false
	var tree: Tree = control("mission_offers")
	if tree == null: return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		print("OFFER ",row.get_text(0)," / ",row.get_text(1))
		if row.get_text(1) in ["Offered","Proposé"] and ("pranks" in row.get_text(0).to_lower() or "satisfaction" in row.get_text(0).to_lower()): selected = row
	shot("31_offers")
	if not selected: return stop("lake row")
	for i in 12:
		var rect := tree.get_item_area_rect(selected, 0)
		if rect.end.y < tree.size.y - 5: break
		var point := tree.get_global_rect().get_center()
		var move := InputEventMouseMotion.new()
		move.position = point
		root.push_input(move,true)
		for down in [true,false]:
			var wheel := InputEventMouseButton.new()
			wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
			wheel.position = point
			wheel.pressed = down
			root.push_input(wheel,true)
			await frames(2)
	shot("31_scrolled")
	var position := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,0).get_center()
	if not tree.get_global_rect().has_point(position): return stop("visible lake")
	await click(position)
	shot("32_review")
	var tickets: int = m.GoldenTickets
	var shares: int = m.SharesOwned
	if not await use(control("mission_accept"), "accept lake"): return false
	if m.ChallengeStage(20) != 2: return stop("lake accepted")
	if not await use(control("mission_dismiss"),"dismiss"): return false
	for i in 145:
		await frames(36)
		if i % 12 == 0: log_step("lake review","satisfaction 20",str([m.ChallengeStage(20),m.ChallengeValue(20)]))
		if m.ChallengeStage(20) == 4: break
	if m.ChallengeStage(20) != 4 or m.PromotionLevel != 3: return stop("level three")
	if m.GoldenTickets != tickets + 1 or m.SharesOwned != shares + 2000: return stop("lake award once")
	shot("56_promotion")
	if not await save_checkpoint("M"): return false
	print("SITE_REPLAY promotion ",m.PromotionLevel," ",m.GoldenTickets," ",m.SharesOwned)
	return true
