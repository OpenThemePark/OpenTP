# Inc Arabian. B has only obstacle research. C has researched 3415 but no counter.
# Only snapshots produced by the park UI can supply E (running) or F (won).
extends "res://tools/test_campaign_replay.gd"

const TIDY_DAY := 864000000000

func tidy_state(data:Dictionary) -> Dictionary:
	var record:Dictionary={}
	for row in data.Campaign:
		if row.Section=="offers-arabian" and row.Key.begins_with("1."):
			record[row.Key.substr(2)]=int(row.Value)
	return record

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["before","inspect","cold","won"]:
		quit(2)
		return
	player="Astra"
	mode="resume"
	out=args[1]
	var stage:String=args[0]
	var disk=JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/arabian/Arabian.otpsave"))
	if not disk or disk.Level!="arabian" or disk.Objects.any(func(o):return o.TypeId in [3201,3202,3203,3205,3207,3415]):
		return stop("Arabian without a researched shop built")
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"):return
	if not await use(control("tile1"),"Inc"):return
	if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button([player]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel=="arabian",600,"Arabian"):return
	var m=root.find_child("ParkMissions",true,false)
	var live=JSON.parse_string(loader.CapturePark())
	for field in ["Turn","Account","Campaign","Paths","Objects","VisitorState"]:
		if live[field]!=disk[field]:return stop("exact initial "+field)
	if not await until(func():return m.Number==16,120,"saved mission"):return
	var visitors=loader.get_node("visitors")
	if visitors.ResearchDone(3415)!=(stage!="before"):return stop("expected ice cream research")
	print("TIDY_BASE ",stage," ",disk.Turn," ",disk.VisitorState.Research.Done," ",tidy_state(disk))
	if stage=="before":
		var until_tick:int=loader.ParkTimeTicks+6*TIDY_DAY
		if not await until(func():return loader.ParkTimeTicks>=until_tick,1600,"six days without shop research"):return
		if m.ChallengeStage(1)!=0 or not tidy_state(JSON.parse_string(loader.CapturePark())).is_empty():return stop("no inspection after obstacle research")
	elif stage=="won":
		if not await until(func():return m.ChallengeStage(1)==4,150,"won inspection"):return
		var balance:int=loader.ParkBalance
		await frames(140)
		if m.GoldenTickets!=4 or m.ChallengeStage(1)!=4 or loader.ParkBalance>=balance+5000:return stop("no repeat credit")
	else:
		if m.GoldenTickets!=1:return stop("one ticket before inspection")
		if stage=="inspect":
			if not await until(func():return m.ChallengeStage(1)==1,1400,"Tidiness Inspection offered"):return
			print("TIDY_OFFER ",loader.ParkTurn," ",tidy_state(JSON.parse_string(loader.CapturePark())))
			if not await take_offer(m,1,"inspection"):return
			if m.ChallengeStage(1)!=2:return stop("31 days preparation")
			if not await until(func():return m.ChallengeStage(1)==3,5500,"running inspection"):return
			if not await save_checkpoint("E"):return
		else:
			if not await until(func():return m.ChallengeStage(1)==3,120,"running inspection preserved"):return
			if tidy_state(live)!=tidy_state(disk):return stop("deadline and value restored")
		var slot:=tidy_state(JSON.parse_string(loader.CapturePark()))
		print("TIDY_RUN ",loader.ParkTurn," ",slot)
		if slot.get("type")!=43 or slot.get("state")!=3 or not slot.has("deadlineSecond"):return stop("running type 43 and deadline")
		var deadline:int=slot.end*TIDY_DAY+slot.deadlineSecond*10000000
		var cash:int=loader.ParkBalance
		var prior_ticks:int=loader.ParkTimeTicks
		for i in 5500:
			if m.ChallengeStage(1)!=3:break
			cash=loader.ParkBalance
			prior_ticks=loader.ParkTimeTicks
			await frames(1)
		print("TIDY_RESULT ",loader.ParkTurn," stage ",m.ChallengeStage(1)," dirty ",m.ChallengeValue(1)," cash delta ",loader.ParkBalance-cash," tickets ",m.GoldenTickets," left ",deadline-loader.ParkTimeTicks)
		if m.ChallengeStage(1)!=4 or m.GoldenTickets!=4:return stop("one cleanliness win and three tickets")
		if deadline-prior_ticks<TIDY_DAY or deadline-loader.ParkTimeTicks>=TIDY_DAY:return stop("native last day transition")
		if loader.ParkBalance-cash!=5000:return stop("net award on the winning turn")
		if not await save_checkpoint("F"):return
		shot("03_tidiness")
	print("TIDY_",stage.to_upper(),"_OK ",loader.ParkTurn," ",m.GoldenTickets)
	quit(1 if failed else 0)
