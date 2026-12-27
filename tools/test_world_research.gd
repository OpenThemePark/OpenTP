# World, fresh Jungle profile. No staff, park or project writes from the test.
extends "res://tools/test_world_keys.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() not in [1,2] or (args.size()==2 and args[0]!="cold"):
		quit(2)
		return
	out = args[-1]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await enter_park("jungle"): return
	if args.size()==2:
		await resume_project()
		return
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"path"): return
	for point in [Vector2i(47,21),Vector2i(47,ROAD),Vector2i(47,ROAD),Vector2i(36,ROAD)]:
		if not await world_tile(point): return
	if not await use(label_button(["Select","Sélection"]),"select"): return
	if loader.HasResearchRoom(): return stop("World without an Inc lab")
	if not await use(control("giz_staff"),"staff"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"hire"): return
	if not await use(control("Researcher"),"World scientist"): return
	var candidates: Tree = control("Candidates")
	if not candidates or not candidates.get_root() or not candidates.get_root().get_first_child():
		return stop("scientist candidates without a lab")
	var candidate := candidates.get_root().get_first_child()
	var wage := candidate.get_text(1).to_int()
	if not await choose_row(candidates,candidate): return
	shot("01_scientist")
	if not await use(control("Hire"),"hire scientist"): return
	if not await world_tile(Vector2i(45,ROAD)): return
	await frames(10)
	var saved = JSON.parse_string(loader.CapturePark())
	if saved.Staff.size()!=1 or saved.Staff[0].Role!="Researcher" or not saved.Staff[0].has("WorldGrade"):
		return stop("one scientist with a persistent World grade")
	var grade := int(saved.Staff[0].WorldGrade)
	if grade<1 or grade>3 or wage!=int(saved.Staff[0].MonthlyWage) or wage!=[4,5,6,8,12][grade]*35:
		return stop("Jungle grade 1..3 and SAM monthly wage")
	print("WORLD_SCIENTIST ",grade," ",wage," ",park_visitors.Describe())
	shot("02_scientist_in_park")
	if not await use(control("giz_attract"),"attractions"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"): return
	var active = research_state()
	if not active.has("World") or active.Rate!=85 or active.World.Effort!=[100.0,15.0,30.0,15.0,10.0]:
		return stop("five native World category weights")
	var expected_ids := [1106,1212,1304,1400,1100]
	for c in 5:
		if not control("WorldProject"+str(c)) or active.World.Selected[c]<0 or current_project(active,c).ObjectId!=expected_ids[c]:
			print("WORLD_INITIAL ",active.World)
			return stop("initial Jungle project "+str(c))
	if current_project(active,0).Goal!=550 or current_project(active,4).Level!=1 or current_project(active,4).Goal!=250:
		return stop("Sun God and Belly Bounce tier two")
	var next_turn := (int(loader.ParkTurn/20)+1)*20
	while loader.ParkTurn<next_turn: await frames(1)
	var advanced = research_state()
	for c in 5:
		var difference := float(current_project(advanced,c).Progress)-float(current_project(active,c).Progress)
		var gain := float(active.World.Effort[c])/170.0*(grade+2)*85*0.01
		if absf(difference-gain)>0.0001 or advanced.Paid!=0:
			return stop("weighted 20-turn World contribution "+str(c))
	print("WORLD_PROGRESS ",loader.ParkTurn," ",advanced.World.Effort)
	shot("03_five_projects")
	if not await use(control("WorldNext0"),"next ride project"): return
	var switched = research_state()
	if current_project(switched,0).ObjectId!=1108: return stop("next eligible project")
	if not await use(control("WorldPrev0"),"resume Sun God"): return
	var resumed = research_state()
	if current_project(resumed,0).ObjectId!=1106 or current_project(resumed,0).Progress<current_project(advanced,0).Progress:
		return stop("resume work on Sun God")
	for c in 4:
		if not await set_effort(c,false): return
	if not await set_effort(4,true): return
	if not await until(func():return park_visitors.ProjectPercent(4)>=90,4800,"Belly Bounce 90 percent"): return
	if not await until(func():return park_visitors.ProjectPercent(4)<90,900,"next upgrade"): return
	var upgraded = research_state()
	if not upgraded.has("Upgrades") or upgraded.Upgrades.size()!=1 or upgraded.Upgrades[0].ObjectId!=1100 or upgraded.Upgrades[0].Level!=1:
		return stop("Belly Bounce research ceiling")
	if current_project(upgraded,4).ObjectId!=1101:
		return stop("following upgrade after completion")
	print("WORLD_UPGRADE_OK ",loader.ParkTurn," ",upgraded.Upgrades)
	shot("04_upgrade")
	if not await set_effort(4,false): return
	if not await set_effort(0,true): return
	if not await until(func():return park_visitors.ProjectPercent(0)>=10,1600,"at least 10% complete"): return
	shot("05_project")
	if not await use(control("ResearchDone"),"leave research"): return
	if not await save_checkpoint("R"): return
	if not await until(func():return park_visitors.ResearchDone(1106),12000,"complete Sun God"): return
	if not await offer(1500,false): return
	shot("06_researched_ride")
	var research = JSON.parse_string(loader.CapturePark()).VisitorState.Research
	if research.Done.size()!=1 or research.Done[0]!=1106 or current_project(research,0).ObjectId!=1108 or research.Paid!=0:
		return stop("finished only the selected World project")
	print("WORLD_RESEARCH_OK ",grade," ",wage," ",loader.ParkTurn," ",research.Done)
	quit(0)

func research_state():
	return JSON.parse_string(loader.CapturePark()).VisitorState.Research

func current_project(research,c:int):
	return research.World.Pending[int(research.World.Selected[c])]

func set_effort(c:int,high:bool) -> bool:
	var slider: HSlider = control("WorldEffort"+str(c))
	if not slider: return stop("category slider "+str(c))
	var bounds := slider.get_global_rect()
	await click(Vector2(bounds.end.x-1 if high else bounds.position.x+1,bounds.get_center().y))
	return research_state().World.Effort[c]==(100 if high else 0) or stop("category effort "+str(c))

func resume_project():
	var folder := "user://saves/OpenTP/jungle/"
	var disk
	for name in DirAccess.get_files_at(folder):
		if name.ends_with("R.otpsave"):
			disk = JSON.parse_string(FileAccess.get_file_as_string(folder+name))
	if disk == null or disk.Staff.size()!=1: return stop("R checkpoint with one scientist")
	var saved = disk.VisitorState.Research
	if not saved.has("World") or current_project(saved,0).ObjectId!=1106: return stop("unfinished project in R")
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]): await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load research"): return
	await frames(8)
	var list: Tree = control("Saves")
	if not list or list.get_root().get_child_count()!=1: return stop("R as only save")
	if not await choose_row(list,list.get_root().get_first_child()): return
	if not await use(control("Okay"),"confirm load"): return
	if not await until(func():return loader.CurrentLevel=="jungle" and loader.ParkTurn>=disk.Turn,360,"restored turn"): return
	park_visitors = loader.get_node_or_null("visitors")
	var now = JSON.parse_string(loader.CapturePark())
	if not park_visitors or now.Staff.size()!=1: return stop("one scientist after loading R")
	for field in ["WorldGrade","MonthlyWage","Role"]:
		if now.Staff[0].get(field)!=disk.Staff[0][field]: return stop("restored "+field)
	var project = now.VisitorState.Research
	var elapsed := floori(loader.ParkTurn/20.0)-floori(disk.Turn/20.0)
	var gain: float = (2+disk.Staff[0].WorldGrade)*saved.Rate*0.01
	var expected: float = current_project(saved,0).Progress+elapsed*gain
	if project.Rate!=saved.Rate or project.Paid!=0 or not project.has("World") or current_project(project,0).ObjectId!=1106 or absf(current_project(project,0).Progress-expected)>0.0001:
		print("RESEARCH_RESTORE ",saved," expected ",expected," actual ",project)
		return stop("research progress on reload")
	if project.World.Effort!=saved.World.Effort or project.Upgrades!=saved.Upgrades or project.World.Selected!=saved.World.Selected:
		return stop("selectors, effort and tier after restart")
	for c in range(1,5):
		if current_project(saved,c)!=current_project(project,c): return stop("paused category "+str(c))
	if not await until(func():return park_visitors.ResearchDone(1106),12000,"finish saved project"): return
	if not await offer(1500,false): return
	shot("05_cold_sun_god")
	print("WORLD_RESEARCH_COLD_OK ",disk.Turn," ",loader.ParkTurn," ",disk.Staff[0].WorldGrade," ",current_project(project,0).Progress)
	quit(0)
