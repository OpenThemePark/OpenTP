# Space after Fantasy C. All construction, research, pricing and saving use ordinary UI.
extends "res://tools/test_world_fantasy_volume.gd"

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","cold","tubes"]:
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if loader.WorldKeys<5:return stop("Space earned")
	var before=book()
	if args[0]=="build":
		if not wallet(5,11,23,23,22) or before.Global!=8:return
		if not await verify_space():return
		if not await build_space():return
		if not await save_checkpoint("B"):return
	else:
		if not await resume_world("space","B"):return
		if book()!=before:return stop("preserve Space wallet")
		if not await check_live():return
		if args[0]=="tubes":
			if not await tubes():return
			if not await save_checkpoint("T"):return
	var after=book()
	survey()
	if not await return_to_islands():return
	if book()!=after or control("KeysOwned").text!=str(loader.WorldKeys)+" x":return stop("island wallet")
	shot("08_return")
	print("SPACE_",args[0].to_upper(),"_OK ",JSON.stringify(after))
	quit(0)

func state():
	return JSON.parse_string(loader.CapturePark())

func build_space()->bool:
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	for point in [Vector2i(47,21),Vector2i(47,ROAD),Vector2i(47,ROAD),Vector2i(36,ROAD),Vector2i(47,ROAD),Vector2i(59,ROAD)]:
		if not await world_tile(point):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	shot("01_road")
	print("SPACE_BOARD ",JSON.stringify(state().VisitorState.Research.World))
	if not await concentrate():return false
	for x in [46,51]:
		if not await staff_at("Researcher",Vector2i(x,ROAD)):return false
	for entry in [[3108,1500,37,"Crater Creature"],[3100,2500,43,"The Gravatron"],[3112,2500,49,"Rock 'n Roll"]]:
		wanted_title=entry[3]
		if not await add_ride(entry[0],entry[1],entry[2]):return false
		wanted_title=""
	if not await set_ride_prices():return false
	if not await open_gate(20):return false
	if not await staff_at("Mechanic",Vector2i(42,ROAD)):return false
	if not await staff_at("Researcher",Vector2i(54,ROAD),true):return false
	shot("02_gates")
	if not await until(func():return loader.WorldAdmissions>0 and state().VisitorState.Sales>0,5200,"paying customers in Space"):return false
	return await check_live()

func check_live()->bool:
	var start:int=loader.ParkTurn
	var s=state()
	if not park_visitors.GatesOpen or s.VisitorState.Sales<1 or loader.WorldAdmissions<1:return stop("active park")
	for id in [3108,3100,3112]:
		var rides=s.Objects.filter(func(o):return o.TypeId==id)
		if rides.size()!=1 or rides[0].Queue.is_empty():return stop("connected ride "+str(id))
	if not await until(func():return loader.ParkTurn>=start+100,500,"100 live turns"):return false
	if state().VisitorState.Sales<s.VisitorState.Sales:return stop("preserve sales")
	print("SPACE_ACTIVE ",start," ",loader.ParkTurn," sales ",state().VisitorState.Sales," guests ",loader.WorldAdmissions)
	shot("07_guests")
	return true

func research_only(category:int, target:int)->bool:
	if park_visitors.ResearchDone(target):return true
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"):return false
	var seen:={}
	while true:
		var board=state().VisitorState.Research.World
		var idx:=int(board.Selected[category])
		if idx<0:return stop("empty research category for "+str(target))
		var current=board.Pending[idx]
		print("SPACE_SELECT ",category," ",JSON.stringify(current))
		if current.ObjectId==target and current.get("Level",0)==0:break
		if seen.has(idx):return stop("unavailable project "+str(target))
		seen[idx]=true
		if not await use(control("WorldNext"+str(category)),"next project"):return false
	for i in 5:
		var slider:HSlider=control("WorldEffort"+str(i))
		if not slider:return stop("research slider "+str(i))
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.end.x-1 if i==category else rect.position.x+1,rect.get_center().y))
	var live=state().VisitorState.Research.World
	for i in 5:
		if live.Effort[i]!=(100 if i==category else 0):return stop("research allocation")
	if live.Pending[int(live.Selected[category])].ObjectId!=target:return stop("project changed")
	shot("project_"+str(target))
	if not await use(control("ResearchDone"),"research done"):return false
	var deadline:int=loader.ParkTurn+7000
	var last:=-1
	while loader.ParkTurn<deadline:
		await frames(1)
		if last==loader.ParkTurn:continue
		last=loader.ParkTurn
		if last%500==0:survey()
		if park_visitors.ResearchDone(target):
			print("SPACE_RESEARCHED ",target," ",last)
			return true
	return stop("research deadline "+str(target))

func tubes()->bool:
	for x in [38,56]:
		if not await staff_at("Researcher",Vector2i(x,ROAD),true):return false
	if not await research_only(0,3109):return false
	if not await open_researched([3109,3000,55,"Tubes Of Zob"]):return false
	shot("03_tubes")
	if not await research_only(4,3502):return false
	if state().Objects.any(func(o):return o.TypeId==3502):return stop("extra tube requires purchase")
	if not await world_tile(Vector2i(55,30)):return false
	await frames(10)
	var offer_button:Button=control("RideAddon3502")
	if not offer_button or offer_button.disabled or not "800" in offer_button.text:return stop("tube priced 800 after research")
	shot("04_addon")
	return await use(control("Done"),"close Tubes Of Zob")

# Space's eastern fence turns at y=33. Leave the exit spur in the estate.
func world_tile(point:Vector2i)->bool:
	if point==Vector2i(55,30):point.y=29
	return await super.world_tile(point)
