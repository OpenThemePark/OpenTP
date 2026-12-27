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
	if m.Number!=17:return stop("saved Arabian")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	var staff=loader.get_node("park_staff")
	for role in ["Guard","Researcher"]:
		var count=staff.get_child_count()
		if not await hire_at(role,Vector2i(44,26)):return
		await frames(6)
		if staff.get_child_count()!=count+1:return stop("placement "+role)
		var worker=staff.get_child(count)
		var by_view:={}
		var first:=185 if role=="Guard" else 60
		var reached:=false
		for i in 600:
			await frames(1)
			if not worker.is_visible_in_tree() and role=="Researcher":
				reached=true
				break
			if worker.AnimationId!=1:continue
			var index:int=worker.FrameIndex-first
			if index<0 or index>=40:return stop("native walk range "+role)
			var direction:=floori(float(index)/8.0)
			if not by_view.has(direction):by_view[direction]={}
			var pixels=worker.get_child(0).material_override.albedo_texture.get_image().get_data()
			by_view[direction][hash(pixels)]=true
			if role=="Guard" and by_view[direction].size()==8:break
		print("HIRE_WALK ",role," ",by_view.values().map(func(v):return v.size())," inside ",reached)
		if not by_view.values().any(func(v):return v.size()>=3):return stop("distinct steps "+role)
		if role=="Researcher" and not reached:return stop("researcher entered lab")
		shot("walk_"+role)
	print("STAFF_WALK done")
	quit(0)
