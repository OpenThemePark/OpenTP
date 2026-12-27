# Three consecutive construction projects after the return from Science.
extends "res://tools/test_polar_resume.gd"

func play_expanded(m,park):
	if await work(m,park):
		print("WATER_WORKS ",m.Number," ",m.GoldenTickets)
		quit(0)

func work(m,park) -> bool:
	await frames(120)
	var initial:int=m.Number
	if initial not in [11,12,13] or not m.Here or m.GoldenTickets!=16-initial or m.PromotionLevel!=4:return stop("Water project")
	var obstacle:int=2715-initial
	var visitors=loader.get_node("visitors")
	var needed=[["Mechanic"],[],["Handyman"]][initial-11]
	var tasks=[[[1,0,2],[10,0,13],[10,1,10],[1,1,2]],[[1,0,5],[1,1,5],[10,1,13],[7,0,8]],[[1,0,4],[10,0,11],[10,1,12],[7,1,8]]][initial-11]
	if not visitors.ResearchDone(obstacle):
		if not await start_first_project(): return false
		if not await until(func():return visitors.ResearchDone(obstacle),4000,"research "+str(obstacle)): return false
	await frames(36)
	if not await until(func():return control("giz_staff")!=null and root.get_camera_3d()==loader.get_parent().get_node("Camera"),2000,"site presentation ended"): return false
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	for j in needed.size():
		if not await hire_at(needed[j],Vector2i(46+j,26)): return false
		await frames(24)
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
	if m.GoldenTickets!=15-initial or loader.ObstacleState(obstacle)!="solved": return stop("one ticket for "+str(obstacle))
	shot("102_cleared")
	if not await save_checkpoint(["W","X","Y"][initial-11]): return false
	return true
