extends "res://tools/test_science_capacity.gd"

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return
	var m = root.find_child("ParkMissions",true,false)
	var park = JSON.parse_string(loader.CapturePark())

	var dir := "user://saves/Astra/arabian"
	var expected=JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(DirAccess.get_files_at(dir)[0])))
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if park[field]!=expected[field]: return stop("T0 Arabian "+field)
	var current:=5
	for entry in park.Campaign:
		if entry.Section=="campaign" and entry.Key=="mission": current=int(entry.Value)
	if not await until(func(): return m.Number==current, 120, "Arabian mission restored"): return

	if OS.get_environment("OPENTPI_TRACE_SHOP")=="1":process_frame.connect(track_shop)
	await frames(120)
	if m.Number!=17 or m.SharesOwned!=10900 or not m.HasAward(5):return stop("finale")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not m.HasAward(3):return stop("saved awards")
	if m.ChallengeStage(16)==4:
		if m.GoldenTickets!=2:return stop("saved ticket reward")
		await frames(300)
		if m.GoldenTickets!=2 or m.SharesOwned!=10900:return stop("unique ticket reward")
		shot("128_balloons")
		print("ARABIAN_BALLOONS saved")
		quit(0)
		return
	var visitors=loader.get_node("visitors")
	if m.ChallengeStage(16)!=3:
		var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
		if not park.Objects.any(func(o):return o.TypeId==3206):
			if not await polar_buy(cursor,"Shops",["balloon"],3206,26,[48,47,43,42,44,51,52,41,40],[28]):return
			if not await save_checkpoint("I"):return
		for i in 120:
			await frames(36)
			if m.ChallengeStage(16)==1:break
			if i%10==0:print("BALLOON TRIGGER ",m.ChallengeValue(16)," ",visitors.Describe().get_slice(" | ride 4 ",1).left(82))
		if not await save_checkpoint("L"):return
		if not await polar_buy(cursor,"Shops",["balloon"],3206,26,[52,51,48,47,44,41,40],[28,29,27]):return
		await frames(36)
		if not await save_checkpoint("M"):return
		if not await take_offer(m,16,"balloon"):return
		if not await save_checkpoint("J"):return
	for i in 85:
		await frames(30)
		if i%5==0 or m.ChallengeStage(16) in [1,4]:print("BALLOON RUN ",m.ChallengeStage(16)," ",m.ChallengeValue(16)," ",visitors.Describe().get_slice(" | ride 4 ",1).left(82))
		if m.ChallengeStage(16) in [1,4]:break
	if m.ChallengeStage(16)==1:
		if not await save_checkpoint("N"):return
		if not await take_offer(m,16,"balloon"):return
		for i in 85:
			await frames(30)
			if i%6==0:print("BALLOON RETRY ",m.ChallengeStage(16)," ",m.ChallengeValue(16))
			if m.ChallengeStage(16) in [1,4]:break
	if m.ChallengeStage(16)!=4 or m.GoldenTickets!=2:return stop("balloons")
	if not await save_checkpoint("K"):return
	print("ARABIAN_BALLOONS sold")
	quit(0)

var traced_turn:=-1
func track_shop():
	if loader.ParkTurn==traced_turn or loader.ParkTurn<21751 or loader.ParkTurn>22192:return
	traced_turn=loader.ParkTurn
	var data=JSON.parse_string(loader.CapturePark())
	var state=data.VisitorState
	var r=state.Rides
	var v=state.Visitors
	var signatures=[]
	for a in [v.Random, v.People, state.Rides, data.Staff, state.Clock,data.Account,data.Campaign]:
		signatures.append(hash(JSON.stringify(a)))
	print("SHOP_TRACE ",traced_turn," ",signatures," ",r[3].Ride.Customers+r[4].Ride.Customers)
	if traced_turn<21780 or traced_turn%10==0:
		var file=FileAccess.open(out.path_join("t%d.json"%traced_turn),FileAccess.WRITE)
		file.store_string(JSON.stringify(data))
		file.close()
