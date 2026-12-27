# S06. Re-run the safety6 UI route and resume the exact E it writes.
# After E no UI action may alter the service schedule or consume the promotion.
extends "res://tools/test_science_promotion.gd"

var observing := false
var previous_turn := -1
var previous_board := ""
var review_missions: Node

func record_frame():
	if not observing or paused or loader.CurrentLevel != "science": return
	var t: int = loader.ParkTurn
	var stage: int = review_missions.ChallengeStage(14)
	var value: int = review_missions.ChallengeValue(14)
	var board := str([stage,value,review_missions.GoldenTickets,review_missions.SharesOwned])
	if board != previous_board:
		print("REVIEWBOARD ",t," ",frame," ",board)
		previous_board = board
	if previous_turn == t: return
	previous_turn = t
	var d = JSON.parse_string(loader.CapturePark())
	var state = d.VisitorState
	var v = state.Visitors
	var signatures := {}
	for key in ["Rides","Clock","Bumpers","Arrival","Transport","Gate"]:
		signatures[key] = hash(JSON.stringify(state.get(key)))
	for key in ["People","Litter","Blocks"]:
		signatures[key] = hash(JSON.stringify(v.get(key)))
	for key in ["Staff","Account","Campaign"]:
		signatures[key] = hash(JSON.stringify(d[key]))
	# Compare the challenge and all awards separately from the UI voice latch.
	var progress: Array = d.Campaign.filter(func(row): return row.Section != "campaign" or row.Key != "ready")
	signatures["progress"] = hash(JSON.stringify(progress))
	if stage == 4 and d.Campaign.size() != progress.size():
		var ready = d.Campaign.filter(func(row): return row.Section == "campaign" and row.Key == "ready")
		print("REVIEWREADY ", t, " ", JSON.stringify(ready))
	signatures["ride_parts"] = state.Rides.map(func(r): return [hash(JSON.stringify(r.Ride)), hash(JSON.stringify(r.Script.Machine)), hash(JSON.stringify(r.Script.Host))] if r.Script else [])
	var payments := []
	for p in v.People: payments.append([int(p.Id),int(p.Spent),p.Paid])
	var stamp := {"turn":t,"rng":int(v.Random),"count":v.People.size(),"cash":int(d.Account.Balance),
		"sales":int(state.Sales),"bus":int(state.Arrival.LastDeparture),"stage":stage,"score":value,
		"tickets":review_missions.GoldenTickets,"shares":review_missions.SharesOwned,
		"condition":state.Rides.map(func(r):return r.Ride.Condition),
		"customers":state.Rides.map(func(r):return r.Ride.Customers),
		"receipts":state.Rides.map(func(r):return r.Ride.Takings),
		"payments":payments,"sig":signatures}
	print("REVIEWTURN ",JSON.stringify(stamp))

func save_checkpoint(suffix: String) -> bool:
	if suffix == "E": observing = true
	return await super(suffix)

func finish_review(m: Node, tickets: int, shares: int) -> bool:
	var branch := OS.get_cmdline_user_args()[0]
	var filename := "New saveE" if branch == "continuous" else "Science"
	var saved = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/science/"+filename+".otpsave"))
	var entries := {}
	for row in saved.Campaign:
		if row.Section == "offers-science": entries[row.Key] = int(row.Value)
	if entries.get("14.state") != 3 or entries.get("14.type") != 46: return stop("E mid-inspection")
	var end_turn := ceili(float(entries["14.end"]) * 86400.0 / 3750.0)
	var last_turn := end_turn + 72
	print("REVIEWSPAN ",branch," ",int(saved.Turn)," ",end_turn," ",last_turn)
	if not await until(func():return previous_turn >= last_turn,3600,"same end turn after the deadline"): return false
	observing = false
	print("REVIEWEND ",branch," ",previous_turn," ",loader.ParkBalance," ",m.ChallengeStage(14)," ",m.GoldenTickets," ",m.SharesOwned)
	if m.ChallengeStage(14) != 4 or m.GoldenTickets != tickets + 2 or m.SharesOwned != shares + 1900 or m.PromotionLevel != 2:
		return stop("one safety promotion by the matched turn")
	return true

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["continuous","cold"]:
		quit(2)
		return
	player = "Astra"
	mode = "resume"
	out = args[1]
	var saved = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/science/Science.otpsave"))
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(12)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func():return loader.CurrentLevel == "wIntro",300,"intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0") != null,300,"profile"): return
	await frames(8)
	if not await use(label_button([player]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func():return loader.CurrentLevel == "science",600,"Science"): return
	review_missions = root.find_child("ParkMissions",true,false)
	if loader.ParkTurn != int(saved.Turn) or loader.ParkBalance != int(saved.Account.Balance):
		return stop("T0 time and cash")
	if args[0] == "cold":
		var live = JSON.parse_string(loader.CapturePark())
		for key in ["Campaign","Account","Staff","VisitorState"]:
			if live[key] != saved[key]: return stop("cold T0 "+key)
		observing = true
		record_frame()
	elif saved.Turn != 4488: return stop("original mission 02")
	process_frame.connect(record_frame)
	await frames(22)
	if not await until(func():return loader.get_node("visitors").GatesOpen,180,"Science open"): return
	if args[0] == "cold":
		if not await until(func():return review_missions.ChallengeStage(14) == 3,100,"inspection restored"): return
		if not await finish_review(review_missions,review_missions.GoldenTickets,review_missions.SharesOwned): return
	elif not await check_promotion(): return
	quit(1 if failed else 0)
