# Space F contains an old Hover Bot queue, no child snapshot, and a guest
# admitted before the fare changed. V is saved with both VMs and a paying rider.
extends "res://tools/test_world_space_route.gd"

func hover(data:Dictionary) -> Dictionary:
	var rides:Array=data.VisitorState.Rides.filter(func(r):return r.TypeId==3101)
	return rides[0] if rides.size()==1 else {}

func paid(data:Dictionary) -> Dictionary:
	var h:=hover(data)
	if h.is_empty():return {}
	for p in data.VisitorState.Visitors.People:
		if p.RideId==h.Ride.Id and p.State==20 and p.Owed==h.Ride.Price and p.Owed>0:return p
	return {}

func disk_space(slot:String):
	return JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/space/New save"+slot+".otpsave"))

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["legacy","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var cold:=args[0]=="cold"
	var slot:="V" if cold else "F"
	var disk=disk_space(slot)
	if not disk:return stop("Space "+slot)
	var old:=hover(disk)
	if old.is_empty() or old.Ride.Price!=100:return stop("Hover Bot Havoc at 100")
	if cold:
		if not old.Script.has("Companion") or paid(disk).is_empty():return stop("paying guest and saved companion")
	else:
		if old.Script.has("Companion") or old.Script.Machine.InstructionPointer!=29 or old.Ride.Customers!=0 or old.Ride.Queue.is_empty():
			return stop("old queue awaiting child acknowledgement")
		if old.Script.Machine.Variables[0]!=97 or old.Ride.Queue[0]!=97:return stop("first guest retained")
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if not await restore_space(slot,disk):return
	var wallet_before:Dictionary=book()
	if not cold:
		var deadline:int=loader.ParkTurn+800
		while loader.ParkTurn<deadline:
			var live=state()
			if not paid(live).is_empty() and hover(live).Script.has("Companion"):
				shot("01_aboard")
				if not await save_checkpoint("V"):return
				disk=disk_space("V")
				break
			if loader.ParkTurn%32==0:trace_hover(live)
			await frames(3)
		if paid(disk).is_empty() or not hover(disk).Script.has("Companion"):return stop("legacy queue resumes with original script")
		var first:Array=disk.VisitorState.Visitors.People.filter(func(p):return p.Id==97)
		if first.size()!=1 or first[0].State!=20 or first[0].Owed!=0:return stop("original passenger aboard at original fare")
	if not await follow_hover(disk):return
	if book()!=wallet_before:return stop("wallet preserved during cycle")
	print("WORLD_HOVER_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",JSON.stringify(book()))
	quit(1 if failed else 0)

func restore_space(slot:String,disk:Dictionary)->bool:
	if not await enter_park("space"):return false
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]):await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load Space"):return false
	await frames(8)
	var tree:Tree=control("Saves")
	if not tree or not tree.get_root():return stop("Space saves")
	var selected:TreeItem
	for row in tree.get_root().get_children():
		var title:=row.get_text(0)
		if title.begins_with("New save"+slot+"  —") and "space" in title.to_lower():selected=row
	if not selected:return stop("Space slot "+slot)
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	if not await use(control("Okay"),"confirm load"):return false
	if not await until(func():return loader.CurrentLevel=="space" and loader.ParkTurn>=disk.Turn,360,"restored turn"):return false
	var live=state()
	trace_hover(live)
	if live.Turn==disk.Turn and hover(live).Script!=hover(disk).Script:return stop("identical script at restored turn")
	return true

func trace_hover(data:Dictionary):
	var h:=hover(data)
	if h.is_empty():return
	var c=h.Script.get("Companion",{})
	print("WORLD_HOVER_PROGRESS ",data.Turn," clients ",h.Ride.Customers," receipts ",h.Ride.Takings," pc ",h.Script.Machine.InstructionPointer," vars ",h.Script.Machine.Variables," door ",c.get("InstructionPointer",-1)," ",c.get("Variables",[]))

func follow_hover(disk:Dictionary)->bool:
	var rider:=paid(disk)
	var before:=hover(disk)
	var original:Array=disk.VisitorState.Visitors.People.filter(func(p):return p.Id==97)
	if rider.is_empty() or original.size()!=1:return stop("both riders saved")
	var door_program=before.Script.Companion.ProgramId
	var first_done:=false
	var paid_done:=false
	var deadline:int=loader.ParkTurn+1000
	var last:=-1
	while loader.ParkTurn<deadline:
		await frames(2)
		if last==loader.ParkTurn:continue
		last=loader.ParkTurn
		var data=state()
		var h:=hover(data)
		if h.is_empty() or not h.Script.has("Companion") or h.Script.Companion.ProgramId!=door_program:return stop("real companion remains active")
		if last%32==0:trace_hover(data)
		for guest in [original[0],rider]:
			var free:bool=guest.Id==97
			if (free and first_done) or (not free and paid_done):continue
			var people:Array=data.VisitorState.Visitors.People.filter(func(p):return p.Id==guest.Id)
			if people.size()!=1:return stop("same guest "+str(guest.Id))
			var p=people[0]
			if p.State==20 and p.RideId==before.Ride.Id:
				if p.Cash!=guest.Cash or p.Spent!=guest.Spent or p.Owed!=guest.Owed:return stop("pending fare unchanged")
				continue
			if p.Ridden[0]!=before.Ride.Id or p.Owed!=0 or p.Cash!=guest.Cash-guest.Owed or p.Spent!=guest.Spent+guest.Owed:
				return stop("one fare and real release "+str(guest.Id))
			print("WORLD_HOVER_EXIT ",last," id ",p.Id," paid ",p.Spent-guest.Spent," cash ",p.Cash," state ",p.State)
			if free:first_done=true
			else:paid_done=true
		if first_done and paid_done:
			trace_hover(data)
			if h.Ride.Customers<before.Ride.Customers+2 or h.Ride.Takings<before.Ride.Takings+rider.Owed:return stop("served guests and receipts")
			shot("02_release")
			return true
	return stop("Hover Bot cycle")
