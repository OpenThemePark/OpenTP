extends "res://tools/test_polar_expansion.gd"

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


	await frames(120)
	if m.Number!=17 or not m.Here or not m.HasAward(3) or m.ChallengeStage(16)!=4:return stop("saved awards")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not skilled(park):
		if not await hire_at("Handyman",Vector2i(44,26)):return
		await frames(24)
		if not await train_crew():return
		if not await until(func():return skilled(JSON.parse_string(loader.CapturePark())),3200,"staff ready"):return
		if not await save_checkpoint("P"):return
		print("SCORPIONS team")
		quit(0)
		return
	await build(m,park)

func skilled(park):
	return park.Staff.any(func(a):return a.Ability==2) and park.Staff.filter(func(a):return a.Ability==8).size()>=2

func train_crew() -> bool:
	return await train_courses([[1,0,2],[7,1,8]])

func train_courses(tasks: Array) -> bool:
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
		for scroll_step in 12:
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

func build(m,park):
	var target=loader.get_node("rides/scorps")
	if not park.Objects.any(func(o):return o.TypeId==3140):
		if not await use(label_button(["Path","Chemin"]),"path"):return
		for leg in [[40,26,40,36],[40,36,40,46],[40,46,40,56],[40,56,40,61],[40,61,40,66],[40,66,50,66],[50,66,59,66],[77,66,80,66],[80,66,80,62],[80,62,85,62]]:
			if not await stroke(leg):return
		if not await use(label_button(["Select","Sélection"]),"select"):return
		if not await start_scorpions(target):return
		var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
		for row in [63,62]:
			if cursor.get("_tool")==5 and not await tile(Vector2i(84,row)):return
		print("SCORPIONS queue ",cursor.get("_tool")," ",cursor.ExitPathEnd())
		if cursor.get("_tool")==6 and not await tile(Vector2i(85,62)):return
		if cursor.get("_tool")!=0:return stop("exit connected")
		await frames(32)
		if m.GoldenTickets!=1:return stop("ticket spent")
		if not await save_checkpoint("Q"):return
		shot("90_scorpions")
	var active=JSON.parse_string(loader.CapturePark())
	if not active.VisitorState.Rides.any(func(r):return r.TypeId==3140):return stop("arena open")
	print("SCORPIONS connected ",m.ChallengeStage(30)," ",m.ChallengeValue(30))
	if active.Paths.any(func(pt):return pt.Y>=60 and pt.Y<=76 and pt.X in [69,70]):return stop("tunnel billed as player path")
	if not park.Objects.any(func(o):return o.TypeId==3140):
		quit(0)
		return
	if m.ChallengeStage(30)==4:
		var tickets=m.GoldenTickets
		var shares=m.SharesOwned
		await frames(320)
		if m.GoldenTickets!=tickets or m.SharesOwned!=shares:return stop("duplicate sponsorship")
		print("SCORPIONS restored ",m.ChallengeValue(30)," ",shares," ",tickets)
		quit(0)
		return
	if m.GoldenTickets!=1:return stop("saved ticket")
	# 00669aa0 and 00694be0, north-facing Scorpions. Restoring a
	# running arena must retain the script's 0xc00,0x800 offset.
	var arenas=active.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-15)
	if arenas.size()!=1 or arenas[0].X!=261120 or arenas[0].Y!=210944:return stop("Scorpions origin")
	if OS.get_environment("OPENTPI_VERIFY_INSTALL")=="1":
		if not [3100,3102,3108,3140].all(func(id):return active.VisitorState.Rides.any(func(r):return r.TypeId==id)):
			return stop("installed ride roster")
		await pan(KEY_Z,10)
		shot("installed")
		print("SCORPIONS installation ",park.Turn)
		quit(0)
		return
	if not park.Objects.any(func(o):return o.TypeId==3100) and OS.get_environment("OPENTPI_TEST_CROSSING")!="1":
		if not await expand():return
		if not await save_checkpoint("T"):return
		print("SCORPIONS expansion")
		quit(0)
		return
	await pan(KEY_Z,35)
	await pan(KEY_D,29)
	shot("91_reopened")
	var current=active.VisitorState.Rides.filter(func(r):return r.TypeId==3140)[0].Ride
	if current.Customers>0 or park.Objects.any(func(o):return o.TypeId==3100):
		if m.ChallengeStage(30)==1:
			var at=root.get_camera_3d().unproject_position(target.global_position)
			log_step("scorps panel",str(at))
			await click(at)
			await frames(9)
			shot("92_settings")
			var length=control("Duration")
			if not length or not length.is_visible_in_tree():return stop("duration visible")
			for cycle in range(int(length.value)-10):
				if not await use(control("DurationLess"),"shorter cycle"):return
			for change in range(5-int(control("Capacity").value)):
				if not await use(control("CapacityMore"),"seat"):return
			for change in range(75-int(control("Speed").value)):
				if not await use(control("SpeedMore"),"speed"):return
			shot("93_short")
			if length.value!=10 or control("Capacity").value!=5 or control("Speed").value!=75:
				return stop("duration, capacity and speed")
			await key(KEY_ESCAPE)
			await frames(6)
		for i in 100:
			var attempt=JSON.parse_string(loader.CapturePark())
			var progress=attempt.VisitorState.Rides.filter(func(r):return r.TypeId==3140)[0].Ride
			if i%6==0:print("SCORPIONS waiting ",attempt.Turn," ",attempt.VisitorState.Visitors.People.size()," ",progress.Customers," ",progress.Queue.size()," ",loader.get_node("visitors").Score)
			if progress.Queue.size()>=5:break
			await frames(32)
		if not await save_checkpoint("V"):return
		if m.ChallengeStage(30)==1 and not await take_offer(m,30,"sponsorship"):return
		if m.ChallengeStage(30) not in [2,3]:return stop("challenge start")
		for i in 135:
			await frames(30)
			if i%5==0 or m.ChallengeStage(30) in [1,4]:
				var state=JSON.parse_string(loader.CapturePark())
				var r=state.VisitorState.Rides.filter(func(a):return a.TypeId==3140)[0].Ride
				print("SCORPIONS race ",state.Turn," ",m.ChallengeStage(30)," ",m.ChallengeValue(30)," ",r.Customers," ",r.Takings," ",r.Queue.size()," ",m.SharesOwned," ",m.GoldenTickets)
			if m.ChallengeStage(30) in [1,4]:break
		if m.ChallengeStage(30)!=4:return stop("sponsorship")
		shot("94_won")
		if not await save_checkpoint("S"):return
		print("SCORPIONS sponsorship")
		quit(0)
		return
	var saved_guest:=false
	for i in 95:
		await frames(60)
		var data=JSON.parse_string(loader.CapturePark())
		var ride=data.VisitorState.Rides.filter(func(r):return r.TypeId==3140)[0].Ride
		if i%5==0:print("SCORPIONS run ",data.Turn," ",ride.Customers," ",ride.Takings," ",ride.Queue," ",data.VisitorState.Visitors.People.size()," ",m.ChallengeStage(30))
		if i==10:shot("92_running")
		if not saved_guest and ride.Customers>0:
			if not await save_checkpoint("R"):return
			saved_guest=true
			shot("93_visitors")
		if ride.Customers>=4:break
	if not saved_guest:return stop("paying visitor after tunnel")
	print("SCORPIONS first guests")
	quit(0)

func start_scorpions(target) -> bool:
	var cam = root.get_camera_3d()
	var at = cam.unproject_position(target.global_position)
	print("SITE_REPLAY camera ",cam.global_position," ", at)
	shot("51_scorpions")
	if not Rect2(40,40,1840,910).has_point(at): return stop("camera")
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(3)
	for down in [true,false]:
		var mouse := InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_RIGHT
		mouse.pressed = down
		mouse.position = at
		mouse.global_position = at
		root.push_input(mouse,true)
		await frames(3)
	var popup: PopupMenu = root.find_child("ObjectMenu",true,false)

	shot("52_open")
	if not popup or not popup.visible: return stop("menu")
	for i in popup.item_count: print("SITE_REPLAY menu ",popup.get_item_id(i), " ",popup.get_item_text(i), " ", popup.is_item_disabled(i))
	var row := popup.get_item_index(101)
	if row < 0 or popup.is_item_disabled(row): return stop("build scorpions")
	await click(Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (1.5 + row) / (popup.item_count + 1)))
	await frames(20)
	shot("53_queue")
	return true


func stroke(line:Array) -> bool:
	var start=Vector2i(line[0],line[1])
	var end=Vector2i(line[2],line[3])
	var cam=root.get_camera_3d()
	var middle=(Vector2(start)+Vector2(end))/2
	var dx=middle.x-cam.global_position.x/10
	var dy=middle.y+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))
	if not await tile(start) or not await tile(end):return false
	var paths=JSON.parse_string(loader.CapturePark()).Paths.map(func(o):return Vector2i(o.Y,o.X-4))
	for i in range(1,1+maxi(abs(end.x-start.x),abs(end.y-start.y))):
		if start+i*(end-start).sign() not in paths:
			log_step("path missing",str(line),str(paths))
			shot("109_block")
			return stop("missing path "+str(line))
	return true


func expand() -> bool:
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	for leg in [[40,32,49,32],[49,32,58,32]]:
		if not await stroke(leg):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	await pan(KEY_Q,5)
	await pan(KEY_Z,3)
	shot("101_expand")
	if not await polar_buy(cursor,"Rides",["snake"],3100,32,[45],[37,36]):return false
	if not await polar_buy(cursor,"Rides",["bounce","turban"],3108,32,[51],[37,38]):return false
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	if not await stroke([40,44,50,44]):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	await pan(KEY_Z,3)
	if not await polar_buy(cursor,"Rides",["mummy"],3102,44,[46,45,47],[49,50]):return false
	shot("102_rides")
	return true

func polar_connect(cursor, item: Dictionary, path_y: int) -> bool:
	var start := Vector2i(item.Queue[0].Y, item.Queue[0].X-4)
	for point in [Vector2i(start.x,path_y+1),Vector2i(start.x,path_y)]:
		if cursor.get("_tool")==5 and not await tile(point): return false
	if cursor.get("_tool")==6:
		var cell:Vector2i=cursor.ExitPathEnd()
		log_step("exit",str(item.TypeId),str(cell))
		if item.TypeId==3102:
			if not await tile(Vector2i(start.x-3,cell.x-4)):return false
			if cursor.get("_tool")==6 and not await tile(Vector2i(start.x-3,path_y)):return false
		elif not await tile(Vector2i(cell.y,path_y)):return false
	return cursor.get("_tool")==0 or stop("ride exit")
