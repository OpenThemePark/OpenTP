# Water after the Scorpions sponsorship. Use the travel files from the same run.
extends "res://tools/test_water_whale.gd"

func play_expanded(m,park):
	var dir:="user://saves/Astra/water"
	var expected=JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(DirAccess.get_files_at(dir)[0])))
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if park[field]!=expected[field]:return stop("T0 Water "+field)
	await frames(120)
	if m.Number!=17 or m.Here or m.ChallengeStage(30)!=4 or m.SharesOwned not in [11500,11900]:return stop("Water sponsorship")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not skilled(park):
		if park.Staff.filter(func(a):return a.Role=="Mechanic").size()<3:
			if not await hire_at("Mechanic",Vector2i(44,26)):return
			await frames(30)
		if not await train_crew():return
		if not await until(func():return skilled(JSON.parse_string(loader.CapturePark())),6000,"crew"):return
		if not await save_checkpoint("A"):return
		print("DIVING team")
		quit(0)
		return
	await open_bell(m,park)

func skilled(park):
	return park.Staff.any(func(a):return a.Ability==2) and park.Staff.filter(func(a):return a.Ability==3).size()>=2

func train_crew() -> bool:
	var tasks=[[1,0,2],[1,1,3],[1,2,3]]
	if not await use(control("giz_staff"),"staff"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"training"): return false
	await frames(8)
	shot("85_courses")
	for task in tasks:
		var options=root.find_children("*","OptionButton",true,false).filter(func(o):
			return o.is_visible_in_tree() and o.item_count>0 and o.get_item_id(0)==task[0])
		if options.size()<=task[1] or options[task[1]].disabled: return stop("eligible "+str(task))
		var choice=options[task[1]]
		var view=choice.get_parent()
		while view and not view is ScrollContainer: view=view.get_parent()
		if not view: return stop("course viewport")
		for scroll_step in 32:
			if view.get_global_rect().encloses(choice.get_global_rect()):break
			var center: Vector2=view.get_global_rect().get_center()
			var move:=InputEventMouseMotion.new()
			move.position=center
			root.push_input(move,true)
			for down in [true,false]:
				var wheel:=InputEventMouseButton.new()
				wheel.button_index=MOUSE_BUTTON_WHEEL_DOWN
				wheel.position=center
				wheel.pressed=down
				root.push_input(wheel,true)
				await frames(3)
		if not view.get_global_rect().encloses(choice.get_global_rect()): return stop("course in view")
		if not await use(choice,"course "+str(task)): return false
		var popup: PopupMenu=choice.get_popup()
		var item:=popup.get_item_index(task[2])
		if not popup.visible or item<0: return stop("opened course "+str(task))
		await click(Vector2(popup.position)+Vector2(popup.size.x/2.0,popup.size.y*(0.5+item)/popup.item_count))
		await frames(7)
	await key(KEY_ESCAPE)
	return true

func open_bell(m,park):
	if not park.Objects.any(func(o):return o.TypeId==2103):
		await pan(KEY_Q,28)
		await pan(KEY_S,5)
		var site=loader.get_node("rides/dbdrop")
		shot("131_diving")
		if not await open_site(site,2103):return
		var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
		for point in [Vector2i(11,15),Vector2i(12,15),Vector2i(13,15)]:
			if cursor.get("_tool")==5 and not await tile(point):return
		print("DIVING queue ",cursor.get("_tool")," ",cursor.ExitPathEnd())
		await pan(KEY_Z,4)
		if cursor.get("_tool")==6 and not await tile(Vector2i(13,22)):return
		if cursor.get("_tool")!=0:return stop("exit connected")
		await frames(60)
		if m.GoldenTickets!=1:return stop("Diving Bell ticket")
		if not await save_checkpoint("B"):return
	print("DIVING bell ",m.ChallengeStage(23)," ",m.ChallengeValue(23))
	if not park.Objects.any(func(o):return o.TypeId==2103):
		quit(0)
		return
	await pan(KEY_Q,28)
	await pan(KEY_S,2)
	var site=loader.get_node("rides/dbdrop")
	shot("132_bell")
	if OS.get_environment("OPENTPI_VERIFY_INSTALL")=="1":
		if m.GoldenTickets!=1 or m.ChallengeStage(23)!=1:return stop("saved Water offer")
		for i in 45:
			await frames(32)
			var data=JSON.parse_string(loader.CapturePark())
			var ride=data.VisitorState.Rides.filter(func(r):return r.TypeId==2103)[0].Ride
			if ride.Customers>0 and ride.Takings==25*ride.Customers:
				print("DIVING paying guests ",ride.Customers," ",ride.Takings)
				shot("135_paying")
				quit(0)
				return
		return stop("paid Diving Bell exit")
	if m.ChallengeStage(23)==4:
		if m.GoldenTickets!=2 or m.SharesOwned!=11900:return stop("unique Bell reward")
		print("DIVING restored")
		quit(0)
		return
	var at=root.get_camera_3d().unproject_position(site.global_position)
	await click(at)
	await frames(9)
	shot("133_bell_settings")
	if not control("Capacity"):return stop("Bell capacity")
	for i in range(4-int(control("Capacity").value)):
		if not await use(control("CapacityMore"),"seat"):return
	for i in range(int(control("Duration").value)-1):
		if not await use(control("DurationLess"),"one cycle"):return
	for i in range(80-int(control("Speed").value)):
		if not await use(control("SpeedMore"),"speed"):return
	shot("134_short")
	await key(KEY_ESCAPE)
	await frames(6)
	for i in 65:
		await frames(24)
		var data=JSON.parse_string(loader.CapturePark())
		var ride=data.VisitorState.Rides.filter(func(r):return r.TypeId==2103)[0].Ride
		if i%6==0:print("DIVING visitors ",data.Turn," ",ride.Customers," ",ride.Queue.size()," ",ride.Condition," ",m.ChallengeStage(23))
		if ride.Queue.size()>=4 and m.ChallengeStage(23)==1:
			break
	if not await save_checkpoint("C"):return
	if not await take_offer(m,23,"ride safety"):return
	for i in 88:
		await frames(24)
		if i%5==0 or m.ChallengeStage(23) in [1,4]:
			var data=JSON.parse_string(loader.CapturePark())
			var ride=data.VisitorState.Rides.filter(func(r):return r.TypeId==2103)[0].Ride
			print("DIVING race ",data.Turn," ",m.ChallengeStage(23)," ",m.ChallengeValue(23)," ",ride.Customers," ",ride.Queue.size()," ",ride.Condition," ",m.SharesOwned," ",m.GoldenTickets)
		if m.ChallengeStage(23) in [1,4]:break
	if m.ChallengeStage(23)!=4:return stop("Bell challenge")
	shot("134_bell_won")
	if not await save_checkpoint("D"):return
	print("DIVING won")
	quit(0)
