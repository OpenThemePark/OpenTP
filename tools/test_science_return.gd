# Godot .NET, --fixed-fps 10 --script res://tools/test_science_return.gd
# -- resume Astra <screens>. Use Science from the three-park round trip.
extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if m.PromotionLevel!=4 or m.SharesOwned!=7400 or m.ChallengeStage(28)!=4 or not m.Here: return stop("director in Science")
	if m.Number not in [8,9] or m.GoldenTickets!=12-m.Number: return stop("tickets before work")
	var initial: int=m.Number
	var forest: bool=initial==8
	var obstacle:=1701 if forest else 1702
	var visitors=loader.get_node("visitors")
	await frames(120)
	if not visitors.ResearchDone(obstacle):
		if not await start_first_project(): return false
		if not await until(func():return visitors.ResearchDone(obstacle),4000,"research "+str(obstacle)): return false
	await frames(36)
	if not await until(func():return control("giz_staff")!=null and root.get_camera_3d()==loader.get_parent().get_node("Camera"),2000,"site presentation ended"): return false
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	var park=JSON.parse_string(loader.CapturePark())
	var needed=["Gardener","Handyman"] if forest else ["Mechanic"]
	for j in needed.size():
		if not await hire_at(needed[j],Vector2i(52+j,27)): return false
		await frames(24)
	park=JSON.parse_string(loader.CapturePark())
	log_step("team",str(obstacle),str(park.Staff.map(func(a):return [a.Role,a.Ability,a.Experience])))
	if not await use(control("giz_staff"),"staff"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"training"): return false
	await frames(8)
	shot("85_courses")
	var tasks=[[10,0,14],[10,3,14],[7,0,8]] if forest else [[1,0,2],[10,0,13],[10,1,13],[1,1,2]]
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
	shot("86_works")
	if not await use(control("mission_activate"),"start works"): return false
	if not await until(func():return m.Number==initial+1,2400,"next mission"): return false
	if m.GoldenTickets!=11-initial or loader.ObstacleState(obstacle)!="solved": return stop("one ticket for "+str(obstacle))
	await frames(120)
	shot("87_cleared")
	if not await save_checkpoint("H" if forest else "I"): return false
	print("SCIENCE_WORKS ",m.Number," ",m.GoldenTickets)
	return true
