# Inc challenge 10, type 42. A single named Arabian save in a throwaway profile.
# All park changes are UI inputs. Checkpoint A research, H offer, T active, L/W outcome.
extends "res://tools/test_inc_catalog_cycle.gd"

const KIOSK := 3207
var base_wallet:Array=[]
var lock_seen:=false

func hotdog_board(park: Dictionary) -> Dictionary:
	var record := {"result":-1, "losses":0, "state":0}
	for entry in park.Campaign:
		if entry.Section=="offers-arabian" and entry.Key.begins_with("10."):
			record[entry.Key.trim_prefix("10.")]=int(entry.Value)
		if entry.Section=="challenges" and entry.Key=="10":
			record.result=int(entry.Value)
	return record

func hotdog_wallet(m) -> Array:
	return [m.GoldenTickets,m.SharesOwned,m.PromotionLevel]

func kiosks(park: Dictionary) -> Array:
	return park.VisitorState.Rides.filter(func(r): return int(r.TypeId)==KIOSK)

func develop_kiosk() -> bool:
	var visitors=loader.get_node("visitors")
	var before=snapshot().VisitorState.Research
	if visitors.ResearchDone(KIOSK) or before.Teams[0]!=null: return stop("free lab before 3207")
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"): return false
	if not await use(control("ResearchStart"),"start research"): return false
	var projects:Tree=control("ResearchProjects")
	if not projects: return stop("research list")
	var selected:TreeItem
	for row in projects.get_root().get_children():
		if row.get_metadata(1)==KIOSK and row.get_metadata(2)==0: selected=row
	if not selected: return stop("research project 3207 in lab")
	print("F02_SCARE_PROJECT ",loader.ParkTurn," ",selected.get_text(0)," ",selected.get_text(4))
	await scroll_to_challenge(projects,selected)
	if not await choose_row(projects,selected): return false
	if not await use(control("ResearchConfirm"),"confirm kiosk"): return false
	if not await use(control("ResearchDone"),"leave lab"): return false
	if not await until(func():return visitors.ResearchDone(KIOSK),9000,"research 3207"): return false
	var after=snapshot().VisitorState.Research
	var cost:float=(after.Paid+after.Owed)-(before.Paid+before.Owed)
	print("F02_SCARE_RESEARCH ",loader.ParkTurn," ",after.Done," paid=",cost)
	if after.Done.filter(func(id):return int(id)==KIOSK).size()!=1 or absf(cost-100.0)>0.01: return stop("one completed 100 research")
	return await save_checkpoint("A")

func build_kiosk(m,more_food:=false) -> bool:
	# hotdog.sam ** / *2. Marker faces the road in the same direction as drinks.
	var entry:={"id":KIOSK,"archive":"hotdog","tab":"Shops","title":"Giant Hot dog Kiosk",
		"cost":1000,"body":[[0,0],[1,0],[0,1],[1,1]],"links":[[-1,1]],"group":"service"}
	if more_food:
		entry.merge({"id":3424,"archive":"chipshop","title":"Chips Shop","cost":950},true)
	var initial:=snapshot()
	if not more_food and (m.ChallengeStage(10)!=0 or not kiosks(initial).is_empty()): return stop("no offer before construction")
	if not await open_catalogue(entry): return false
	if current.get("result","")=="not_observed": return stop("kiosk absent after research")
	var placed:=false
	for point in candidates(entry):
		var amount:=await paid_click(screen_point(point))
		var now:=snapshot()
		if now.Objects.size()==initial.Objects.size():
			if amount!=0: return stop("rejected site debited")
			continue
		if amount!=-int(entry.cost) or now.Objects.size()!=initial.Objects.size()+1: return stop("single kiosk cost")
		if not check_paths(initial,now,"placement"): return stop("kiosk overwrote paths")
		print("F02_SCARE_PLACE ",loader.ParkTurn," ",point," debit=",-amount)
		placed=true
		break
	if not placed: return stop("accessible two by two counter")
	await frames(22)
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	if more_food:
		var chipshops:Array=snapshot().VisitorState.Rides.filter(func(r):return int(r.TypeId)==3424)
		if chipshops.size()!=1 or chipshops[0].Status!=0: return stop("Chips open")
		print("F02_SCARE_CHIPS ",loader.ParkTurn," ",JSON.stringify(chipshops[0].Path))
		return true
	var counters:=kiosks(snapshot())
	# Snapshot.Price stores an override. A new counter uses its SAM default.
	print("F02_SCARE_OPEN ",JSON.stringify(counters).left(420))
	if counters.size()!=1 or counters[0].Status!=0 or (counters[0].Ride.Price!=null and counters[0].Ride.Price!=40):return stop("open 3207 with default price")
	shot("kiosk")
	# 005c36d0 and 005c8140. Ten calendar days after the first kiosk, subject to board cooldown.
	if not await until(func():return m.ChallengeStage(10)==1,2400,"Food Poisoning Scare"): return false
	var offer:=hotdog_board(snapshot())
	print("F02_SCARE_OFFER ",loader.ParkTurn," ",JSON.stringify(offer))
	if offer.state!=1 or offer.type!=42 or offer.result!=-1 or offer.losses!=0: return stop("first offer 10")
	return await save_checkpoint("H")

func thought_log(park: Dictionary, m, tag:String):
	# A diagnostic of the snapshot only. The game tests the survey tile before counting.
	var histogram:={}
	for p in park.VisitorState.Visitors.People:
		var thought:=int(p.get("Thought",0))
		histogram[thought]=int(histogram.get(thought,0))+1
	print("F02_SCARE_THOUGHTS ",tag," ",park.Turn," board=",m.ChallengeValue(10)," raw=",JSON.stringify(histogram))

func counter_panel(m,blocked:bool) -> bool:
	var state:=snapshot()
	var sites:Array=state.Objects.filter(func(o):return int(o.TypeId)==KIOSK)
	if sites.size()!=1 or kiosks(state).size()!=1 or kiosks(state)[0].Status!=1: return stop("unique closed kiosk")
	var anchor=sites[0].TopLeft
	var cell:=Vector2i(int(anchor.X),int(anchor.Y))-Vector2i(loader.ParkShadeOrigin)
	if not await tile(Vector2i(cell.y,cell.x)): return false
	await frames(9)
	var panel=control("Ride")
	if not panel: return stop("counter window")
	var button=panel.find_child("Open",true,false)
	if not button or not button.is_visible_in_tree(): return stop("visible kiosk toggle")
	var still:bool=m.ChallengeStage(10)==3
	print("F02_SCARE_PANEL ",loader.ParkTurn," stage=",m.ChallengeStage(10)," disabled=",button.disabled," text=",button.text)
	if blocked and not still:
		# A hunger thought may already have ended the run at its first measured turn.
		return await use(panel.find_child("Done",true,false),"close after early loss")
	if button.disabled!=blocked: return stop("manual opening guard for 42")
	if blocked:
		# Press the real disabled control and verify that the counter stays shut.
		shot("scare_locked")
		await click(button.get_global_rect().get_center())
		if kiosks(snapshot())[0].Status!=1: return stop("manual reopening during food scare")
		lock_seen=true
	else:
		if not await use(button,"reopen after failure"): return false
		if kiosks(snapshot())[0].Status!=0: return stop("manual reopening after loss")
	if not await use(panel.find_child("Done",true,false),"done"): return false
	return true

func review_scare(m,slot:String,action:String) -> bool:
	var prior:=hotdog_board(snapshot())
	var continuing:bool=slot=="T"
	if not continuing:
		if prior.state!=1 or m.ChallengeStage(10)!=1: return stop("offered challenge 10")
		if slot=="L":
			if prior.result!=0 or prior.losses<1: return stop("one recorded loss")
			if not await counter_panel(m,false): return false
		if action=="chips" and not snapshot().Objects.any(func(o):return int(o.TypeId)==3424):
			if not await build_kiosk(m,true): return false
		if not await take_offer(m,10,"food poisoning"): return false
		var preparing:=snapshot()
		var start:=hotdog_board(preparing)
		if m.ChallengeStage(10)!=2 or start.state!=2 or kiosks(preparing)[0].Status!=0:
			return stop("open kiosk throughout preparation")
		print("F02_SCARE_PREP ",loader.ParkTurn," ",JSON.stringify(start))
		if not await until(func():return m.ChallengeStage(10)!=2,3000,"30 days preparation"): return false
		var active:=snapshot()
		var run_state:=hotdog_board(active)
		# 005c54e0 enters Running on the first turn with <1 day left.
		# On these profiles one turn is 15000 / 4 game seconds.
		var gap:int=(run_state.end-start.end)*86400+run_state.deadlineSecond-start.deadlineSecond
		if m.ChallengeStage(10)!=3 or run_state.state!=3 or gap<=29*86400 or gap>29*86400+3750:
			return stop("whole-day quotient at the preparation boundary")
		if kiosks(active)[0].Status!=1: return stop("close hot dogs at start")
		thought_log(active,m,"running")
		print("F02_SCARE_CLOSED ",loader.ParkTurn," ",JSON.stringify(run_state))
	elif m.ChallengeStage(10)!=3 or kiosks(snapshot())[0].Status!=1:
		return stop("active lock after resuming T")
	if not await counter_panel(m,true): return false
	if lock_seen and m.ChallengeStage(10)==3 and not continuing:
		if not await save_checkpoint("T"): return false
	var balance:int=loader.ParkBalance
	for step in 3000:
		if m.ChallengeStage(10)!=3: break
		balance=loader.ParkBalance
		await frames(1)
		if step%360==0 and m.ChallengeStage(10)==3:
			var live:=snapshot()
			if kiosks(live)[0].Status!=1: return stop("closure maintained while running")
			thought_log(live,m,"active")
	var final_park:=snapshot()
	var result:=hotdog_board(final_park)
	var won:bool=m.ChallengeStage(10)==4
	var target:=base_wallet.duplicate()
	if won: target[0]+=2
	var counter=kiosks(final_park)[0]
	print("F02_SCARE_RESULT ",loader.ParkTurn," ",JSON.stringify(result)," cash_frame=",int(loader.ParkBalance)-balance,
		" wallet=",hotdog_wallet(m)," kiosk=",counter.Status," lock=",lock_seen)
	thought_log(final_park,m,"outcome")
	if m.ChallengeStage(10)!=(4 if won else 1) or result.state!=m.ChallengeStage(10) or result.result!=int(won):
		return stop("won or offered again")
	if result.losses!=prior.losses+(0 if won else 1) or hotdog_wallet(m)!=target: return stop("single result and payout")
	if counter.Status!=(0 if won else 1): return stop("automatic reopening on deadline only")
	if not won and result.value!=1: return stop("early failure from thought 1")
	if won and not lock_seen: return stop("interlock witnessed before victory")
	shot("scare_won" if won else "scare_lost")
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss result"): return false
	if not await save_checkpoint("W" if won else "L"): return false
	if won: print("F02_SCARE_WON_OK ",loader.ParkTurn," ",target)
	else: print("F02_SCARE_LOST_OK ",loader.ParkTurn," ",target)
	return true

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=3: quit(2); return
	var action:=args[0]
	var slot:=args[1]
	player="Astra"
	mode="resume"
	level_id="arabian"
	road=26
	out=args[2]
	var file:="user://saves/Astra/arabian/Arabian.otpsave"
	var disk:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(file))
	var original:=hotdog_board(disk)
	var progress:={}
	for e in disk.Campaign:
		if e.Section=="campaign": progress[e.Key]=int(e.Value)
	base_wallet=[progress.tickets,1000+int(progress.shares),progress.promotion]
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
	if not await until(func():return loader.CurrentLevel=="arabian",600,"Arabian"): return
	var park:=snapshot()
	if park.Turn!=disk.Turn or park.Account.Balance!=disk.Account.Balance or park.Objects.size()!=disk.Objects.size():
		return stop("checkpoint turn, balance and objects")
	if hotdog_board(park)!=original or kiosks(park).size()!=kiosks(disk).size():
		return stop("challenge and counter restored")
	if not kiosks(disk).is_empty():
		var restored=kiosks(park)[0]
		var saved=kiosks(disk)[0]
		if restored.Status!=saved.Status or restored.Ride.Customers!=saved.Ride.Customers:
			return stop("kiosk status and sales restored")
	var m=root.find_child("ParkMissions",true,false)
	if not await until(func():return m.Number==progress.mission and m.Here,150,"Arabian mission"): return
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	if hotdog_wallet(m)!=base_wallet: return stop("saved progress")
	print("F02_SCARE_RESUME ",slot," ",disk.Turn," ",base_wallet," ",JSON.stringify(original))
	thought_log(park,m,"initial")
	if action=="cold":
		var won:bool=slot=="W"
		if original.result!=int(won) or original.state!=(4 if won else 1) or (not won and original.losses<1):
			return stop("saved final outcome")
		await frames(240)
		if hotdog_wallet(m)!=base_wallet or m.ChallengeStage(10)!=original.state or hotdog_board(snapshot())!=original:
			return stop("no second result on cold load")
		if kiosks(snapshot())[0].Status!=(0 if won else 1): return stop("final kiosk state after cold load")
		print("F02_SCARE_COLD_OK ",loader.ParkTurn," ",base_wallet," losses=",original.losses)
		quit(1 if failed else 0)
		return
	if slot in ["large","small","busy"]:
		if not disk.GateOpenRequested or original.state!=0 or not kiosks(park).is_empty(): return stop("original park")
		if not await develop_kiosk(): return
	if not loader.get_node("visitors").ResearchDone(KIOSK): return stop("researched kiosk")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,6)
	if slot in ["large","small","busy","A"] and not await build_kiosk(m): return
	if not await review_scare(m,slot,action): return
	quit(1 if failed else 0)
