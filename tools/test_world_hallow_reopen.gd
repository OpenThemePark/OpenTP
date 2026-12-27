# World, Halloween. Start at the real post-Spider Q. Every change uses a
# normal control. The original Q, other islands and wallet flags are checked.
extends "res://tools/test_world_hallow_recent.gd"

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","play","continue","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var stage:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	var cold:=stage=="cold"
	var slot:="R" if cold else ("T" if stage=="continue" else "Q")
	if int(original.Hallow)!=(55 if cold else 23) or (int(original.Global)&8)==0 or loader.WorldKeys<5:
		return stop("shared wallet before Halloween "+slot)
	if not await resume_world("hallow",slot):return
	var disk=JSON.parse_string(FileAccess.get_file_as_string(HALLOW_DIR+"New save"+slot+".otpsave"))
	with_spider=true
	if book()!=original or not verify_west(disk):return stop("profile and all twelve rides in "+slot)
	var live:=read_jungle()
	if live.Objects!=disk.Objects or live.Paths!=disk.Paths or live.VisitorState.WorldAdmissions<disk.VisitorState.WorldAdmissions:
		return stop("preserve layout and admissions at restart")
	pre_award=original.duplicate(true)
	print("HALLOW_RESTART ",slot," ",JSON.stringify(original)," cash=",loader.ParkBalance," turn=",loader.ParkTurn)
	if slot=="Q":
		if disk.Turn!=17342 or disk.VisitorState.WorldAdmissions!=480:return stop("Halloween Q after western branch")
		if not await move_ghost(live):return
		if not await longer_rides():return
		# Three mechanics already work in Q. Vacancies are subject to the hiring pool.
		for point in [Vector2i(43,24),Vector2i(57,24)]:
			if not await staff_at("Mechanic",point,true):return
		var ready:=read_jungle()
		print("HALLOW_ROSTER ",ready.Staff.filter(func(s):return s.Role=="Mechanic").size()," mechanics at ",ready.Turn)
		for o in disk.Objects:
			if o.TypeId!=2117 and not ready.Objects.has(o):return stop("retain every other ride and queue "+str(o.TypeId))
		for p in disk.Paths:
			if not ready.Paths.has(p):return stop("retain earlier path "+str(p))
		if book()!=original:return stop("no ticket change during rebuilding")
		if not verify_west(ready) or not check_ship(ready,false) or not verify_duration(ready):return
		shot("12_resumed")
		if not await save_checkpoint("T"):return
		if stage=="build":
			print("HALLOW_REOPEN_BUILD_OK ",loader.ParkTurn," ",JSON.stringify(book()))
			quit(1 if failed else 0)
			return
	else:
		if not check_ship(disk,cold) or not verify_duration(disk) or not verify_duration(live):return
		if cold:
			if recent_window(disk.VisitorState)<=350:return stop("recorded winning window in R")
			if not await no_duplicate(original):return
			print("HALLOW_REOPEN_COLD_OK ",loader.ParkTurn," ",JSON.stringify(book()))
			quit(1 if failed else 0)
			return
	if not await wait_hallow():return
	var earned:Dictionary=book()
	var winner:=read_jungle()
	if not check_ship(winner,true) or not verify_duration(winner):return
	if not await save_checkpoint("R"):return
	if not await no_duplicate(earned):return
	print("HALLOW_REOPEN_OK ",JSON.stringify(earned)," peak=",high_water," review=",high_turn)
	quit(1 if failed else 0)

func move_ghost(start:Dictionary)->bool:
	var ghost=start.Objects.filter(func(o):return o.TypeId==2117)
	var active=start.VisitorState.Rides.filter(func(r):return r.TypeId==2117)
	if ghost.size()!=1 or ghost[0].TopLeft.X!=33 or ghost[0].TopLeft.Y!=6 or ghost[0].Exit!=null:
		return stop("western Ghost Ship with no surviving stub")
	if active.size()!=1 or active[0].Status!=1 or active[0].Ride.Customers!=0 or not active[0].Ride.Queue.is_empty():
		return stop("closed Ghost Ship with no exit sales")
	var old_id:int=active[0].Ride.Id
	var stuck=start.VisitorState.Visitors.People.filter(func(p):return p.RideId==old_id and p.State==20)
	print("HALLOW_ABOARD ",old_id," at ",start.Turn," ",stuck.map(func(p):return int(p.Id)))
	if stuck.size()!=10:return stop("ten Ghost Ship passengers in Q")
	# The original stub would be at (8,33), on the two-cell fence.
	if not await use(label_button(["Demolish","Démolir"]),"remove closed Ghost Ship"):return false
	for i in 2:
		if not await world_tile(Vector2i(8,30)):return false
	await frames(14)
	var cleared:=read_jungle()
	if cleared.Objects.size()!=11 or cleared.VisitorState.Rides.size()!=11 or cleared.Objects.any(func(o):return o.TypeId==2117):
		return stop("only the ship removed")
	var people=cleared.VisitorState.Visitors.People
	if people.any(func(p):return p.RideId==old_id):return stop("removed ride still targeted")
	for before in stuck:
		var after=people.filter(func(p):return p.Id==before.Id)
		if after.size()!=1 or after[0].Cash!=before.Cash or after[0].Spent!=before.Spent:
			return stop("released passenger without a sale "+str(before.Id))
	print("HALLOW_RELEASED ",stuck.size()," at ",cleared.Turn," cash=",cleared.Account.Balance)
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	wanted_title="Ghost Ship"
	if not await offer(2750,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Ghost Ship"):return stop("purchase 2117")
	if not await world_tile(Vector2i(8,29)):return false
	await frames(8)
	var placed=read_jungle().Objects.filter(func(o):return o.TypeId==2117)
	print("HALLOW_MOVED ",placed," tool ",cursor.get("_tool"))
	if placed.size()!=1 or placed[0].TopLeft.X!=32 or placed[0].TopLeft.Y!=6:return stop("ship shifted by one tile")
	for point in [Vector2i(8,25),Vector2i(8,24)]:
		if cursor.get("_tool")==5 and not await world_tile(point):return false
	if cursor.get("_tool")!=6:return stop("queue connected and ship exit active")
	var stub:Vector2i=cursor.ExitPathEnd()-loader.ParkShadeOrigin
	print("HALLOW_STUB ",stub)
	if stub!=Vector2i(32,8):return stop("exit stub before the fence")
	for point in [Vector2i(11,32),Vector2i(11,24)]:
		if cursor.get("_tool")==6 and not await world_tile(point):return false
	await frames(12)
	shot("11_ship")
	if cursor.get("_tool")!=0:return stop("ship return joins the street")
	return check_ship(read_jungle(),false)

func check_ship(data:Dictionary,paid:bool)->bool:
	var sites=data.Objects.filter(func(o):return o.TypeId==2117)
	var live=data.VisitorState.Rides.filter(func(r):return r.TypeId==2117)
	if sites.size()!=1 or live.size()!=1:return stop("one new Ghost Ship and controller")
	var site=sites[0]
	var r=live[0]
	print("HALLOW_SHIP ",data.Turn," ",site," status=",r.Status," customers=",r.Ride.Customers," receipts=",r.Ride.Takings)
	if site.QueueOpen or site.Queue.size()!=3 or not site.Exit or site.Exit.X!=35 or site.Exit.Y!=8 or int(r.Status) not in [0,2]:
		return stop("functioning ship with real exit")
	for x in range(8,12):
		if not data.Paths.any(func(p):return p.Y==x and p.X==36):return stop("ship exit row "+str(x))
	for y in range(24,33):
		if not data.Paths.any(func(p):return p.Y==11 and p.X==y+4):return stop("ship return "+str(y))
	if paid and (r.Ride.Customers<=0 or r.Ride.Takings<=0):return stop("ship has completed a paid trip")
	return true

# NativeVisitors.Rides.Admit checks the queue against the truncated
# QueueWaitTimeConstant * capacity / duration. At 10 this caps the three
# busiest queues (2103/2111/2116) at 5/8/6 people, below their 16/12/12 slots.
func longer_rides()->bool:
	if not await world_tile(Vector2i(49,30)):return false
	await frames(12)
	var ordinary:=0
	for i in 12:
		var dialog=control("Ride")
		if not dialog:return stop("ride settings "+str(i))
		var price:HSlider=dialog.find_child("Price",true,false)
		var duration:HSlider=dialog.find_child("Duration",true,false)
		if not price or not duration:return stop("ride fare and duration")
		if price.value<100:
			var fare:=price.get_global_rect()
			await click(Vector2(fare.end.x-2,fare.get_center().y))
		if duration.max_value==10:
			ordinary+=1
			var rect:=duration.get_global_rect()
			await click(Vector2(rect.end.x-2,rect.get_center().y))
			if duration.value!=10:return stop("longer trip "+str(i))
		print("HALLOW_SETTING ",i," price=",price.value," duration=",duration.value)
		if i<11 and not await use(dialog.find_child("next",true,false),"next ride"):return false
	if not await use(control("Done"),"done"):return false
	return ordinary==10 or stop("ten adjustable short rides")

func verify_duration(data:Dictionary)->bool:
	for r in data.VisitorState.Rides:
		# The ten ordinary scripts share the first four machine variables.
		if int(r.TypeId) in [2110,2140]:continue
		if r.Script.Machine.Variables[3]!=10:return stop("ride duration after settings "+str(r.TypeId))
	return true
