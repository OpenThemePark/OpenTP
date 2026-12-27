# Science mission 02, challenge 14. Three UI resumes of Astra on the same branch.
# Science.otpsave -> New saveL (lost) -> New saveW (won) -> verify after reload.
# Inherit the right-click service command from the original safety6 run.
extends "res://tools/test_science_promotion.gd"

const GOAL := 14
const TYPES := [1100,1101,1140]
const COLUMNS := [54,48,42]
const RETRY_HINTS := ["Last attempt failed. You can try again.", "Dernière tentative échouée. Vous pouvez réessayer."]
var requests := {}
var repaired := {}

func reward(m, won: bool) -> bool:
	return [m.PromotionLevel,m.GoldenTickets,m.SharesOwned] == ([2,2,2900] if won else [0,0,1000])

func snapshot(m, label: String = "") -> Dictionary:
	var p = JSON.parse_string(loader.CapturePark())
	var r := {"turn":int(p.Turn), "stage":m.ChallengeStage(GOAL), "state":-1, "type":-1,
		"value":-1, "losses":-1, "result":-1, "end":-1, "offer":-1,
		"condition":[], "pending":[], "status":[], "worker":0, "job":-1,
		"tickets":m.GoldenTickets, "shares":m.SharesOwned, "promotion":m.PromotionLevel}
	for item in p.Campaign:
		if item.Section == "offers-science" and item.Key.begins_with("14."):
			r[item.Key.trim_prefix("14.")] = int(item.Value)
		if item.Section == "challenges" and item.Key == "14": r.result = int(item.Value)
	for ride in p.VisitorState.Rides:
		var i: int = r.condition.size()
		if i >= TYPES.size() or int(ride.TypeId) != TYPES[i] or int(ride.Ride.Id) != i+1:
			stop("Science rides and service targets")
			return {}
		r.condition.append(float(ride.Ride.Condition))
		r.pending.append(ride.Ride.get("MechanicRequested",false))
		r.status.append(int(ride.Status))
	for staff in p.Staff:
		if staff.Role == "Mechanic" and staff.Duty != null:
			r.worker = int(staff.Duty.RideId)
			r.job = int(staff.Duty.State)
	if r.condition.size() != 3 or r.job < 0:
		stop("one mechanic and three rides")
		return {}
	if label != "": print("SAFETY14 ",label," ",JSON.stringify(r))
	return r

func show_review(m, label: String, retry: bool, won: bool, accept: bool) -> bool:
	if not await use(control("giz_park"),"park"): return false
	var popup = control("ToolbarPopup")
	if not popup: return stop("park menu")
	var buttons = popup.find_children("*","Button",true,false)
	if buttons.size() < 4 or not await use(buttons[3],"objectives"): return stop("objectives button")
	if not await use(control("mission_challenges"),"challenges"): return false
	var tree: Tree = control("mission_offers")
	if not tree or not tree.get_root(): return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		if "safety" in title or "sécurité" in title:
			selected = row
			break
	if not selected: return stop("Safety Review row")
	var tip := selected.get_tooltip_text(1)
	var status := selected.get_text(1)
	print("SAFETY14 row ",label," ",selected.get_text(0)," / ",status," hint=",tip)
	if status not in (["Won","Réussi"] if won else ["Offered","Proposé"]): return stop(label+" status")
	if (retry and tip not in RETRY_HINTS) or (not retry and not tip.is_empty()): return stop(label+" retry tooltip")
	await scroll_to_challenge(tree,selected)
	var pos := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,0).get_center()
	if not tree.get_global_rect().has_point(pos): return stop("visible Safety Review")
	if retry:
		var over := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,1).get_center()
		if not tree.get_global_rect().has_point(over): return stop("visible status column")
		root.warp_mouse(over)
		var motion := InputEventMouseMotion.new()
		motion.position = over
		motion.global_position = over
		root.push_input(motion,true)
		await frames(9)
	shot(label+"_list")
	await click(pos)
	shot(label+"_letter")
	var button := control("mission_accept") as Button
	if won:
		if button or m.ChallengeStage(GOAL) != 4: return stop("won offer cannot be accepted again")
	else:
		if not button or button.disabled or m.ChallengeStage(GOAL) != 1: return stop("available review")
		if accept:
			if not await use(button,"accept Safety Review"): return false
			if m.ChallengeStage(GOAL) != 2: return stop("15 days of preparation")
	return await use(control("mission_dismiss"),"dismiss")

func lose_review(m) -> bool:
	if not await until(func():return m.ChallengeStage(GOAL) == 1,12000,"Safety Review offered"): return false
	var offered := snapshot(m,"original")
	if offered.is_empty() or offered.type != 46 or offered.losses != 0 or offered.result != -1 or not reward(m,false):
		return stop("first Safety Review, no previous result")
	if not await show_review(m,"01_offer",false,false,true): return false
	var prep := snapshot(m,"first_prep")
	if prep.state != 2 or prep.losses != 0: return stop("loss branch preparation")
	if not await until(func():return m.ChallengeStage(GOAL) != 2,1600,"first inspection"): return false
	var active := snapshot(m,"first_run")
	if active.state != 3 or active.end != prep.end+30 or not reward(m,false): return stop("30-day first inspection")
	if not await until(func():return m.ChallengeStage(GOAL) != 3,2400,"loss from wear"): return false
	var lost := snapshot(m,"lost")
	if lost.state != 1 or lost.stage != 1 or lost.losses != 1 or lost.result != 0 or not reward(m,false):
		return stop("lost and offered with no prize")
	if lost.value >= 10 or int(lost.condition.min()) != lost.value or lost.offer != offered.offer:
		return stop("minimum condition under 10, same offer")
	shot("02_lost")
	if not await show_review(m,"03_reoffered",true,false,false): return false
	if not await save_checkpoint("L"): return false
	var saved := snapshot(m,"saved_loss")
	return (saved.state == 1 and saved.losses == 1 and saved.result == 0 and reward(m,false)) or stop("saved loss")

# A request is a toggle. Never cancel a pending call, and let the existing mechanic
# finish an automatic repair if she is already on her way to the same ride.
func service(s: Dictionary) -> bool:
	var target := -1
	for i in TYPES.size():
		if requests.has(i) and not s.pending[i] and s.condition[i] > requests[i]:
			print("SAFETY14 repaired ",TYPES[i]," turn=",s.turn," before=",requests[i]," after=",s.condition[i])
			repaired[i] = true
			requests.erase(i)
		if s.pending[i] or s.worker == i+1 or s.condition[i] >= 60 or s.status[i] != 0: continue
		if target == -1 or s.condition[i] < s.condition[target]: target = i
	if target != -1:
		print("SAFETY14 dispatch ",TYPES[target]," turn=",s.turn," condition=",s.condition[target])
		if not await dispatch_engineer(target,COLUMNS[target]): return false
		requests[target] = s.condition[target]
	return true

func retry_review(m) -> bool:
	var retry := snapshot(m,"restored_loss")
	if retry.is_empty() or retry.state != 1 or retry.type != 46 or retry.losses != 1 or retry.result != 0 or not reward(m,false):
		return stop("same loss before repair")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	await pan(KEY_Z,5)
	await pan(KEY_D,3)
	shot("04_service")
	# The original safety6 run used 55 as a margin. The SAM threshold is 10.
	var ready := false
	for i in 280:
		var s := snapshot(m,"standby" if i%18 == 0 else "")
		if s.is_empty() or s.stage != 1 or s.losses != 1 or not reward(m,false): return stop("unpaid during repairs")
		if not await service(s): return false
		if s.value >= 55 and s.condition.min() >= 55 and not repaired.is_empty():
			ready = true
			break
		await frames(12)
	if not ready: return stop("manual repair and condition margin")
	if not await show_review(m,"05_retry",true,false,true): return false
	var prep := snapshot(m,"retry_prep")
	if prep.state != 2 or prep.losses != 1 or prep.result != 0 or not reward(m,false): return stop("retry began without a prize")
	var running := false
	for i in 420:
		var s := snapshot(m,"inspection" if i%18 == 0 else "")
		if s.is_empty(): return false
		if s.stage == 4:
			if not running or s.losses != 1 or s.result != 1 or s.state != 4 or s.value < 10 or not reward(m,true):
				return stop("won once after 30 days with minimum condition 10")
			snapshot(m,"won")
			shot("06_won")
			if not await save_checkpoint("W"): return false
			var saved := snapshot(m,"saved_win")
			return (saved.state == 4 and saved.result == 1 and saved.losses == 1 and reward(m,true)) or stop("saved win")
		if s.stage not in [2,3] or s.losses != 1 or not reward(m,false): return stop("inspection active, no early reward")
		if s.stage == 3 and not running:
			if s.end != prep.end + 30: return stop("30 days for retry")
			running = true
			snapshot(m,"retry_run")
			shot("05_inspection")
		if not await service(s): return false
		await frames(12)
	return stop("inspection deadline")

func verify_paid_once(m) -> bool:
	var restored := snapshot(m,"restored_win")
	if restored.is_empty() or restored.type != 46 or restored.state != 4 or restored.result != 1 or restored.losses != 1 or not reward(m,true):
		return stop("same single prize after cold start")
	if not await show_review(m,"07_paid",false,true,false): return false
	await frames(180)
	var later := snapshot(m,"unique")
	return (later.turn > restored.turn and later.state == 4 and later.losses == 1 and later.result == 1 and reward(m,true)) or stop("unique promotion and prizes after more park turns")

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 3 or args[0] not in ["loss","retry","reload"] or args[1] != "Astra":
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
	var now = JSON.parse_string(loader.CapturePark())
	if now.Turn != saved.Turn or now.Account.Balance != saved.Account.Balance or now.VisitorState.Rides.size() != 3:
		return stop("same time, cash and rides at cold start")
	for i in TYPES.size():
		var old = saved.VisitorState.Rides[i]
		var live = now.VisitorState.Rides[i]
		if old.TypeId != live.TypeId or old.Ride.Condition != live.Ride.Condition or old.Ride.get("MechanicRequested",false) != live.Ride.get("MechanicRequested",false):
			return stop("same condition and pending calls on resume")
	if args[0] != "loss" and now.Campaign != saved.Campaign: return stop("same board and prizes on resume")
	print("SAFETY14 T0 ",args[0]," ",now.Turn," cash=",now.Account.Balance)
	await frames(22)
	if not await until(func(): return loader.get_node("visitors").GatesOpen,180,"Science open"): return
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	var m = root.find_child("ParkMissions",true,false)
	if not m or m.Number != 2: return stop("Science mission 02")
	match args[0]:
		"loss":
			if saved.Turn != 4488: return stop("original Science checkpoint")
			if not await lose_review(m): return
		"retry":
			if not await retry_review(m): return
		"reload":
			if not await verify_paid_once(m): return
	quit(1 if failed else 0)
