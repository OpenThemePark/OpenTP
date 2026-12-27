# World, continued from save P of test_world_volume.gd. No park writes outside UI.
extends "res://tools/test_world_volume.gd"

const JUNGLE_MORE := [
	[1106,1500,62,"Sun God"], [1108,750,69,"Mayan Spinner"],
	[1109,1000,32,"Mumbo"], [1113,4000,75,"Tom Tom Twister"],
]
const HALLOW_MORE := [
	[2100,1250,32,"Hocus Pocus"], [2110,500,22,"Brain Buster"],
	[2113,2500,15,"Devils Disc"], [2117,2750,8,"Ghost Ship"],
	[2118,1200,61,"Rat Race"],
]
var wanted_title := ""
var prior_book:Dictionary={}

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["expand","crowd","autumn","festival","cheer","costumes"]:
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if args[0]=="expand":
		if not wallet(2,3,17,17,0): return
		if not await resume_world("jungle","P"): return
		if not await develop(JUNGLE_MORE,[36,31,59,78]): return
		if not await checkpoint_volume("expand","D"): return
	elif args[0]=="autumn":
		if not await resume_world("hallow","K"): return
		for x in [44,52]:
			if not await staff_at("Mechanic",Vector2i(x,ROAD)): return
		if not await develop(HALLOW_MORE,[59,64,36,6]): return
		if not await checkpoint_volume("autumn","N"): return
	elif args[0] in ["cheer","costumes"]:
		var jungle:=args[0]=="cheer"
		if not await resume_world("jungle" if jungle else "hallow","D" if jungle else "N"): return
		if not await hire_team("Handyman",[38,56,70] if jungle else [19,38,53]): return
		if not await cheer_team([37,44,49,56,62,69,75,32,40,47,51,54,34,65,72,43] if jungle else [37,44,49,56,32,22,15,8,61,40,47,51,54,34,17,12]): return
		if not await monitor(3 if jungle else 0,7900,0 if jungle else 23): return
		if not await checkpoint_volume(args[0],"E" if jungle else "O"): return
	elif args[0]=="crowd":
		if not await resume_world("jungle","D"): return
		if not await cheer_team([37,44,49,56,62,69,75,32]): return
		if not await monitor(3,6600): return
		if not await checkpoint_volume("crowd","E"): return
	else:
		if not await resume_world("hallow","N"): return
		if not await cheer_team([37,44,49,56,32,22,15,8,61]): return
		if not await monitor(0,7200,23): return
		if not await checkpoint_volume("festival","O"): return
	quit(0)

func resume_world(level:String,suffix:String) -> bool:
	prior_book=book()
	var folder = "user://saves/OpenTP/"+level+"/"
	var disk
	var stem := ""
	for file in DirAccess.get_files_at(folder):
		if file.ends_with(suffix+".otpsave"):
			stem=file.get_basename()
			disk=JSON.parse_string(FileAccess.get_file_as_string(folder+file))
	if not disk or disk.Level!=level: return stop("park save "+suffix)
	if not await enter_park(level): return false
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]): await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load "+suffix): return false
	await frames(8)
	var tree:Tree=control("Saves")
	if not tree or not tree.get_root(): return stop("list of saves")
	var selected:TreeItem
	for row in tree.get_root().get_children():
		print("WORLD_VOLUME_SLOT ",row.get_text(0))
		if row.get_text(0).begins_with(stem+"  —") and level in row.get_text(0).to_lower(): selected=row
	if not selected: return stop("saved park "+stem)
	# On returning from another island, the list can reopen scrolled down.
	# Bring a newer slot back into view using the same wheel as the player.
	for i in 48:
		if tree.get_item_area_rect(selected,0).get_center().y>=0:break
		var point:=tree.get_global_rect().get_center()
		var move:=InputEventMouseMotion.new()
		move.position=point
		root.push_input(move,true)
		for down in [true,false]:
			var wheel:=InputEventMouseButton.new()
			wheel.button_index=MOUSE_BUTTON_WHEEL_UP
			wheel.position=point
			wheel.pressed=down
			root.push_input(wheel,true)
			await frames(2)
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected): return false
	if not await use(control("Okay"),"confirm load"): return false
	if not await until(func():return loader.CurrentLevel==level and loader.ParkTurn>=disk.Turn,360,"restored turn"): return false
	await frames(24)
	park_visitors=loader.get_node_or_null("visitors")
	var controllers = root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))
	if not park_visitors or controllers.size()!=1: return stop("restored simulation and cursor")
	cursor=controllers[0]
	var state=JSON.parse_string(loader.CapturePark())
	if state.Objects.size()!=disk.Objects.size() or state.Staff.size()!=disk.Staff.size() or loader.WorldAdmissions<disk.VisitorState.WorldAdmissions:
		return stop("restored park state "+stem)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	survey()
	return true

func survey():
	report()
	var state = JSON.parse_string(loader.CapturePark())
	var visitors=state.VisitorState
	var people=visitors.Visitors.People
	var total := 0
	for p in people: total+=int(p.Happiness)
	print("WORLD_VOLUME_SAMPLE ",loader.ParkTurn," score ",park_visitors.Score," pop ",people.size()," happy_all ",float(total)/maxi(people.size(),1)," months ",visitors.get("WorldAdmissionMonths",[])," litter ",visitors.Visitors.Litter.size()," staff ",state.Staff.size()," projects ",visitors.Research.Done," cash ",loader.ParkBalance)

func lower_fares() -> bool:
	for centre in [Vector2i(49,30),Vector2i(55,30),Vector2i(43,30),Vector2i(37,30)]:
		if not await world_tile(centre): return false
		await frames(12)
		if control("Ride"): break
	for i in 4:
		var dialog=control("Ride")
		if not dialog: return stop("ride pricing dialog")
		var slider:HSlider=dialog.find_child("Price",true,false)
		if not slider: return stop("ride price control")
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.position.x+2,rect.get_center().y))
		if slider.value!=0: return stop("free initial rides after annual profit ticket")
		if i<3 and not await use(dialog.find_child("next",true,false),"next ride"): return false
	if not await use(control("Done"),"done"): return false
	var state=JSON.parse_string(loader.CapturePark())
	for ride in state.VisitorState.Rides:
		if ride.Ride.Price!=0: return stop("free admission to the initial rides")
	return true

func concentrate() -> bool:
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"): return false
	for i in range(1,5):
		var slider:HSlider=control("WorldEffort"+str(i))
		if not slider: return stop("category "+str(i))
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.position.x+1,rect.get_center().y))
	var research=JSON.parse_string(loader.CapturePark()).VisitorState.Research
	if research.World.Effort!=[100.0,0.0,0.0,0.0,0.0]: return stop("100 percent ride research")
	return await use(control("ResearchDone"),"research done")

func develop(more:Array,road:Array) -> bool:
	if not await lower_fares(): return false
	if not await concentrate(): return false
	for x in [42,45,48,50,53,56]:
		if not await staff_at("Researcher",Vector2i(x,ROAD),x!=42): return false
	if not await use(label_button(["Path","Chemin"]),"path"): return false
	for x in road:
		if not await world_tile(Vector2i(x,ROAD)): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	shot("03_extended")
	for ride in more:
		# Halloween starts with group 1 (2110). Group 2 becomes selectable
		# immediately, but the automatic cursor would skip 2100 until wrap.
		if loader.CurrentLevel=="hallow" and not park_visitors.ResearchDone(ride[0]):
			if not await focus_ride(ride[0]): return false
		var limit:int=loader.ParkTurn+3200
		while not park_visitors.ResearchDone(ride[0]):
			await frames(20)
			if loader.ParkTurn>limit:
				survey()
				return stop("ride research "+str(ride[0]))
		survey()
		wanted_title=ride[3]
		if not await add_ride(ride[0],ride[1],ride[2]): return false
		wanted_title=""
		shot("04_"+str(ride[0]))
	return true

# Halloween's western fence occupies y=33..34. Leave room for the exit paths.
func world_tile(point:Vector2i) -> bool:
	if loader.CurrentLevel=="hallow" and point.y==30 and point.x in [8,15,22] and not wanted_title.is_empty():
		point.y=29
	return await super.world_tile(point)

func offer(cost:int,tickets:bool) -> bool:
	if wanted_title.is_empty(): return await super.offer(cost,tickets)
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"): return false
	await frames(8)
	var trees=root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1: return stop("one catalogue")
	var tree:Tree=trees[0]
	var wanted:TreeItem
	for row in tree.get_root().get_children():
		print("WORLD_VOLUME_ROW ",row.get_text(0)," ",row.get_text(1))
		if row.get_text(0)==wanted_title and row.get_text(1).replace(",","").to_int()==cost: wanted=row
	if not wanted: return stop("researched "+wanted_title)
	await scroll_to_challenge(tree,wanted)
	return await choose_row(tree,wanted)

func monitor(goal:int,duration:int,required_local:int=0) -> bool:
	var until_turn:int=loader.ParkTurn+duration
	var last := -1
	var before:int=loader.WorldTickets
	while (loader.WorldKeys<goal or (loader.WorldLocalTickets&required_local)!=required_local) and loader.ParkTurn<until_turn:
		await frames(1)
		if loader.ParkTurn==last: continue
		last=loader.ParkTurn
		if loader.WorldTickets!=before:
			if last%100!=0 or loader.WorldTickets<before: return stop("review timing")
			before=loader.WorldTickets
			survey()
		elif last%500==0: survey()
	survey()
	return (loader.WorldKeys>=goal and (loader.WorldLocalTickets&required_local)==required_local) or stop("World keys "+str(goal)+" local "+str(required_local))

func checkpoint_volume(stage:String,suffix:String) -> bool:
	survey()
	var keys:int=loader.WorldKeys
	var tickets:int=loader.WorldTickets
	var original=book()
	if prior_book.is_empty() or original.Spent!=prior_book.Spent: return stop("no unrequested spending")
	for field in ["Jungle","Hallow","Fantasy","Space","Global","Secret"]:
		if (int(original[field]) & int(prior_book[field])) != int(prior_book[field]): return stop("preserve "+field+" tickets")
	if not await save_checkpoint(suffix): return false
	if not await return_to_islands(): return false
	var label:Label=control("KeysOwned")
	if not label or label.text!=str(keys)+" x" or book()!=original: return stop("keys restored in lobby")
	shot("05_islands_"+stage)
	if keys>=3:
		if not await enter_park("fantasy"): return false
		if loader.WorldKeys!=keys or loader.WorldTickets!=tickets or book()!=original: return stop("Fantasy opened with no debit")
	print("WORLD_VOLUME_",stage.to_upper(),"_OK ",JSON.stringify(original)," keys ",keys," tickets ",tickets," save ",suffix)
	return true

# Only mechanics and researchers carry a WorldGrade in current saves.
func cheer_team(spots:Array) -> bool:
	return await hire_team("Entertainer",spots)

func hire_team(role:String,spots:Array) -> bool:
	var start = JSON.parse_string(loader.CapturePark()).Staff.size()
	var hired := 0
	for x in spots:
		for attempt in 4:
			if not await use(control("giz_staff"),"staff"): return false
			if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"hire"): return false
			if not await use(control(role),role): return false
			var candidates:Tree=control("Candidates")
			if not candidates or not candidates.get_root() or not candidates.get_root().get_first_child():
				await key(KEY_ESCAPE)
				await frames(260)
				continue
			# Populate rebuilds the rows on a pool refresh but preserves the highlighted slot.
			var row := candidates.get_root().get_first_child()
			var slot: int = row.get_metadata(0)
			var candidate := row.get_text(0)
			var at := candidates.get_global_transform_with_canvas() * candidates.get_item_area_rect(row,0).get_center()
			if not candidates.get_global_rect().has_point(at): return stop("visible candidate")
			await click(at)
			var selected := candidates.get_selected()
			if not selected or selected.get_metadata(0)!=slot or selected.get_text(0)!=candidate:
				await key(KEY_ESCAPE)
				continue
			if not await use(control("Hire"),"hire "+role): return false
			if not await world_tile(Vector2i(x,ROAD)): return false
			await frames(10)
			hired+=1
			var roster=JSON.parse_string(loader.CapturePark()).Staff
			if roster.size()!=start+hired or roster[-1].Role!=role: return stop(role+" on path")
			print("WORLD_VOLUME_CHEER ",role," ",loader.ParkTurn," x ",x," hired ",hired)
			break
	return hired>0 or stop("World "+role)

func focus_ride(id:int) -> bool:
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"): return false
	for i in 20:
		var study=JSON.parse_string(loader.CapturePark()).VisitorState.Research.World
		if park_visitors.ResearchDone(id): break
		if study.Selected[0]<0: return stop("unfinished ride project "+str(id))
		if study.Pending[int(study.Selected[0])].ObjectId==id: break
		if not await use(control("WorldNext0"),"next ride project"): return false
	return await use(control("ResearchDone"),"research done")
