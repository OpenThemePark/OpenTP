# F02. Inc, Science. Disposable copy of the real mission 10 checkpoint P.
# Input events only. No LoadPark, challenge setter or artificial day changes.
extends "res://tools/test_inc_catalog_cycle.gd"

const SHOW_ID := 1305
const TARGET := 40
const BASE_WALLET := [5,7400,4]
const WON_WALLET := [8,7400,4]
const SOURCE := "53c9ed89bcc491a8aac7e8c465fa421daea11addc206f2fce2eaa1c2be784795"

func show_board(park: Dictionary) -> Dictionary:
	var record := {"result":-1, "losses":0, "state":0}
	for entry in park.Campaign:
		if entry.Section=="offers-science" and entry.Key.begins_with("4."):
			record[entry.Key.trim_prefix("4.")]=int(entry.Value)
		if entry.Section=="challenges" and entry.Key=="4":
			record.result=int(entry.Value)
	return record

func show_wallet(m) -> Array:
	return [m.GoldenTickets,m.SharesOwned,m.PromotionLevel]

func shows(park: Dictionary) -> Array:
	return park.VisitorState.Rides.filter(func(r): return int(r.TypeId)==SHOW_ID)

func develop_show(project:int) -> bool:
	var visitors=loader.get_node("visitors")
	var before=snapshot().VisitorState.Research
	if visitors.ResearchDone(project) or before.Teams[0]!=null: return stop("free lab before sideshow")
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"): return false
	if not await use(control("ResearchStart"),"start research"): return false
	var projects:Tree=control("ResearchProjects")
	if not projects: return stop("research list")
	var selected:TreeItem
	for row in projects.get_root().get_children():
		if row.get_metadata(1)==project and row.get_metadata(2)==0: selected=row
	if not selected: return stop("research project sideshow in lab")
	print("F02_SHOW_PROJECT ",loader.ParkTurn," ",selected.get_text(0)," ",selected.get_text(4))
	await scroll_to_challenge(projects,selected)
	if not await choose_row(projects,selected): return false
	if not await use(control("ResearchConfirm"),"confirm sideshow"): return false
	if not await use(control("ResearchDone"),"leave lab"): return false
	if not await until(func():return visitors.ResearchDone(project),9000,"research sideshow"): return false
	var after=snapshot().VisitorState.Research
	var cost:float=(after.Paid+after.Owed)-(before.Paid+before.Owed)
	print("F02_SHOW_RESEARCH ",loader.ParkTurn," ",after.Done," paid=",cost)
	if after.Done.filter(func(id):return int(id)==project).size()!=1 or absf(cost-150.0)>0.01: return stop("one completed 150 research")
	return true

func build_show(m) -> bool:
	# lite_ss.sam, four rows of two tiles, entrance on the last row.
	var entry:={"id":SHOW_ID,"archive":"lite_ss","tab":"Showcase","title":"Light Bulb",
		"cost":700,"body":[[-1,0],[-1,1],[0,0],[0,1],[1,0],[1,1],[2,0],[2,1]],"links":[[-2,1]],"group":"service"}
	var initial:=snapshot()
	if m.ChallengeStage(4)!=0 or not shows(initial).is_empty(): return stop("no offer before construction")
	if not await open_catalogue(entry): return false
	if current.get("result","")=="not_observed": return stop("free sideshow absent")
	var placed:=false
	for point in candidates(entry):
		var amount:=await paid_click(screen_point(point))
		var now:=snapshot()
		if now.Objects.size()==initial.Objects.size():
			if amount!=0: return stop("rejected site debited")
			continue
		if amount!=-700 or now.Objects.size()!=initial.Objects.size()+1: return stop("single sideshow cost")
		if not check_paths(initial,now,"placement"): return stop("sideshow overwrote paths")
		print("F02_SHOW_PLACE ",loader.ParkTurn," ",point," debit=",-amount)
		placed=true
		break
	if not placed: return stop("accessible four by two sideshow")
	await frames(22)
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	var counters:=shows(snapshot())
	if counters.size()!=1 or counters[0].Status!=0: return stop("one connected 1305")
	shot("show")
	return true

func attempt_show(m, win:bool) -> bool:
	if not await until(func():return m.ChallengeStage(4)==1,2400,"Sideshow Inspection"): return false
	var prior:=show_board(snapshot())
	print("F02_SHOW_OFFER ",loader.ParkTurn," ",prior)
	if prior.type!=35 or prior.state!=1 or prior.losses!=0: return stop("first offer 4")
	if not await take_offer(m,4,"sideshow"): return false
	if m.ChallengeStage(4)!=2: return stop("preparation")
	var running:=false
	var minimum:=101
	for step in 7200:
		var cash:int=loader.ParkBalance
		await frames(1)
		var stage:int=m.ChallengeStage(4)
		var value:int=m.ChallengeValue(4)
		if step%360==0: print("F02_SHOW_STEP ",loader.ParkTurn," ",stage," ",value)
		if stage==2: continue
		if stage==3:
			running=true
			minimum=mini(minimum,value)
			continue
		var ending:=snapshot()
		var result:=show_board(ending)
		print("F02_SHOW_RESULT ",loader.ParkTurn," ",result," minimum=",minimum," cash_frame=",int(loader.ParkBalance)-cash," wallet=",show_wallet(m))
		if not running or stage!=(4 if win else 1) or result.state!=stage or result.result!=int(win): return stop("challenge result 4")
		if result.losses!=int(not win): return stop("loss counted once")
		if win:
			var counter=shows(ending)[0].Ride
			if counter.Customers<=0 or counter.Ratings==null or counter.Ratings.Completed.is_empty(): return stop("real archived customers")
			print("F02_SHOW_HISTORY ",counter.Customers," ",counter.Ratings.Completed)
			if minimum<TARGET: return stop("maintained 40")
		elif result.value!=0: return stop("no eligible sideshow")
		if show_wallet(m)!=(WON_WALLET if win else BASE_WALLET): return stop("ticket, shares and promotion")
		shot("show_win" if win else "show_loss")
		if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss result"): return false
		return true
	return stop("calendar deadline 4")

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=3 or args[0] not in ["win","lose","cold"] or args[1] not in ["P","W"]:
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
	if (args[1]=="W" and show_board(park)!=show_board(disk)) or shows(park).size()!=shows(disk).size():
		return stop("challenge and counter restored")
	if not shows(disk).is_empty() and (shows(park)[0].Ride.Customers!=shows(disk)[0].Ride.Customers or shows(park)[0].Ride.Ratings!=shows(disk)[0].Ride.Ratings):
		return stop("customers restored")
	var m=root.find_child("ParkMissions",true,false)
	if not await until(func():return m.Number==10 and m.Here,150,"Science mission 10"): return
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return
	print("F02_SHOW_RESUME ",args[1]," ",disk.Turn," ",show_wallet(m)," ",JSON.stringify(show_board(disk)))
	if args[0]=="cold":
		var saved:=show_board(disk)
		if args[1]!="W" or saved.result!=1 or saved.state!=4 or saved.value<TARGET: return stop("saved win")
		await frames(240)
		if show_wallet(m)!=WON_WALLET or m.ChallengeStage(4)!=4 or show_board(snapshot())!=saved:
			return stop("unique reward after cold load")
		print("F02_SHOW_COLD_OK ",loader.ParkTurn," ",show_wallet(m)," losses=",saved.losses)
		quit(1 if failed else 0)
		return
	if show_wallet(m)!=BASE_WALLET or m.ChallengeStage(13)!=4 or m.ChallengeStage(14)!=4: return stop("campaign history")
	if args[1]=="P":
		if FileAccess.get_sha256(file)!=SOURCE or disk.Turn!=18575 or disk.VisitorState.Visitors.People.size()!=212:
			return stop("authentic Science P")
	var win:=args[0]=="win"
	if win:
		for i in 4: await key(KEY_DOWN)
		await pan(KEY_Z,6)
		if not await build_show(m): return
	if not await develop_show(1303): return
	if m.ChallengeStage(4)!=0: return stop("one research must not unlock offer")
	if not await develop_show(1307): return
	if not await attempt_show(m,win): return
	if not await save_checkpoint("W" if win else "L"): return
	print("F02_SHOW_WON_OK " if win else "F02_SHOW_LOST_OK ",loader.ParkTurn," ",show_wallet(m))
	quit(1 if failed else 0)
