# Resume B after Research or D after Cleanest Park. Select the large pine
# once, then use the controller's repeat button and normal placement clicks.
extends "res://tools/test_husky_photos.gd"

func play_expanded(m, park):
	await frames(120)
	if m.Number != 17 or m.Here or not m.HasAward(4) or m.SharesOwned != 13250 or not loader.get_node("visitors").ResearchDone(2409): return stop("security and pine research")
	if m.HasAward(2):
		if not await check_grove(park,m): return
		var trees := 0
		for o in park.Objects:
			if o.TypeId == 2409: trees+=1
		if trees != 96: return stop("pine count on reload")
		if not await travel("arabian","AtlasNext",1): return
		await frames(120)
		if not m.Here or not m.HasAward(2) or not m.HasAward(4) or m.Awards != 4: return stop("awards on arrival")
		if not await save_checkpoint("N"):return
		print("GROVE restored ",park.Turn," ",park.Account.Balance," ",m.Awards)
		quit(0)
		return
	if m.Awards != 3: return stop("three existing awards")
	for i in 4: await key(KEY_DOWN)
	if not await choose_pine(): return
	var cursor = root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	for pressed in [true,false]:
		var button := InputEventJoypadButton.new()
		button.button_index = JOY_BUTTON_X
		button.pressed = pressed
		root.push_input(button,true)
		await frames(3)
	if not cursor.get("_repeatPlacement"): return stop("controller X repeats placement")
	var avoid := {}
	for p in park.Paths: avoid[Vector2i(p.Y,p.X-4)]=true
	for item in park.Objects:
		for q in item.Queue: avoid[Vector2i(q.Y,q.X-4)]=true
	var total := 0
	for centre in [Vector2i(31,35),Vector2i(17,35),Vector2i(17,50),Vector2i(31,50),Vector2i(62,45),Vector2i(76,45),Vector2i(76,30),Vector2i(61,56),Vector2i(36,68),Vector2i(18,68),Vector2i(64,68),Vector2i(25,17),Vector2i(47,45),Vector2i(46,57)]:
		await frame_site(centre)
		for y in range(-6,7,3):
			for x in range(-6,7,3):
				var point: Vector2i = centre+Vector2i(x,y)
				if not clear_of_paths(point,avoid): continue
				var grid: Vector2i = Vector2i(point.y,point.x)+loader.ParkShadeOrigin
				if loader.ParkShadeAt(grid)<1: continue
				var at := root.get_camera_3d().unproject_position(loader.MapTileCentre(grid))
				if not Rect2(70,80,1780,850).has_point(at):continue
				await click(at)
				if not cursor.get("_repeatPlacement"):return stop("repeat still active")
				if m.HasAward(2):break
			if m.HasAward(2): break
		var now = JSON.parse_string(loader.CapturePark())
		total = now.Objects.filter(func(o):return o.TypeId == 2409).size()
		print("GROVE ",centre," trees ",total," awards ",m.Awards," litter ",now.VisitorState.Visitors.Litter.size()," turn ",now.Turn)
		shot("169_pines_" + str(total))
		if total>=90 or m.HasAward(2): break
	if not await use(label_button(["Select","Sélection"]),"select"):return
	await frames(300)
	if not await save_checkpoint("D"):return
	if not await check_grove(JSON.parse_string(loader.CapturePark()),m):return
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"awards"):return
	await frames(14)
	shot("170_clean")
	if not root.find_children("*","Label",true,false).any(func(label):return label.is_visible_in_tree() and label.text=="Cleanest Park"):return stop("hygiene badge")
	print("GROVE won ",total," ",m.Awards)
	quit(0)

func clear_of_paths(point: Vector2i, avoid: Dictionary) -> bool:
	for x in range(-1,2):
		for y in range(-1,2):
			if avoid.has(point+Vector2i(x,y)):return false
	return true

func check_grove(data,m) -> bool:
	if not m.HasAward(2) or m.Awards != 4: return stop("Cleanest Park within 90 trees")
	var booth = booth_entry(data)
	if not booth or booth.Ride.Takings < 360: return stop("Husky photo booth retained")
	return true

func choose_pine() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return false
	if not await use(control("Features"),"features"):return false
	await frames(8)
	var tree: Tree = root.find_children("*","Tree",true,false).filter(func(n):return n.is_visible_in_tree())[0]
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title := row.get_text(0).to_lower()
		if "large" in title and "tree" in title:selected=row
	if not selected:return stop("large pine in catalogue")
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy pine"):return stop("pine button")
	return true
