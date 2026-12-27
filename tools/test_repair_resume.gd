# Start a new process with only the in-progress M checkpoint from
# test_mechanic_access.gd and the screenshot directory as the sole argument.
extends "res://tools/test_mechanic_access.gd"

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var dir := "user://saves/Astra/science"
	var files := DirAccess.get_files_at(dir)
	if files.size() != 1: return stop("one repair checkpoint")
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(files[0])))
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel=="science",600,"Science"):return
	# L is the control run. It passes through the same save dialog and then
	# keeps simulating without closing the process. M is the cold branch.
	if saved.Staff[0].Duty.State!=WORKING:
		mode="resume"
		if not await follow_guest(saved,"reloaded"):return
		return stop("missing checkpoint M")
	await track_repair(saved)

func save_checkpoint(suffix: String) -> bool:
	if suffix!="M":return await super.save_checkpoint(suffix)
	await key(KEY_ESCAPE)
	if not await use(label_button(["Save","Sauvegarder"]),"save"):return false
	await frames(8)
	var field: LineEdit = control("SaveName")
	if not await use(field,"save name"):return false
	await key(KEY_END)
	await key(KEY_M,77)
	var path := "user://saves/Astra/science/"+field.text+".otpsave"
	if FileAccess.file_exists(path):return stop("unused M checkpoint")
	var saved := park_data()
	var at := control("Okay").get_global_rect().get_center()
	root.warp_mouse(at)
	var move := InputEventMouseMotion.new()
	move.position=at
	root.push_input(move,true)
	await frames(2)
	for down in [true,false]:
		var button := InputEventMouseButton.new()
		button.button_index=MOUSE_BUTTON_LEFT
		button.position=at
		button.pressed=down
		root.push_input(button,true)
		if down:await frames(1)
	if paused or not FileAccess.file_exists(path) or JSON.parse_string(FileAccess.get_file_as_string(path))!=saved:
		return stop("M saved exactly before resume")
	await track_repair(saved)
	return false

func track_repair(saved: Dictionary):
	var worker = saved.Staff[0]
	var ride = saved.VisitorState.Rides[0].Ride
	if worker.Duty.State!=WORKING or worker.Duty.RideId!=ride.Id or worker.Duty.Timer<=0 or not ride.MechanicRequested:
		return stop("mechanic already at work")
	var fare: int = 10 if ride.Price==null else int(ride.Price)
	if not worker.PatrolSize or not worker.PatrolPosition or saved.Account.AdmissionFee!=10 or fare!=10:
		return stop("patrol and fees in checkpoint")
	var live = park_data()
	for k in ["Turn","Staff","Account","Paths","Objects","VisitorState","GateOpenRequested"]:
		if live[k]!=saved[k]:return stop("repair T0 "+k)
	var due: int = saved.Turn + worker.Duty.Timer
	print("REPAIR T0 ", saved.Turn, " due ",due," balance ",saved.Account.Balance)
	var last := -1
	var released := false
	var sale := false
	for i in 4000:
		if loader.ParkTurn == last:
			await frames(1)
			continue
		last=loader.ParkTurn
		live=park_data()
		if last-int(saved.Turn) in SAMPLES:
			print("REPAIR SAMPLE ",JSON.stringify([last,live.Account,live.Staff,live.VisitorState.Rides[0].Ride,live.VisitorState.Visitors.Random,live.VisitorState.Sales,live.VisitorState.Visitors.People.size()]))
		var member = live.Staff[0]
		var duty = member.Duty
		var entry = live.VisitorState.Rides[0]
		var now = entry.Ride
		if member.Name!=worker.Name or member.PatrolSize!=worker.PatrolSize or member.PatrolPosition!=worker.PatrolPosition or now.Id!=ride.Id:
			return stop("same patrol, employee and ride")
		if now.Price!=ride.Price or live.Account.AdmissionFee!=saved.Account.AdmissionFee:return stop("stable prices")
		if last<due:
			if duty.Timer!=due-last or duty.State!=WORKING or duty.RideId!=now.Id or not now.MechanicRequested or now.Condition!=ride.Condition:
				return stop("one reservation and exact countdown")
		else:
			if duty.RideId!=0 or now.get("MechanicRequested",false):return stop("no duplicate dispatch")
			if not released:
				if last!=due or now.Condition!=100 or now.Life!=ride.Life or entry.Status!=0:return stop("repaired once on due turn")
				released=true
				print("REPAIR released ",last," balance ",live.Account.Balance," takings ",now.Takings)
				shot("185_reopened")
			if not sale and now.Customers>ride.Customers:
				if now.Customers!=ride.Customers+1 or now.Takings!=ride.Takings+fare:return stop("one new sale")
				sale=true
				print("REPAIR sale ",last," balance ",live.Account.Balance," takings ",now.Takings)
			if last==int(saved.Turn)+1000:
				if not sale:return stop("sale before T+1000")
				print("REPAIR passed ",last)
				shot("186_follow_up")
				quit(1 if failed else 0)
				return
		await frames(1)
	return stop("paid ride after resumed repair")
