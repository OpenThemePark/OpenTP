# Science H. All entries use the main menu and the park tools.
extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	await frames(120)
	var park=JSON.parse_string(loader.CapturePark())
	if not park.Staff.any(func(a):return a.Role=="Gardener" and a.Ability==10):return stop("drainage course")
	var site=loader.get_node("rides/wateride")
	var tickets=m.GoldenTickets
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	for leg in [[43,38,43,46],[43,46,43,54],[43,54,36,54],[37,54,37,57]]:
		if not await stroke(leg):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	await centre_palace(Vector2(37,61))
	if not await open_palace(site):return false
	var draft=root.find_child("KartBuilder",true,false)
	if not draft:return stop("water circuit editor")
	for point in [Vector2i(41,60),Vector2i(41,64),Vector2i(33,64),Vector2i(33,60)]:
		if not await tile(point):return false
		print("WATERIDE section ",point," ",draft.SectionCount," ",draft.LastSection," ",draft.Price)
	shot("213_wateride")
	if not draft.Complete or draft.SectionCount!=12 or draft.Price!=500:return stop("water circuit and quotation")
	if not await use(control("TrackBuild"),"build Waterwheel"):return false
	await frames(20)
	if not site.has_meta("footprint") or m.GoldenTickets!=tickets-1:return stop("one ticket for the Waterwheel")
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	await centre_palace(Vector2(36,56))
	if cursor.get("_tool")==5 and not await tile(Vector2i(36,54)):return false
	if cursor.get("_tool")==6 and not await tile(Vector2i(37,57)):return false
	await frames(150)
	if cursor.get("_tool")!=0:return stop("water queue and exit")
	var snapshot=JSON.parse_string(loader.CapturePark())
	var rides=snapshot.VisitorState.Rides.filter(func(r):return r.TypeId==1160)
	var circuits=snapshot.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-5)
	print("WATERIDE roster ",rides.size()," pools ",circuits.size()," offer ",m.ChallengeStage(8))
	shot("214_water_open")
	if rides.size()!=1 or circuits.size()!=1:return stop("one active water circuit")
	if not await save_checkpoint("K"):return false
	print("WATERIDE saved ",loader.ParkTurn," ",m.GoldenTickets," ",m.ChallengeStage(8))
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


func centre_palace(point:Vector2):
	var cam=root.get_camera_3d()
	var dx=point.x-cam.global_position.x/10
	var dy=point.y+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))

func open_palace(site,command:=101) -> bool:
	var at=root.get_camera_3d().unproject_position(site.global_position)
	print("PALACE camera ",root.get_camera_3d().global_position," ",at)
	if not Rect2(40,40,1840,910).has_point(at):return stop("palace visible")
	root.warp_mouse(at)
	var motion:=InputEventMouseMotion.new()
	motion.position=at
	root.push_input(motion,true)
	await frames(3)
	for down in [true,false]:
		var mouse:=InputEventMouseButton.new()
		mouse.button_index=MOUSE_BUTTON_RIGHT
		mouse.pressed=down
		mouse.position=at
		mouse.global_position=at
		root.push_input(mouse,true)
		await frames(3)
	var popup:PopupMenu=root.find_child("ObjectMenu",true,false)
	if not popup or not popup.visible:return stop("palace menu")
	var row:=popup.get_item_index(command)
	if row<0 or popup.is_item_disabled(row):return stop("palace opening enabled")
	print("PALACE open ",popup.get_item_text(row))
	await click(Vector2(popup.position)+Vector2(popup.size.x/2.0,popup.size.y*(1.5+row)/(popup.item_count+1)))
	await frames(20)
	return true

