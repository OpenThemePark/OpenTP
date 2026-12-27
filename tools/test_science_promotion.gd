# Run with -- resume Astra <shots> and a copy of the mission 02 Science save.
# Wait for the offer, accept it, verify both prizes, then use the real Start button.
extends "res://tools/test_campaign_replay.gd"

func check_promotion() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if m.Number != 2 or m.PromotionLevel != 0: return stop("mission 02 before promotion")
	if m.ChallengeStage(14) == 3:
		log_step("resumed inspection", "running", str(m.ChallengeValue(14)))
		return await finish_review(m, m.GoldenTickets, m.SharesOwned)
	if not await until(func(): return m.ChallengeStage(14) == 1, 12000, "Safety Review offered"): return false
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_Z, 5)
	await pan(KEY_D, 3)
	shot("30_service")
	if not await dispatch_engineer(0, 54): return false
	for i in 120:
		var rides = JSON.parse_string(loader.CapturePark()).VisitorState.Rides
		if i % 10 == 0: log_step("conditions", "repair", str(rides.map(func(r): return r.Ride.Condition)))
		if rides[0].Ride.Condition >= 90: break
		await frames(10)
	# 005c797e only measures accepted challenges. Read the actual rides
	# while the letter is still offered, before asking for the inspection.
	var lowest := func():
		var rides = JSON.parse_string(loader.CapturePark()).VisitorState.Rides
		return rides.map(func(r): return r.Ride.Condition).min()
	if not await until(func(): return lowest.call() >= 55, 1800, "repairs before inspection"): return false
	log_step("repaired", "condition at least 55", str(lowest.call()))
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return false
	if not await use(control("mission_challenges"), "challenges"): return false
	var tree: Tree = control("mission_offers")
	if tree == null: return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		print("OFFER ",row.get_text(0)," / ",row.get_text(1))
		if "safety" in row.get_text(0).to_lower() or "sécurité" in row.get_text(0).to_lower(): selected = row
	shot("31_offers")
	if not selected: return stop("safety row")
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
	if not tree.get_global_rect().has_point(position): return stop("visible Safety Review")
	await click(position)
	shot("32_review")
	var tickets: int = m.GoldenTickets
	var shares: int = m.SharesOwned
	if not await use(control("mission_accept"), "accept Safety Review"): return false
	if m.ChallengeStage(14) != 2: return stop("15 day preparation")
	if not await use(control("mission_dismiss"), "close challenges"): return false
	if not await until(func(): return m.ChallengeStage(14) == 3, 1400, "30 day run"): return false
	shot("33_running")
	if not await dispatch_engineer(2, 42): return false
	if not await save_checkpoint("E"): return false
	return await finish_review(m, tickets, shares)

func finish_review(m: Node, tickets: int, shares: int) -> bool:
	for i in 200:
		if m.ChallengeStage(14) != 3: break
		await frames(12)
		if i % 20 == 0: log_step("review", "minimum condition", str(m.ChallengeValue(14)))
	log_step("review result", "promotion 2", str([m.ChallengeStage(14), m.PromotionLevel, m.GoldenTickets, m.SharesOwned]))
	if m.ChallengeStage(14) != 4 or m.PromotionLevel != 2: return stop("Safety Review won")
	if m.GoldenTickets != tickets + 2 or m.SharesOwned != shares + 1900: return stop("reward once")
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "promotion"): return false
	shot("34_manager")
	if not await use(control("mission_activate"), "unlock water"): return false
	if not await until(func(): return m.Number == 3, 1500, "mission 03"): return false
	await frames(100)
	shot("35_water")
	if not await save_checkpoint("F"): return false
	print("SAFETY_REPLAY mission 03")
	return true

func dispatch_engineer(index: int, x: int) -> bool:
	var at := root.get_camera_3d().unproject_position(Vector3(x * 10 + 5,0,-345))
	log_step("right click", "ride menu", str(at))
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
	shot("30_engineer")
	if not popup or not popup.visible or popup.get_item_id(0) != 100: return stop("engineer command")
	log_step("engineer", "first action", popup.get_item_text(0))
	var point := Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * 0.21)
	await click(point)
	var ride = JSON.parse_string(loader.CapturePark()).VisitorState.Rides[index].Ride
	return ride.get("MechanicRequested", false) or stop("mechanic on call")
