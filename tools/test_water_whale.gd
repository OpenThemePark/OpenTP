extends "res://tools/test_polar_resume.gd"

func play_expanded(m,park):
	await frames(120)
	if m.Number!=14 or not m.Here or m.ChallengeStage(12)!=4:return stop("shooting gallery result")
	var target=loader.get_node("rides/wspout")
	if not park.Staff.any(func(a):return a.Ability==10):
		if not await use(control("giz_staff"),"staff"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"training"):return
		await frames(8)
		var options=root.find_children("*","OptionButton",true,false).filter(func(o):return o.is_visible_in_tree() and o.item_count>0 and o.get_item_id(0)==10)
		if options.size()!=2 or options[0].disabled or not await use(options[0],"course"):return stop("gardener course")
		var menu: PopupMenu=options[0].get_popup()
		var item:=menu.get_item_index(10)
		if not menu.visible or item<0:return stop("drainage")
		await click(Vector2(menu.position)+Vector2(menu.size.x/2.0,menu.size.y*(0.5+item)/menu.item_count))
		await frames(8)
		await key(KEY_ESCAPE)
		if not await until(func():return JSON.parse_string(loader.CapturePark()).Staff.any(func(a):return a.Ability==10),3200,"trained gardener"):return
		if not await save_checkpoint("D"):return
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Q,18)
	await pan(KEY_Z,33)
	print("WHALE CAMERA ",root.get_camera_3d().global_position," ",target.global_position)
	await pan(KEY_S,3)
	if not await use(label_button(["Path","Chemin"]),"path"):return
	for pt in [Vector2i(28,56),Vector2i(33,56)]:
		if not await tile(pt):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	var paths=JSON.parse_string(loader.CapturePark()).Paths
	for x in range(28,34):
		if not paths.any(func(t):return t.X==60 and t.Y==x):return stop("raised path "+str(x))
	if not await open_site(target):return
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	for pt in [Vector2i(28,57),Vector2i(28,56)]:
		if cursor.get("_tool")==5 and not await tile(pt):return
	var state=JSON.parse_string(loader.CapturePark())
	print("WHALE STATUS ",cursor.get("_tool")," ",cursor.ExitPathEnd()," ",state.Paths.filter(func(o):return o.X>55)," ",state.Objects.filter(func(o):return o.TypeId==2195))
	if cursor.get("_tool")==5:return stop("queue on raised walkway")
	await frames(40)
	if cursor.get("_tool")==6 and not await tile(Vector2i(29,56)):return
	if cursor.get("_tool")!=0:return stop("connected whale")
	shot("107_whale")
	if m.GoldenTickets!=3:return stop("one ticket for spout")
	if not await save_checkpoint("E"):return
	print("WHALE_OPEN 2195")
	quit(0)

func open_site(target, type_id:=2195) -> bool:
	var cam = root.get_camera_3d()
	var at = cam.unproject_position(target.global_position)
	print("SITE_REPLAY camera ",cam.global_position," ", at)
	shot("51_whale")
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
	if row < 0 or popup.is_item_disabled(row): return stop("build site "+str(type_id))
	await click(Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (1.5 + row) / (popup.item_count + 1)))
	await frames(20)
	shot("53_queue")
	var data = JSON.parse_string(loader.CapturePark())
	print("SITE_REPLAY placed ",data.Objects.filter(func(o):return o.TypeId==type_id))
	if not data.Objects.any(func(o): return o.TypeId == type_id): return stop("site registered "+str(type_id))
	return true
