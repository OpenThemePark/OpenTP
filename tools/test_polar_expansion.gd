extends "res://tools/test_polar_resume.gd"

func play_polar():
	var visitors = loader.get_node("visitors")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	if not await use(label_button(["Path", "Chemin"]), "path"): return
	for pt in [Vector2i(44,26),Vector2i(40,26),Vector2i(51,26),Vector2i(55,26)]:
		if not await tile(pt): return
	if not await use(label_button(["Select", "Sélection"]), "select"): return
	log_step("extension","water",str(JSON.parse_string(loader.CapturePark()).Paths))
	await pan(KEY_Z,5)
	shot("47_plaza")
	if not await use(control("giz_attract"), "attractions"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"): return
	await frames(8)
	var trees = root.find_children("*","Tree",true,false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("catalogue list")
	for row in trees[0].get_root().get_children():
		print("POLAR_RIDE ",row.get_text(0)," ",row.get_text(1))
	shot("48_catalogue")
	await key(KEY_ESCAPE)
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not await another_ride(cursor,1,Vector2i(42,31),26): return
	log_step("first polar ride","open",visitors.Describe())
	shot("49_water_ride")
	if not await hire_at("Mechanic",Vector2i(44,26)): return
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"): return
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_1,49)
	await key(KEY_0,48)
	await key(KEY_ENTER)
	if not await use(control("OpenPark"),"open"): return
	await key(KEY_ESCAPE)
	if not await until(func(): return visitors.GatesOpen, 180,"open"): return
	await frames(250)
	if not await save_checkpoint("H"): return
	print("POLAR_RIDE connected")
	# Different types contribute separately to the score (005b05d0).
	# A second Jack Frost would split its contribution with the first one.
	if not await polar_buy(cursor, "Rides", ["snow bounce"], 2110, 26, [52,51,53,50,54,49,48,55,47,45,46], [30,31,32,29]): return
	shot("50_snow_bounce")
	# Cover both sides of the boardwalk, including the entrance-facing strip.
	await pan(KEY_S, 4)
	if not await polar_buy(cursor, "Shops", ["drink","boisson"], 2202, 26, [45,48,49,52,53,40,41,54,44,50], [27]): return
	if not await polar_buy(cursor, "Shops", ["drink","boisson"], 2202, 26, [53,49,48,45,40,41,54,44,50,52], [27]): return
	shot("51_drinks")
	if not await polar_buy(cursor, "Showcase", ["fish","pêche"], 2302, 26, [49,46,54,52,40,41,42,45,47,48,50,51,53], [28,24,29], true): return
	await frames(120)
	var park = JSON.parse_string(loader.CapturePark())
	var registered_drinks := 0
	var walk := []
	for p in park.Paths: walk.append(Vector2i(p.Y,p.X-4))
	var reachable := [Vector2i(47,26)]
	for pt in reachable:
		for step in [Vector2i.UP, Vector2i.DOWN, Vector2i.LEFT, Vector2i.RIGHT]:
			if pt+step in walk and pt+step not in reachable: reachable.append(pt+step)
	for stand in park.VisitorState.Rides:
		if int(stand.TypeId) == 2202:
			if Vector2i(stand.Path.X,stand.Path.Y) in reachable: registered_drinks += 1
			log_step("drinks registered", "2202", str([stand.Path, stand.Status, stand.Ride.Customers]))
	if registered_drinks < 2: return stop("two accessible drinks counters "+str(walk))
	shot("52_polar_expansion")
	if not await save_checkpoint("I"): return
	var m = root.find_child("ParkMissions",true,false)
	var peak := 0
	for i in 75:
		await frames(60)
		var present := int(str(visitors.Describe()).get_slice(" ",1))
		peak = maxi(peak, present)
		if i % 4 == 0:
			log_step("guests",str([m.ChallengeStage(3),m.ChallengeStage(9),peak]),visitors.Describe())
		if m.ChallengeStage(3) != 1: continue
		park = JSON.parse_string(loader.CapturePark())
		var sold := 0
		for stand in park.VisitorState.Rides:
			if int(stand.TypeId) == 2202: sold += int(stand.Ride.Customers)
		if sold < 1: continue
		if not await save_checkpoint("J"): return
		print("POLAR_OFFERS challenge 3 offered, drinks sold ",sold)
		quit(1 if failed else 0)
		return
	stop("first offer and paying drinks customers")

# Only mouse and keyboard events change the park. A rejected click must leave
# the object count intact. Record cash movement separately while the park runs.
func polar_buy(cursor, category: String, names: Array, type_id: int, path_y: int, columns: Array, rows: Array, optional := false) -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0], "catalogue"): return false
	await frames(8)
	var tabs = root.find_children(category,"Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == category)
	if tabs.is_empty():
		if optional:
			await key(KEY_ESCAPE)
			log_step("optional tab unavailable", category)
			return true
		return stop("catalogue tab " + category)
	if not await use(tabs[0], category): return false
	await frames(6)
	var trees = root.find_children("*","Tree",true,false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("one catalogue tree")
	var tree: Tree = trees[0]
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		log_step("polar catalogue",category,title)
		for fragment in names:
			if fragment in title: selected = row
	if not selected:
		if not optional: return stop("catalogue item " + str(type_id))
		await key(KEY_ESCAPE)
		log_step("optional attraction unavailable", str(type_id))
		return true
	if not await choose_row(tree,selected): return false
	var buy = root.find_children("*","Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1: return stop("place button")
	if not await use(buy[0], "place " + str(type_id)): return false
	var existing: Array = JSON.parse_string(loader.CapturePark()).Objects
	var before := existing.size()
	for y in rows:
		for x in columns:
			var point := Vector2i(x,y)
			var at := root.get_camera_3d().unproject_position(Vector3(x * 10 + 5,0,-y * 10 - 5))
			if not Rect2(40,40,1840,910).has_point(at): continue
			var balance: int = loader.ParkBalance
			if not await tile(point): return false
			var objects = JSON.parse_string(loader.CapturePark()).Objects
			if objects.size() == before:
				if loader.ParkBalance != balance:
					log_step("balance at rejected tile",str(balance),str(loader.ParkBalance))
				continue
			if objects.size() != before+1: return stop("one added attraction")
			var added = objects.filter(func(obj): return not existing.any(func(old): return old.TopLeft == obj.TopLeft))
			if added.size()!=1:return stop("one new object anchor")
			var item = added[0]
			log_step("polar placement",str(point),str(item))
			if int(item.TypeId) != type_id: return stop("selected " + str(type_id))
			if not item.Queue.is_empty():
				if not await polar_connect(cursor,item,path_y): return false
			await frames(12)
			log_step("connected",str(type_id),loader.get_node("visitors").Describe())
			return true
	if optional:
		await key(KEY_ESCAPE)
		log_step("optional attraction has no free space",str(type_id))
		return true
	return stop("buildable polar tile for " + str(type_id))

func polar_connect(cursor, item: Dictionary, path_y: int) -> bool:
	var start := Vector2i(item.Queue[0].Y, item.Queue[0].X-4)
	var side := signi(start.y - path_y)
	for point in [Vector2i(start.x,path_y+side),Vector2i(start.x,path_y)]:
		if cursor.get("_tool")==5 and not await tile(point): return false
	if cursor.get("_tool")==5: return stop("polar queue reaches boardwalk")
	if cursor.get("_tool")==6:
		var exit_cell: Vector2i = cursor.ExitPathEnd()
		var end_world := Vector2i(exit_cell.y,exit_cell.x-4)
		# Snow Bounce has its exit on the opposite edge. Walk around
		# the three-cell footprint without crossing its queue.
		for dx in [2,-2,3,-3]:
			if cursor.get("_tool")!=6: break
			var bend := Vector2i(start.x+dx,end_world.y)
			var at := root.get_camera_3d().unproject_position(Vector3(bend.x * 10 + 5,0,-bend.y * 10 - 5))
			if not Rect2(40,40,1840,910).has_point(at): continue
			if not await tile(bend): return false
			if cursor.get("_tool")==6 and not await tile(Vector2i(bend.x,path_y)): return false
			if cursor.get("_tool")==6 and not await tile(Vector2i(start.x,path_y)): return false
	return cursor.get("_tool")==0 or stop("polar exit reaches boardwalk")

# From the paired mission 04 save after the lake promotion.
func play_director(m):
	var visitors = loader.get_node("visitors")
	if m.ChallengeStage(3) != 1 or m.ChallengeStage(20) != 4: return stop("director challenge history")
	if not await use(control("giz_attract"), "attractions"): return
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "laboratory"): return
	if not await use(control("ResearchStart"), "start"): return
	var projects: Tree = control("ResearchProjects")
	if not projects: return stop("project list")
	var selected
	for row in projects.get_root().get_children():
		if row.get_text(0) == "Canoe Dig It?": selected = row
	if not selected or not await choose_row(projects,selected): return stop("Canoe Dig It?")
	if not await use(control("ResearchConfirm"), "confirm project"): return
	if not await use(control("ResearchDone"), "leave lab"): return
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_D, 9)
	if not await use(label_button(["Path", "Chemin"]), "path"): return
	for pt in [Vector2i(57,26),Vector2i(60,26),Vector2i(61,26),Vector2i(62,26)]:
		if not await tile(pt): return
	if not await use(label_button(["Select", "Sélection"]), "select"): return
	await pan(KEY_Z,5)
	shot("57_east")
	print("POLAR_PROJECT walk ",JSON.parse_string(loader.CapturePark()).Paths)
	for i in 185:
		await frames(36)
		if visitors.ResearchDone(2113): break
		if i % 15 == 0: log_step("research","2113",str(JSON.parse_string(loader.CapturePark()).VisitorState.Research))
	if not visitors.ResearchDone(2113): return stop("kayak wheel completed")
	if not await save_checkpoint("O"): return
	await place_wheel()

func place_wheel():
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not await polar_buy(cursor, "Rides", ["kayak ferris wheel"], 2113, 26, [60,59,58,57], [31,32,30,33]): return
	if not await save_checkpoint("P"): return
	print("POLAR_PROJECT kayak wheel placed")
	quit(0)
