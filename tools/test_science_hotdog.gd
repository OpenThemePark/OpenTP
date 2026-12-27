# F02. Inc, Science. Disposable copy of the real mission 10 checkpoint P.
# Input events only. No LoadPark, challenge setter or artificial day changes.
extends "res://tools/test_inc_catalog_cycle.gd"

const KIOSK := 1207
const TARGET := 30
const BASE_WALLET := [5,7400,4]
const WON_WALLET := [6,7400,4]
const SOURCE := "53c9ed89bcc491a8aac7e8c465fa421daea11addc206f2fce2eaa1c2be784795"

func hotdog_board(park: Dictionary) -> Dictionary:
	var record := {"result":-1, "losses":0, "state":0}
	for entry in park.Campaign:
		if entry.Section=="offers-science" and entry.Key.begins_with("2."):
			record[entry.Key.trim_prefix("2.")]=int(entry.Value)
		if entry.Section=="challenges" and entry.Key=="2":
			record.result=int(entry.Value)
	return record

func hotdog_wallet(m) -> Array:
	return [m.GoldenTickets,m.SharesOwned,m.PromotionLevel]

func kiosks(park: Dictionary) -> Array:
	return park.VisitorState.Rides.filter(func(r): return int(r.TypeId)==KIOSK)

func develop_kiosk() -> bool:
	var visitors=loader.get_node("visitors")
	var before=snapshot().VisitorState.Research
	if visitors.ResearchDone(KIOSK) or before.Teams[0]!=null: return stop("free lab before 1207")
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"): return false
	if not await use(control("ResearchStart"),"start research"): return false
	var projects:Tree=control("ResearchProjects")
	if not projects: return stop("research list")
	var selected:TreeItem
	for row in projects.get_root().get_children():
		if row.get_metadata(1)==KIOSK and row.get_metadata(2)==0: selected=row
	if not selected: return stop("research project 1207 in lab")
	print("F02_KIOSK_PROJECT ",loader.ParkTurn," ",selected.get_text(0)," ",selected.get_text(4))
	await scroll_to_challenge(projects,selected)
	if not await choose_row(projects,selected): return false
	if not await use(control("ResearchConfirm"),"confirm kiosk"): return false
	if not await use(control("ResearchDone"),"leave lab"): return false
	if not await until(func():return visitors.ResearchDone(KIOSK),9000,"research 1207"): return false
	var after=snapshot().VisitorState.Research
	var cost:float=(after.Paid+after.Owed)-(before.Paid+before.Owed)
	print("F02_KIOSK_RESEARCH ",loader.ParkTurn," ",after.Done," paid=",cost)
	if after.Done.filter(func(id):return int(id)==KIOSK).size()!=1 or absf(cost-100.0)>0.01: return stop("one completed 100 research")
	return await save_checkpoint("A")

func build_kiosk(m) -> bool:
	# hotdog.sam ** / *2. Marker faces the road in the same direction as drinks.
	var entry:={"id":KIOSK,"archive":"hotdog","tab":"Shops","title":"Giant Hot dog Kiosk",
		"cost":650,"body":[[0,0],[1,0],[0,1],[1,1]],"links":[[-1,1]],"group":"service"}
	var initial:=snapshot()
	if m.ChallengeStage(2)!=0 or not kiosks(initial).is_empty(): return stop("no offer before construction")
	if not await open_catalogue(entry): return false
	if current.get("result","")=="not_observed": return stop("kiosk absent after research")
	var placed:=false
	for point in candidates(entry):
		var amount:=await paid_click(screen_point(point))
		var now:=snapshot()
		if now.Objects.size()==initial.Objects.size():
			if amount!=0: return stop("rejected site debited")
			continue
		if amount!=-650 or now.Objects.size()!=initial.Objects.size()+1: return stop("single kiosk cost")
		if not check_paths(initial,now,"placement"): return stop("kiosk overwrote paths")
		print("F02_KIOSK_PLACE ",loader.ParkTurn," ",point," debit=",-amount)
		placed=true
		break
	if not placed: return stop("accessible two by two kiosk")
	await frames(22)
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	var counters:=kiosks(snapshot())
	# Snapshot.Price stores an override. A new counter uses its SAM default.
	print("F02_KIOSK_OPEN ",JSON.stringify(counters).left(420))
	if counters.size()!=1 or counters[0].Status!=0 or (counters[0].Ride.Price!=null and counters[0].Ride.Price!=40):return stop("open 1207 with default price")
	shot("kiosk")
	# 005c36d0 and 005c8140. Ten calendar days after the first kiosk, subject to board cooldown.
	if not await until(func():return m.ChallengeStage(2)==1,2400,"hot dog offer"): return false
	var offer:=hotdog_board(snapshot())
	print("F02_KIOSK_OFFER ",loader.ParkTurn," ",JSON.stringify(offer))
	if offer.state!=1 or offer.type!=2 or offer.result!=-1 or offer.losses!=0: return stop("first offer 2")
	return await save_checkpoint("H")

func toggle_kiosk(close:bool) -> bool:
	var park:=snapshot()
	var sites:Array=park.Objects.filter(func(o):return int(o.TypeId)==KIOSK)
	if sites.size()!=1 or kiosks(park).size()!=1: return stop("unique kiosk")
	var anchor=sites[0].TopLeft
	var map:=Vector2i(int(anchor.X),int(anchor.Y))-Vector2i(loader.ParkShadeOrigin)
	if not await tile(Vector2i(map.y,map.x)): return false
	await frames(10)
	var panel=control("Ride")
	if not panel: return stop("counter window")
	if not await use(panel.find_child("Open",true,false),"change kiosk status"): return false
	if not await use(panel.find_child("Done",true,false),"done"): return false
	return kiosks(snapshot())[0].Status==(1 if close else 0) or stop("kiosk changed status")

func attempt_kiosk(m,win:bool) -> bool:
	var prior:=hotdog_board(snapshot())
	if prior.state!=1 or m.ChallengeStage(2)!=1 or hotdog_wallet(m)!=BASE_WALLET: return stop("offer and wallet")
	if not await take_offer(m,2,"hot dog"): return false
	var initial:=hotdog_board(snapshot())
	if int(initial.get("baseline",-1))<0 or initial.state not in [2,3]: return stop("recorded sales baseline")
	print("F02_KIOSK_START ",loader.ParkTurn," ",JSON.stringify(initial)," win=",win)
	var running:bool=initial.state==3
	var balance:int=loader.ParkBalance
	for step in 7200:
		balance=loader.ParkBalance
		await frames(1)
		var stage:int=m.ChallengeStage(2)
		if stage==3: running=true
		if step%360==0: print("F02_KIOSK_STEP ",loader.ParkTurn," ",stage," ",m.ChallengeValue(2))
		if stage in [2,3]: continue
		var ending:=snapshot()
		var result:=hotdog_board(ending)
		var counter=kiosks(ending)[0].Ride
		var sales:=int(counter.Customers)-int(initial.baseline)
		if int(counter.Takings)!=40*int(counter.Customers):return stop("actual sale price 40")
		print("F02_KIOSK_RESULT ",loader.ParkTurn," ",JSON.stringify(result)," customers=",counter.Customers,
			" takings=",counter.Takings," cash_frame=",int(loader.ParkBalance)-balance," wallet=",hotdog_wallet(m))
		if not running or stage!=(4 if win else 1) or result.state!=stage or result.result!=int(win):
			return stop("challenge result 2")
		if result.losses!=prior.losses+(0 if win else 1): return stop("loss counted once")
		# The final observation can include more paid customers later in the same frame.
		if sales<int(result.value) or (int(result.value)>=TARGET)!=win: return stop("30 sales from acceptance")
		if not win and result.value!=0: return stop("no sale while closed")
		if hotdog_wallet(m)!=(WON_WALLET if win else BASE_WALLET): return stop("ticket, shares and promotion")
		shot("hotdog_win" if win else "hotdog_loss")
		if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss result"): return false
		return true
	return stop("calendar deadline 2")

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=3 or args[0] not in ["win","lose","cold"] or args[1] not in ["P","A","H","L","W"]:
		return stop("action and checkpoint")
	player="Astra"
	mode="resume"
	level_id="science"
	road=27
	out=args[2]
	var file:="user://saves/Astra/science/Science.otpsave"
	var disk:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(file))
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func():return loader.CurrentLevel=="science",600,"Science"): return
	var park:=snapshot()
	if park.Turn!=disk.Turn or park.Account.Balance!=disk.Account.Balance or park.Objects.size()!=disk.Objects.size():
		return stop("checkpoint turn, balance and objects")
	if hotdog_board(park)!=hotdog_board(disk) or kiosks(park).size()!=kiosks(disk).size():
		return stop("challenge and counter restored")
	if not kiosks(disk).is_empty() and kiosks(park)[0].Ride.Customers!=kiosks(disk)[0].Ride.Customers:
		return stop("customers restored")
	var m=root.find_child("ParkMissions",true,false)
	if not await until(func():return m.Number==10 and m.Here,150,"Science mission 10"): return
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	print("F02_KIOSK_RESUME ",args[1]," ",disk.Turn," ",hotdog_wallet(m)," ",JSON.stringify(hotdog_board(disk)))
	if args[0]=="cold":
		var saved:=hotdog_board(disk)
		if args[1]!="W" or saved.result!=1 or saved.state!=4 or saved.value<TARGET: return stop("saved win")
		await frames(240)
		if hotdog_wallet(m)!=WON_WALLET or m.ChallengeStage(2)!=4 or hotdog_board(snapshot())!=saved:
			return stop("unique reward after cold load")
		print("F02_KIOSK_COLD_OK ",loader.ParkTurn," ",hotdog_wallet(m)," losses=",saved.losses)
		quit(1 if failed else 0)
		return
	if hotdog_wallet(m)!=BASE_WALLET or m.ChallengeStage(13)!=4 or m.ChallengeStage(14)!=4: return stop("campaign history")
	if args[1]=="P":
		if FileAccess.get_sha256(file)!=SOURCE or disk.Turn!=18575 or disk.VisitorState.Visitors.People.size()!=212:
			return stop("authentic Science P")
		if not await develop_kiosk(): return
	if not loader.get_node("visitors").ResearchDone(KIOSK): return stop("researched kiosk")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,6)
	if args[1] in ["P","A"] and not await build_kiosk(m): return
	if args[0]=="lose":
		if not await toggle_kiosk(true): return
		if not await attempt_kiosk(m,false): return
		if not await save_checkpoint("L"): return
		print("F02_KIOSK_LOST_OK ",loader.ParkTurn," ",hotdog_wallet(m))
	else:
		if args[1]=="L":
			if hotdog_board(disk).losses!=1 or hotdog_board(disk).result!=0: return stop("lost once")
			if not await toggle_kiosk(false): return
		if not await attempt_kiosk(m,true): return
		if not await save_checkpoint("W"): return
		print("F02_KIOSK_WON_OK ",loader.ParkTurn," ",hotdog_wallet(m))
	quit(1 if failed else 0)
