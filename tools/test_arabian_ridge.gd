extends "res://tools/test_science_capacity.gd"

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

	if m.Number==17:
		await frames(120)
		print("RELOADED ",m.GoldenTickets," ",m.SharesOwned," ",m.ChallengeStage(6)," ",loader.ObstacleState(3703))
		if m.GoldenTickets!=0 or m.SharesOwned!=10900 or m.ChallengeStage(6)!=4 or loader.ObstacleState(3703)!="solved":
			return stop("mission 17 after reload")
		shot("125_Arabian")
		if not await use(control("giz_park"),"park"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"):return
		shot("126_objectives")
		print("ARABIAN_RIDGE final ",m.Number," ",m.SharesOwned," ",m.Awards)
		quit(0)
		return
	if m.Number!=16 or not m.Here or m.PromotionLevel!=5 or m.GoldenTickets not in [1,3]:return stop("mission 16")
	await frames(120)
	if m.GoldenTickets==3:
		if m.ChallengeStage(6)!=4:return stop("saved heatwave")
		if not await work(m,park):return
		print("ARABIAN_RIDGE clear")
		quit(0)
		return
	var visitors=loader.get_node("visitors")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not visitors.ResearchDone(3415):
		for x in [51,50,48]:
			if not await hire_at("Researcher",Vector2i(x,26)):return
			await frames(24)
		if not await use(control("giz_attract"),"attractions"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"):return
		if not await use(control("ResearchStart"),"start"):return
		var projects:Tree=control("ResearchProjects")
		var selected: TreeItem
		for row in projects.get_root().get_children():
			print("RIDGE PROJECT ",row.get_text(0))
			if "ice cream" in row.get_text(0).to_lower():selected=row
		if not selected or not await choose_row(projects,selected):return stop("ice cream project")
		if not await use(control("ResearchConfirm"),"confirm project"):return
		if not await use(control("ResearchDone"),"leave lab"):return
		if not await until(func():return visitors.ResearchDone(3415),5000,"ice cream"): return
		if not await save_checkpoint("C"):return
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not park.Objects.any(func(o):return o.TypeId==3200):
		if not await polar_buy(cursor,"Shops",["drink"],3200,26,[45,48,46,49,47,44,50,51],[27]):return
		if not await polar_buy(cursor,"Shops",["ice cream"],3415,26,[49,48,46,47,44,50,51],[27]):return
		await frames(90)
		if not await save_checkpoint("D"):return
	if not await take_offer(m,6,"heatwave"):return
	if not await save_checkpoint("E"):return
	for i in 200:
		await frames(80)
		if i%10==0 or m.ChallengeStage(6)!=3:
			var data=JSON.parse_string(loader.CapturePark())
			print("RIDGE HEAT ",i," ",m.ChallengeStage(6)," ",data.VisitorState.Rides.map(func(r):return [r.TypeId,r.Ride.Customers,r.Ride.Price,r.Ride.Takings])," ",data.Campaign.filter(func(a):return a.Section=="offers-arabian" and a.Key.begins_with("6.")))
		if m.ChallengeStage(6)==4:break
		if m.ChallengeStage(6)!=3:return stop("expired")
	if m.GoldenTickets!=3:return stop("heatwave")
	if not await save_checkpoint("F"):return
	print("ARABIAN_RIDGE shops")
	quit(0)

func work(m,park) -> bool:
	var initial:int=m.Number
	var obstacle:=3703
	var visitors=loader.get_node("visitors")
	var tasks=[[1,3,5]]
	if not visitors.ResearchDone(obstacle):
		if not await start_first_project(): return false
		if not await until(func():return visitors.ResearchDone(obstacle),4000,"research "+str(obstacle)): return false
	await frames(36)
	if not await until(func():return control("giz_staff")!=null and root.get_camera_3d()==loader.get_parent().get_node("Camera"),2000,"site presentation ended"): return false
	park=JSON.parse_string(loader.CapturePark())
	log_step("team",str(obstacle),str(park.Staff.map(func(a):return [a.Role,a.Ability,a.Experience])))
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
	if not await until(func():return m.AwaitingStart,5300,"qualified crew"): return false
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"): return false
	shot("101_works")
	if not await use(control("mission_activate"),"start works"): return false
	if not await until(func():return m.Number==initial+1,2400,"next mission"): return false
	if m.GoldenTickets!=0 or loader.ObstacleState(obstacle)!="solved": return stop("three tickets for "+str(obstacle))
	shot("102_cleared")
	if not await save_checkpoint("G"): return false
	return true
