extends "res://tools/test_science_capacity.gd"

func play_expanded(m,_park):
	await frames(120)
	if m.Number!=14 or not m.Here or m.PromotionLevel!=5 or m.GoldenTickets!=4:return stop("Water investment")
	var visitors=loader.get_node("visitors")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	for x in [51,50,52]:
		if not await hire_at("Researcher",Vector2i(x,26)):return
		await frames(24)
	var titles=["Snowstorm","Iceblast","Octoplus Revolver","The Tentacle"]
	for i in titles.size():
		if not await use(control("giz_attract"),"attractions"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"):return
		if not await use(control("ResearchStart"),"start"):return
		var projects:Tree=control("ResearchProjects")
		var selected: TreeItem
		for row in projects.get_root().get_children():
			if row.get_text(0)==titles[i]:selected=row
		if not selected or not await choose_row(projects,selected):return stop(titles[i])
		var done=JSON.parse_string(loader.CapturePark()).VisitorState.Research.Done
		if not await use(control("ResearchConfirm"),"confirm project"):return
		if not await use(control("ResearchDone"),"leave lab"):return
		await frames(20)
		var planning=JSON.parse_string(loader.CapturePark()).VisitorState.Research
		print("WATER PROJECT ",titles[i]," ",planning.Teams)
		for j in 270:
			await frames(32)
			if j%30==0:print("WATER EFFORT ",titles[i]," ",visitors.ProjectPercent(0)," ",visitors.Describe().right(370))
			if JSON.parse_string(loader.CapturePark()).VisitorState.Research.Done.size()>done.size():break
		var current=JSON.parse_string(loader.CapturePark()).VisitorState.Research.Done
		if current.size()<=done.size():return stop("finish "+titles[i])
		print("WATER RESEARCHED ",titles[i]," ",current," ",visitors.Describe().left(85))
		if not await save_checkpoint(["F","G","H","I"][i]):return
	if not await use(control("giz_attract"),"attractions"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return
	await frames(14)
	shot("123_catalogue")
	var tabs=root.find_children("*","Button",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text in ["Features","Rides","Shops","Facilities","Showcase"])
	print("NEW TABS ",tabs.map(func(b):return [b.name,b.icon!=null]))
	if tabs.size()!=5 or not tabs.all(func(b):return b.icon!=null):return stop("all five tabs")
	var tree=root.find_children("*","Tree",true,false).filter(func(n):return n.is_visible_in_tree())[0]
	for row in tree.get_root().get_children():print("WATER OPTIONS ",row.get_text(0)," ",row.get_tooltip_text(0))
	print("WATER_RESEARCH opened")
	quit(0)
