# Load R from test_world_research on a copy of the isolated Jungle profile.
# All changes use park controls. No game state or progression is injected.
extends "res://tools/test_world_keys.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=1:
		quit(2)
		return
	out = args[0]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await enter_park("jungle"): return
	var folder := "user://saves/OpenTP/jungle/"
	var disk
	for name in DirAccess.get_files_at(folder):
		if name.ends_with("R.otpsave"):
			disk = JSON.parse_string(FileAccess.get_file_as_string(folder+name))
	if disk==null or not disk.VisitorState.Research.get("Upgrades",[]).any(func(s):return s.ObjectId==1100 and s.Level==1):
		return stop("Jungle checkpoint R with Belly Bounce research")
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]): await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load research"): return
	await frames(8)
	var list: Tree = control("Saves")
	if not list or list.get_root().get_child_count()!=1: return stop("R as only save")
	if not await choose_row(list,list.get_root().get_first_child()): return
	if not await use(control("Okay"),"confirm load"): return
	if not await until(func():return loader.CurrentLevel=="jungle" and loader.ParkTurn>=disk.Turn,360,"restored turn"): return
	park_visitors = loader.get_node_or_null("visitors")
	await frames(24)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await add_ride(1100,500,37): return
	if not await use(control("giz_staff"),"staff"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"hire"): return
	if not await use(control("Mechanic"),"World mechanic"): return
	var candidates: Tree = control("Candidates")
	if not candidates or not candidates.get_root() or not candidates.get_root().get_first_child():
		return stop("mechanic candidates")
	var candidate := candidates.get_root().get_first_child()
	var wage := candidate.get_text(1).to_int()
	if not await choose_row(candidates,candidate): return
	shot("01_mechanic")
	if not await use(control("Hire"),"hire mechanic"): return
	if not await world_tile(Vector2i(38,ROAD)): return
	await frames(10)
	var snap = JSON.parse_string(loader.CapturePark())
	var roster = snap.Staff.filter(func(p):return p.Role=="Mechanic")
	if roster.size()!=1 or not roster[0].has("WorldGrade"): return stop("one mechanic with a World grade")
	var grade := int(roster[0].WorldGrade)
	if grade<1 or grade>3 or wage!=int(roster[0].MonthlyWage) or wage!=[4,5,6,8,12][grade]*30:
		return stop("Jungle mechanic grade and pay")
	for center in [Vector2i(37,30),Vector2i(37,29),Vector2i(36,30),Vector2i(38,30)]:
		if not await world_tile(center): return
		await frames(8)
		if control("Ride"): break
	var order: Button = control("Upgrade")
	if not order or order.disabled or not "400" in order.text: return stop("Belly Bounce upgrade at 400")
	shot("02_upgrade")
	if not await use(order,"order upgrade"): return
	if not await use(control("Done"),"dismiss ride"): return
	var first_work := -1
	var last_turn := -1
	var price := 400
	var duration: int = 2*[80,60,40,30,20][grade]
	var before := int(loader.ParkBalance)
	var expiry := -1
	for i in 2000:
		await frames(1)
		if last_turn==loader.ParkTurn: continue
		var previous := last_turn
		last_turn = loader.ParkTurn
		snap = JSON.parse_string(loader.CapturePark())
		var ride = snap.VisitorState.Rides.filter(func(r):return r.TypeId==1100)[0]
		var upgrade = ride.Ride.get("Upgrade",{})
		if upgrade.get("Level",0)==1:
			if first_work<0 or ride.Status!=0 or upgrade.get("Requested",false): return stop("completed and reopened ride")
			if previous>=expiry or last_turn<expiry: return stop("completion at timer zero plus one")
			if before-loader.ParkBalance!=price: return stop("one payment on completion")
			print("WORLD_WORK_OK ",grade," ",wage," ",duration," ",first_work," ",expiry," ",last_turn," ",price)
			shot("04_reopened")
			await frames(12)
			if not await save_checkpoint("U"): return
			quit(0)
			return
		if ride.Status!=4 or not upgrade.get("Requested",false): return stop("closed for pending work")
		var worker = snap.Staff.filter(func(p):return p.Role=="Mechanic")[0].Duty
		if worker.RideId==ride.Ride.Id and worker.State==3:
			if first_work<0:
				first_work=last_turn
				expiry=last_turn+int(worker.Timer)+1
				if worker.Timer>duration or worker.Timer<duration-(last_turn-previous):
					return stop("grade-dependent initial mechanic timer")
				shot("03_work")
			if last_turn+int(worker.Timer)+1!=expiry: return stop("one decrement per working turn")
		before=loader.ParkBalance
	return stop("mechanic did not finish")
