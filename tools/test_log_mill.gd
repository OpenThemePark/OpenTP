# Campaign mission 14, return to Science from Water with four tickets.
extends "res://tools/test_water_whale.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=14 or m.Here or m.PromotionLevel!=4:return stop("mission 14 Science")
	await frames(120)
	var site=loader.get_node("rides/logmill")
	var park=JSON.parse_string(loader.CapturePark())
	print("MILL site ",site.get_meta_list()," ",site.get_children().map(func(n):return [n.name,n.get("IsUnbuiltSpecial")])," ",site.get_meta("special_footprint"))
	print("MILL skills ",park.Staff.map(func(a):return [a.Role,a.Ability]))
	if not park.Staff.any(func(a):return a.Ability==14):return stop("logger")
	if not park.Staff.any(func(a):return a.Ability==5):
		if not await use(control("giz_staff"),"staff"): return false
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"training"): return false
		await frames(8)
		shot("85_courses")
		var tasks=[[1,0,5]]
		for task in tasks:
			var options=root.find_children("*","OptionButton",true,false).filter(func(o):
				return o.is_visible_in_tree() and o.item_count>0 and o.get_item_id(0)==task[0])
			if options.size()<=task[1] or options[task[1]].disabled: return stop("eligible "+str(task))
			var choice=options[task[1]]
			var view=choice.get_parent()
			while view and not view is ScrollContainer: view=view.get_parent()
			if not view: return stop("course viewport")
			if not view.get_global_rect().encloses(choice.get_global_rect()):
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
		if not await until(func():return JSON.parse_string(loader.CapturePark()).Staff.any(func(a):return a.Ability==5),4500,"trained mechanic"):return false
		if not await save_checkpoint("M"):return false
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_D,18)
	await pan(KEY_Z,38)
	print("MILL CAMERA ",root.get_camera_3d().global_position," ",root.get_camera_3d().unproject_position(site.global_position))
	shot("109_mill")
	if not await start_mill(site):return false
	var builder=root.find_child("CoasterBuilder",true,false)
	if not builder or m.GoldenTickets!=4:return stop("draft before payment")
	print("MILL markers ",site.get_meta("logmill_station",[])," ",builder.StartTile," ",builder.EndTile)
	if builder.Finish():return stop("unfinished track accepted")
	await key(KEY_ESCAPE)
	await frames(12)
	if m.GoldenTickets!=4 or site.has_meta("footprint") or root.find_child("CoasterBuilder",true,false):return stop("cancel draft")
	if not await start_mill(site):return false
	builder=root.find_child("CoasterBuilder",true,false)
	if not builder:return stop("reopen draft")
	for data in [[71,81,1],[77,81,2],[82,75,2],[82,72,0],[79,66,0],[76,62,2],[71,62,0]]:
		builder.ChangeLevel(-4)
		builder.ChangeLevel(data[2])
		var pt=Vector2i(data[0],data[1])
		if not builder.AddPylon(pt):
			print("MILL VALID ",pt," ",builder.ValidTiles())
			return stop("mill pylon "+str(pt))
	shot("110_draft")
	if not builder.Finish():return stop("close mill circuit")
	await frames(10)
	var train=loader.TrainOf(site)
	if not train or m.GoldenTickets!=3:return stop("mill train and ticket")
	var built=JSON.parse_string(loader.CapturePark())
	var obj=built.Objects.filter(func(o):return o.TypeId==1180)
	print("MILL BUILD ",train.get_meta("track_excitement",0)," ",obj)
	if obj.size()!=1 or not obj[0].Track.Closed:return stop("registered loop")
	shot("111_mill")
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	await key(KEY_ESCAPE)
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	if not await stroke([71,61,72,61]):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	if not await tile(Vector2i(71,64)):return false
	for row in [62,61]:
		if cursor.get("_tool")==5 and not await tile(Vector2i(71,row)):return false
	print("MILL queue ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if cursor.get("_tool")==6 and not await tile(Vector2i(72,61)):return false
	await frames(24)
	if cursor.get("_tool")!=0:return stop("linked paths")
	var active=JSON.parse_string(loader.CapturePark())
	if not active.VisitorState.Rides.any(func(r):return r.TypeId==1180):return stop("controller")
	if not await save_checkpoint("N"):return false
	shot("112_connected")
	print("MILL_OK loop ",m.ChallengeStage(21)," ",m.ChallengeValue(21))
	return true

func start_mill(target) -> bool:
	var cam = root.get_camera_3d()
	var at = cam.unproject_position(target.global_position)
	print("SITE_REPLAY camera ",cam.global_position," ", at)
	shot("51_mill")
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
	if row < 0 or popup.is_item_disabled(row): return stop("build mill")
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
