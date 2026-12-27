# Arrive from the Jungle/Halloween profile by ordinary island selection.
# Stage fantasy saves the paid park as G. Magic resumes G. Marathon continues the latest Fantasy save until key five.
extends "res://tools/test_world_crowd.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["fantasy","magic","marathon","space"]:
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if loader.WorldKeys<3: return stop("three keys earned in the first two parks")
	if args[0]=="space":
		if not await verify_space(): return
		print("WORLD_VOLUME_SPACE_OK ",JSON.stringify(book()))
	elif args[0]=="fantasy":
		var earlier=book()
		prior_book=earlier
		if earlier.Fantasy!=0: return stop("first Fantasy campaign")
		if not await enter_park("fantasy"): return
		if earlier!=book() or loader.WorldAdmissions!=0: return stop("no debit for visiting Fantasy")
		if not await fantasy_profit(): return
		if not await checkpoint_volume("fantasy","G"): return
	elif args[0]=="magic":
		if not await resume_world("fantasy","G"): return
		if not await develop_magic(): return
		if not await continue_volume("magic","M",5500,20): return
	else:
		if not await marathon(): return
	quit(0)

func open_researched(entry:Array) -> bool:
	var target:int=entry[0]
	if not park_visitors.ResearchDone(target):
		if not await use(control("giz_attract"),"attractions"): return false
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"): return false
		for i in 16:
			var r = JSON.parse_string(loader.CapturePark()).VisitorState.Research.World
			if r.Selected[0]<0: return stop("unavailable project "+str(target))
			if r.Pending[int(r.Selected[0])].ObjectId==target: break
			if not await use(control("WorldNext0"),"next ride project"): return false
		if not await use(control("ResearchDone"),"research done"): return false
		if not await until(func():return park_visitors.ResearchDone(target),9800,"finished "+str(target)): return false
	wanted_title=entry[3]
	if not await add_ride(target,entry[1],entry[2]): return false
	wanted_title=""
	survey()
	return true

func fantasy_profit() -> bool:
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"path"): return false
	for point in [Vector2i(47,21),Vector2i(47,ROAD),Vector2i(47,ROAD),Vector2i(36,ROAD),Vector2i(47,ROAD),Vector2i(59,ROAD)]:
		if not await world_tile(point): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	if not await concentrate(): return false
	for x in [46,51]:
		if not await staff_at("Researcher",Vector2i(x,ROAD)): return false
	for entry in [[4107,1000,37,"Caterpillar Capers"],[4109,1500,43,"Flower Power"]]:
		wanted_title=entry[3]
		if not await add_ride(entry[0],entry[1],entry[2]): return false
		wanted_title=""
	if not await set_ride_prices(): return false
	if not await open_gate(20): return false
	if not await staff_at("Mechanic",Vector2i(42,ROAD)): return false
	if not await staff_at("Researcher",Vector2i(54,ROAD),true): return false
	if not await open_researched([4102,1250,49,"Bugs TV"]): return false
	if not await open_researched([4104,500,55,"Jelly Bounce"]): return false
	if not await set_ride_prices(): return false
	if not await staff_at("Mechanic",Vector2i(53,ROAD),true): return false
	var last := -1
	while loader.ParkTurn<8200:
		await frames(1)
		if last==loader.ParkTurn: continue
		last=loader.ParkTurn
		if last%500==0: survey()
		if (loader.WorldLocalTickets&16)==0: continue
		var state=JSON.parse_string(loader.CapturePark())
		survey()
		if state.Account.ProfitThisYear<=20000 or state.VisitorState.Sales<=0:
			return stop("paid annual profit above 20000")
		shot("04_fantasy_profit")
		return true
	survey()
	return stop("Fantasy profit before year end")

func develop_magic() -> bool:
	# Keep the four profitable rides at 100. New rides retain their normal fare.
	if not await use(label_button(["Path","Chemin"]),"path"): return false
	for x in [36,30,59,65]:
		if not await world_tile(Vector2i(x,ROAD)): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	if not await open_researched([4103,1500,31,"Woodland Racers"]): return false
	if not await open_researched([4110,1750,61,"Well Drop"]): return false
	if not await hire_team("Handyman",[35,47,59]): return false
	return await cheer_team([37,44,49,56,31,61,40,47,51,54,34,63,38,43,48,57])

# Keep both exit routes inside Fantasy's stepped southern boundary.
func world_tile(point:Vector2i) -> bool:
	if wanted_title=="Jelly Bounce" and point==Vector2i(55,30): point.y=29
	if wanted_title=="Well Drop" and point==Vector2i(61,30): point.y=29
	if wanted_title=="Woodland Racers" and point==Vector2i(31,30): point.y=28
	return await super.world_tile(point)

func verify_space() -> bool:
	var before=book()
	var label:Label=control("KeysOwned")
	if not label or loader.WorldKeys<5 or label.text!=str(loader.WorldKeys)+" x": return stop("Space threshold")
	shot("05_keys")
	if not await enter_park("space"): return false
	if book()!=before or loader.WorldKeys<5: return stop("Space without debit")
	shot("06_space")
	return true

# Each slice starts with the latest real save and finishes with a fresh one.
# Never count a mere time slice as proof of the five-key unlock.
func marathon() -> bool:
	var folder:="user://saves/OpenTP/fantasy/"
	var latest:=""
	var last_turn:=-1
	var occupied:={}
	for file in DirAccess.get_files_at(folder):
		if not file.ends_with(".otpsave"): continue
		var disk=JSON.parse_string(FileAccess.get_file_as_string(folder+file))
		var slot=file.get_basename().right(1)
		occupied[slot]=true
		if disk and disk.Level=="fantasy" and disk.Turn>last_turn:
			last_turn=int(disk.Turn)
			latest=slot
	if latest.is_empty() or latest=="G": return stop("start with the expanded Fantasy park")
	var next_slot:=""
	for letter in "ABCDEFGHIJKLNOPQRSTUVWXYZ":
		if not occupied.has(letter):
			next_slot=letter
			break
	if next_slot.is_empty(): return stop("free campaign slot")
	if not await resume_world("fantasy",latest): return false
	return await continue_volume("marathon",next_slot,13000,0)

func continue_volume(stage:String,suffix:String,duration:int,stop_flags:int) -> bool:
	var limit:int=loader.ParkTurn+duration
	var last:=-1
	var initial:int=loader.WorldAdmissions
	var before:int=loader.WorldTickets
	while loader.WorldKeys<5 and loader.ParkTurn<limit and Time.get_ticks_msec()<465000:
		if stop_flags!=0 and (loader.WorldLocalTickets&stop_flags)==stop_flags: break
		await frames(1)
		if last==loader.ParkTurn: continue
		last=loader.ParkTurn
		if before!=loader.WorldTickets:
			if loader.WorldTickets<before or last%100!=0: return stop("hundred-turn review")
			before=loader.WorldTickets
			survey()
		elif last%500==0: survey()
	survey()
	if stage=="marathon" and loader.WorldAdmissions<=initial and loader.WorldKeys<5:
		return stop("progress in gate admissions")
	var balance=book()
	if not await save_checkpoint(suffix): return false
	if not await return_to_islands(): return false
	if book()!=balance: return stop("no ticket change on returning to lobby")
	if loader.WorldKeys>=5:
		if not await verify_space(): return false
		print("WORLD_SPACE_UNLOCKED ",JSON.stringify(balance))
	print("WORLD_VOLUME_",stage.to_upper(),"_OK ",JSON.stringify(balance)," save ",suffix)
	return true
