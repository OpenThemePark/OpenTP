# Fresh copy of inc16d G, then the newly created H as the sole Arabian save.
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

	if m.Number != 17:return stop("mission 17")
	var tracked:Array=park.Staff.filter(func(p):return p.has("Happiness") or p.has("Energy"))
	var cold:=tracked.size()==1
	if tracked.size()>1 or park.Staff.size()-tracked.size()!=11:return stop("11 unknown previous readings")
	var initial:Dictionary={}
	if cold:
		initial=tracked[0]
		if initial.Role!="Guard" or not initial.has("Energy") or not initial.has("Happiness") or not initial.has("Motivation"):return stop("complete guard checkpoint")
		print("EMPLOYEE_COLD ",park.Turn," ",initial.Name.replace("\n"," ")," ",initial.Happiness," ",initial.Energy," ",initial.Motivation)
	await frames(120)
	if not cold:
		for i in 4:await key(KEY_DOWN)
		await pan(KEY_Z,4)
		if not await hire_at("Guard",Vector2i(44,26)):return
		var just_hired=JSON.parse_string(loader.CapturePark())
		var newest:Array=just_hired.Staff.filter(func(p):return p.Role=="Guard")
		if newest.size()!=1 or just_hired.Staff.size()!=12:return stop("new guard hired")
		initial=newest[0]
		if not initial.has("Energy") or not initial.has("Happiness") or not initial.has("Motivation"):return stop("new guard readings")
		print("EMPLOYEE_HIRED ",just_hired.Turn," ",initial.Name.replace("\n"," ")," ",initial.Happiness," ",initial.Energy," ",initial.Motivation)
		await frames(160)
	var current_park=JSON.parse_string(loader.CapturePark())
	var team:Array=current_park.Staff.filter(func(p):return p.has("Happiness") or p.has("Energy"))
	if team.size()!=1 or team[0].Name!=initial.Name:return stop("old roster readings remain absent")
	var guard=team[0]
	if not guard.Energy<initial.Energy:return stop("energy spent on patrol")
	print("EMPLOYEE_PATROL ",current_park.Turn," ",guard.Happiness," ",guard.Energy," ",guard.Motivation)
	if not await use(control("giz_staff"),"Staff"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"all staff"):return
	if not await use(control("Guard"),"guards"):return
	await frames(6)
	var roster:Tree=control("Staff")
	if not roster or not roster.get_root() or roster.get_root().get_child_count()!=1:return stop("one guard on tab")
	if not await choose_row(roster,roster.get_root().get_first_child()):return
	await frames(6)
	if not await until(func():return card_values_match(initial.Name),60,"exact three condition readings"):return
	shot("employee_card")
	await key(KEY_ESCAPE)
	await frames(5)
	if not cold and not await save_checkpoint("H"):return
	print("EMPLOYEE_OK cold=",cold)
	quit(1 if failed else 0)

func card_values_match(name:String)->bool:
	var data=JSON.parse_string(loader.CapturePark())
	var guards:Array=data.Staff.filter(func(p):return p.Name==name)
	if guards.size()!=1:return false
	for field in ["Happiness","Energy","Motivation"]:
		var meter:Label=control("Staff"+field)
		if not meter or meter.text!=str(int(guards[0][field]))+" %":return false
	return true
