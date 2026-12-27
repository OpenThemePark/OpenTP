# Science mission 02, completed through real UI on a clean profile.
# F02 challenge 5. All transitions use the park controls and the automatic clock.
extends "res://tools/test_campaign_replay.gd"

func capture() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func staff_record(d:Dictionary)->Dictionary:
	var r:={"result":-1,"losses":0,"state":0}
	for x in d.Campaign:
		if x.Section=="offers-science" and x.Key.begins_with("5."):
			r[x.Key.trim_prefix("5.")]=int(x.Value)
		if x.Section=="challenges" and x.Key=="5":r.result=int(x.Value)
	return r

func low(d:Dictionary)->int:
	var n:=100
	for p in d.Staff:
		if p.get("Happiness")==null:return -1
		n=mini(n,int(p.Happiness))
	return n

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=3 or args[0] not in ["win","lose","cold","wait","retry"]:return stop("case")
	var stage:=args[0]
	mode="resume"
	player=args[1]
	out=args[2]
	var disk:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/science/Science.otpsave"))
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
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
	var d:=capture()
	if d.Turn!=disk.Turn or d.Staff!=disk.Staff or staff_record(d)!=staff_record(disk):return stop("T0 roster and board")
	var m=root.find_child("ParkMissions",true,false)
	if not await until(func():return m.Number==2 and m.Here,160,"mission 2"):return
	var tickets:int=m.GoldenTickets
	print("FIVE_LOAD ",d.Turn," minimum=",low(d)," tickets=",tickets," roster=",d.Staff.size()," board=",staff_record(d))
	if low(d)<0 or not d.GateOpenRequested:return stop("open park with authentic conditions")
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"):return
	if stage=="cold":
		await frames(240)
		if m.ChallengeStage(5)!=4 or staff_record(capture())!=staff_record(disk) or tickets!=m.GoldenTickets or staff_record(disk).result!=1:return stop("victory preserved once")
		shot("cold")
		print("FIVE_COLD_OK ",loader.ParkTurn," tickets=",tickets)
		quit(0)
		return
	if stage=="retry":
		if staff_record(d).result!=0 or staff_record(d).losses!=1 or tickets!=0 or m.ChallengeStage(5)!=1:return stop("first loss preserved")
		if d.Objects.any(func(x):return x.TypeId==1400):return stop("lost without staff room")
		for i in 4:await key(KEY_DOWN)
		await pan(KEY_Z,4)
		if not await buy_staff_room():return
		var restored:=capture()
		if restored.Objects.filter(func(x):return x.TypeId==1400).size()!=1:return stop("one staff room restored")
		if not await use(label_button(["Select","Sélection"]),"select"):return
		shot("rebuilt")
		for i in 200:
			d=capture()
			if i%10==0:print("FIVE_RECOVER ",d.Turn," minimum=",low(d)," staff=",d.Staff.map(func(p):return [p.Role,p.Happiness]))
			if low(d)>=65:break
			await frames(45)
		if low(capture())<65:return stop("all staff recovered before retry")
		if m.GoldenTickets!=tickets or staff_record(capture()).losses!=1:return stop("no award on recovery")
	if stage in ["win","lose"]:
		if m.ChallengeStage(5)!=0 or d.Staff.any(func(p):return p.Role=="Entertainer"):return stop("D no entertainer or offer")
		for i in 4:await key(KEY_DOWN)
		await pan(KEY_Z,4)
		if stage=="lose":
			if not await use(label_button(["Demolish","Démolir"]),"remove staff room"):return
			for i in 2:
				if not await tile(Vector2i(44,25)):return
				if not capture().Objects.any(func(x):return x.TypeId==1400):break
			if capture().Objects.any(func(x):return x.TypeId==1400):return stop("staff room removed")
			if not await use(label_button(["Select","Sélection"]),"select"):return
			shot("no_staff_room")
		if not await hire_at("Entertainer",Vector2i(47,27)):return
		await frames(20)
		var performers:Array=capture().Staff.filter(func(p):return p.Role=="Entertainer")
		if performers.size()!=1 or performers[0].Experience<3:return stop("experienced entertainer placed")
		print("FIVE_HIRE ",loader.ParkTurn," xp=",performers[0].Experience," minimum=",low(capture()))
		shot("hire")
		if not await until(func():return m.ChallengeStage(5)==1,2400,"staff offer"):return
	if stage=="lose" or stage=="wait":
		for i in 240:
			d=capture()
			if low(d)<30:break
			if i%10==0:print("FIVE_WATCH ",d.Turn," minimum=",low(d))
			await frames(42)
		if low(capture())>=30:return stop("one employee below 30")
	if m.ChallengeStage(5)!=1:return stop("staff challenge available")
	var proposal:=staff_record(capture())
	if proposal.type!=25 or proposal.state!=1:return stop("staff offer state")
	print("FIVE_OFFER ",loader.ParkTurn," ",proposal," minimum=",low(capture()))
	if not await take_offer(m,5,"staff"):return
	if m.ChallengeStage(5)!=2:return stop("10 days to prepare")
	var running:=false
	var minimum:=100
	for i in 3400:
		var cash:int=loader.ParkBalance
		await frames(1)
		var position:int=m.ChallengeStage(5)
		if position==2:continue
		if position==3:
			running=true
			var score:int=m.ChallengeValue(5)
			minimum=mini(minimum,score)
			if i%120==0:
				d=capture()
				print("FIVE_RUNNING ",d.Turn," score=",score," minimum=",low(d))
				if absi(score-low(d))>1:return stop("staff minimum from scene")
			continue
		var ending:=capture()
		var result:=staff_record(ending)
		var win:=stage in ["win","retry"]
		print("FIVE_RESULT ",loader.ParkTurn," ",result," minimum=",minimum," cash_frame=",int(loader.ParkBalance)-cash," tickets=",m.GoldenTickets)
		if not running or position!=(4 if win else 1) or result.result!=int(win):return stop("staff challenge result")
		if result.losses!=proposal.losses+int(not win) or m.GoldenTickets!=tickets+(2 if win else 0):return stop("exact award or loss")
		if win and minimum<30:return stop("all staff at 30 or more")
		if not win and result.value>=30:return stop("one unhappy employee")
		shot("staff_win" if win else "staff_loss")
		if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss result"):return
		if not await save_checkpoint("W" if win else "L"):return
		print("FIVE_",stage.to_upper(),"_OK ",loader.ParkTurn," tickets=",m.GoldenTickets)
		quit(1 if failed else 0)
		return
	return stop("staff deadline")

func buy_staff_room() -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "catalogue"): return false
	await frames(8)
	var tabs := root.find_children("Facilities", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Facilities")
	if tabs.is_empty() or not await use(tabs[0], "facilities"): return stop("facilities tab")
	await frames(6)
	var trees := root.find_children("*", "Tree", true, false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("facilities catalogue")
	var tree: Tree = trees[0]
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		print("REST_CATALOGUE ",title)
		if "staff" in title and "room" in title:
			selected = row
			break
	if not selected or not await choose_row(tree, selected): return stop("staff room listed")
	var buy := root.find_children("*", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], "place staff room"): return stop("staff room purchase")
	if not await tile(Vector2i(44,25)): return false
	await frames(10)
	return true

