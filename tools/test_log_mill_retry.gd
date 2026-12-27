# Inc Science, mission 14. Start with a copy of Astra's unmodified N at turn 21669.
# --script .../test_log_mill_retry.gd -- retry|reload Astra <empty capture dir>
# Uses the challenge window, path tool and save dialog. CapturePark is read-only.
extends "res://tools/test_log_mill.gd"

const MILL_GOAL := 21
const MILL_TYPE := 1180
const MILL_ROUTE := [
	[71,61,71,55], [71,55,71,49], [71,49,64,49], [64,49,62,49],
	[62,49,62,43], [62,43,62,37], [62,37,58,37],
]

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 3 or args[0] not in ["retry","reload"] or args[1] != "Astra":
		quit(2)
		return
	player = args[1]
	out = args[2]
	mode = "resume"
	var saved = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/science/Science.otpsave"))
	if not saved or saved.Level != "science":
		quit(2)
		return
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(12)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro",300,"intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null,300,"profile"): return
	await frames(8)
	if not await use(label_button([player]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func(): return loader.CurrentLevel == "science",600,"Science"): return
	# N predates additional staff and circuit fields. Compare the board and
	# relevant park data, never rewrite or normalize the original save.
	var now = JSON.parse_string(loader.CapturePark())
	if now.Turn != saved.Turn or now.Campaign != saved.Campaign or now.Paths != saved.Paths or now.Account != saved.Account:
		return stop("T0 mill challenge, time, paths and finance")
	var old_mill = saved.VisitorState.Rides.filter(func(r): return r.TypeId == MILL_TYPE)
	var live_mill = now.VisitorState.Rides.filter(func(r): return r.TypeId == MILL_TYPE)
	if old_mill.size() != 1 or live_mill.size() != 1 or old_mill[0].Train != live_mill[0].Train:
		return stop("T0 one restored Log Mill train")
	if old_mill[0].Ride.Customers != live_mill[0].Ride.Customers or old_mill[0].Ride.Takings != live_mill[0].Ride.Takings:
		return stop("T0 mill payments")
	print("MILLRETRY T0 ",args[0]," ",now.Turn)
	await frames(120)
	if not await until(func(): return loader.get_node("visitors").GatesOpen,180,"Science open"): return
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	var m = root.find_child("ParkMissions",true,false)
	if not m or m.Number != 14 or m.Here: return stop("mission 14 in Science")
	if args[0] == "reload":
		if not await check_paid_once(m): return
	else:
		if saved.Turn != 21669: return stop("original checkpoint N")
		if not await attempt_twice(m): return
	quit(1 if failed else 0)

func mill_snapshot(m, label: String) -> Dictionary:
	var park = JSON.parse_string(loader.CapturePark())
	var rides = park.VisitorState.Rides.filter(func(r): return r.TypeId == MILL_TYPE)
	if rides.size() != 1:
		stop("one Log Mill simulation")
		return {}
	var mill = rides[0]
	var state := {"turn":int(park.Turn), "stage":m.ChallengeStage(MILL_GOAL),
		"customers":int(mill.Ride.Customers), "takings":int(mill.Ride.Takings),
		"queue":mill.Ride.Queue.size(), "aboard":mill.Train.Riders.size(), "status":int(mill.Status),
		"tickets":m.GoldenTickets, "shares":m.SharesOwned, "promotion":m.PromotionLevel,
		"value":-1, "second":-1, "losses":-1, "state":-1, "result":-1, "end":-1, "offer":-1}
	for row in park.Campaign:
		if row.Section == "offers-science" and row.Key.begins_with("21."):
			state[row.Key.trim_prefix("21.")] = int(row.Value)
		if row.Section == "challenges" and row.Key == "21":
			state.result = int(row.Value)
	if not label.is_empty(): print("MILLRETRY ",label," ",JSON.stringify(state))
	return state

func correct_reward(m, won: bool) -> bool:
	# Challenges.sam [21].CashPrize=0, GTPrize=1, SharePrize=3000, PromoGiven=5.
	# Do not compare the cash balance across running park turns.
	return m.GoldenTickets == (4 if won else 3) and m.SharesOwned == (10900 if won else 7900) and m.PromotionLevel == (5 if won else 4)

func mill_letter(m, phase: String, statuses: Array, accept: bool) -> bool:
	if not await use(control("giz_park"),"park"): return false
	var popup = control("ToolbarPopup")
	if not popup: return stop("park menu")
	var buttons = popup.find_children("*","Button",true,false)
	if buttons.size() < 4: return stop("objectives button")
	if not await use(buttons[3],"objectives"): return false
	if not await use(control("mission_challenges"),"challenges"): return false
	var tree: Tree = control("mission_offers")
	if not tree or not tree.get_root(): return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		if "customer satisfaction drive" in title:
			selected = row
			break
	if not selected: return stop("Customer Satisfaction Drive")
	print("MILLRETRY row ",phase," ",selected.get_text(0)," / ",selected.get_text(1))
	if selected.get_text(1) not in statuses: return stop(phase+" row status")
	var tip := selected.get_tooltip_text(1)
	print("MILLRETRY tooltip ",phase," ",tip)
	if phase == "05_retry":
		if tip not in ["Last attempt failed. You can try again.", "Dernière tentative échouée. Vous pouvez réessayer."]:
			return stop("last loss in the retry tooltip")
	elif not tip.is_empty():
		return stop("last loss tooltip only while offered again")
	await scroll_to_challenge(tree,selected)
	var pos := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,0).get_center()
	if not tree.get_global_rect().has_point(pos): return stop("mill row visible")
	shot(phase+"_list")
	await click(pos)
	shot(phase+"_letter")
	if accept:
		if m.ChallengeStage(MILL_GOAL) != 1: return stop("challenge offered")
		if not await use(control("mission_accept"),"accept challenge"): return false
		if m.ChallengeStage(MILL_GOAL) != 2: return stop("mill preparation")
	elif control("mission_accept") != null or m.ChallengeStage(MILL_GOAL) != 4:
		return stop("won challenge cannot be accepted again")
	return await use(control("mission_dismiss"),"dismiss")

func observe_attempt(m, phase: String, win: bool) -> bool:
	# 005c55a0 and 005c7930. Type 56 can fail one evaluation after state 3
	# begins (005c3db0), even with CheckAtEndOnly. Sample the stage every frame.
	var start := mill_snapshot(m,phase+"_preparing")
	if start.is_empty(): return false
	if start.stage != 2 or start.state != 2 or start.losses != int(win) or not correct_reward(m,false):
		return stop("unchanged prize and loss count during preparation")
	var running := false
	for i in 4700:
		await frames(1)
		var stage: int = m.ChallengeStage(MILL_GOAL)
		if stage == 2 and not running: continue
		if stage == 3:
			if not running:
				running = true
				var active := mill_snapshot(m,phase+"_running")
				if active.is_empty(): return false
				if active.end != start.end + 30 or not correct_reward(m,false):
					return stop("30 day evaluation without an early prize")
				if active.value < 60 or (not win and active.second != 0):
					return stop("mill excitement and first review satisfaction")
				shot(phase+"_running")
			continue
		var final_state := mill_snapshot(m,phase+"_result")
		if final_state.is_empty(): return false
		if not running or stage != (4 if win else 1) or final_state.state != stage:
			return stop(phase+" expected preparing, running, result")
		if final_state.losses != 1 or final_state.result != int(win) or not correct_reward(m,win):
			return stop(phase+" one loss and exact reward")
		if win:
			if final_state.value < 60 or final_state.second < 50 or final_state.takings <= 0:
				return stop("both review thresholds and paid riders")
		elif final_state.customers != 0 or final_state.takings != 0 or final_state.second != 0 or final_state.value < 60:
			return stop("first loss from no satisfaction, not excitement")
		shot(phase+"_result")
		return true
	mill_snapshot(m,phase+"_deadline")
	return stop("mill review timeout")

func attempt_twice(m) -> bool:
	var original := mill_snapshot(m,"offered")
	if original.is_empty(): return false
	if original.stage != 1 or original.losses != 0 or original.result != -1 or original.customers != 0 or original.takings != 0:
		return stop("fresh offer before first customer")
	if original.value < 60 or original.second != 0 or not correct_reward(m,false):
		return stop("unconnected Log Mill at 60+ and zero satisfaction")
	if not await mill_letter(m,"01_first",["Offered","Proposé"],true): return false
	if not await observe_attempt(m,"02_loss",false): return false
	# The same offer remains available. Connect its existing queue through the
	# seven contiguous path strokes used in test_log_mill_path.gd.
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_D,18)
	await pan(KEY_Z,38)
	if not await use(label_button(["Path","Chemin"]),"path"): return false
	for line in MILL_ROUTE:
		if not await stroke(line): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	shot("03_connected")
	var paid := false
	for i in 150:
		await frames(30)
		var state := mill_snapshot(m,"watch" if i % 10 == 0 else "")
		if state.is_empty(): return false
		if state.stage != 1 or state.losses != 1 or not correct_reward(m,false):
			return stop("offer survives path construction with no reward")
		if state.customers > 0 and state.takings > 0 and state.value >= 60 and state.second >= 50:
			paid = true
			break
	mill_snapshot(m,"paid" if paid else "no_payment")
	if not paid: return stop("Log Mill fare and satisfaction at least 50")
	shot("04_paid")
	# The row is offered again. Only its tooltip records the previous failure.
	if not await mill_letter(m,"05_retry",["Offered","Proposé"],true): return false
	if not await observe_attempt(m,"06_win",true): return false
	if not await save_checkpoint("U"): return false
	await frames(65)
	if not correct_reward(m,true) or m.ChallengeStage(MILL_GOAL) != 4:
		return stop("one prize after saving")
	print("MILLRETRY won ",loader.ParkTurn," ",m.GoldenTickets," ",m.SharesOwned," ",m.PromotionLevel)
	return true

func check_paid_once(m) -> bool:
	var snap := mill_snapshot(m,"restored")
	if snap.is_empty(): return false
	if snap.stage != 4 or snap.state != 4 or snap.result != 1 or snap.losses != 1 or not correct_reward(m,true):
		return stop("restored won review and single prize")
	if not await mill_letter(m,"07_restored",["Won","Réussi"],false): return false
	await frames(160)
	var later := mill_snapshot(m,"stable")
	if later.is_empty(): return false
	if later.turn <= snap.turn or later.stage != 4 or later.losses != 1 or later.result != 1 or not correct_reward(m,true):
		return stop("no second award after reviewing and resuming")
	print("MILLRETRY verified ",loader.ParkTurn," ",m.GoldenTickets," ",m.SharesOwned," ",m.PromotionLevel)
	return true
