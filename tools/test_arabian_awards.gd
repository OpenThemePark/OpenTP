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

	await frames(120)
	if m.Number!=17 or m.SharesOwned!=10900 or not m.HasAward(5):return stop("finale")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not m.HasAward(3):
		for repeat in 18:
			if not await use(control("giz_attract"),"attractions"):return
			if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return
			if not await use(control("Features"),"features"):return
			await frames(8)
			var tree=root.find_children("*","Tree",true,false).filter(func(n):return n.is_visible_in_tree())[0]
			var selected: TreeItem
			for row in tree.get_root().get_children():
				print("ARABIAN FEATURE ",row.get_text(0)," ",row.get_text(1))
				if "small tree" in row.get_text(0).to_lower():selected=row
			if not selected or not await choose_row(tree,selected):return stop("palms")
			var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
			if buy.size()!=1 or not await use(buy[0],"buy palm"):return stop("palm button")
			var base=JSON.parse_string(loader.CapturePark()).Objects.size()
			for y in range(25,21,-1):
				for x in [45,46,48,49,44,50,51,43,52,42,53,41,54]:
					if not await tile(Vector2i(x,y)):return
					var state=JSON.parse_string(loader.CapturePark())
					if state.Objects.size()>base:
						print("PALM ",state.Objects.size()," ",state.Objects[-1]," ",loader.ParkTurn)
						break
				if JSON.parse_string(loader.CapturePark()).Objects.size()>base:break
			if not await use(label_button(["Select","Sélection"]),"select"):return
			await frames(255)
			if m.HasAward(3):break
		if not m.HasAward(3):return stop("decoration")
		if not await save_checkpoint("H"):return
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"awards"):return
	await frames(15)
	shot("127_awards")
	var panel: Control=control("AwardPanel")
	if not panel or m.Awards!=2:return stop("two awards")
	for title in ["Most Decoration","Best Staff Training"]:
		var labels=root.find_children("*","Label",true,false).filter(func(label):return label.is_visible_in_tree() and label.text==title)
		if labels.size()!=1:return stop(title)
		var badge:TextureRect=labels[0].get_parent().get_child(1)
		if not badge.texture or not badge.is_visible_in_tree() or badge.size.y<=0:return stop("missing badge "+title)
		if not panel.get_global_rect().encloses(badge.get_global_rect()):return stop("clipped badge "+title)
	print("ARABIAN_AWARDS ",m.Awards)
	quit(0)
