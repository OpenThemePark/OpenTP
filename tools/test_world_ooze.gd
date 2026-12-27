# Disposable copy of Halloween R (hallow82g). Commands build -> cold,
# or build -> attach -> verify. Only the UI changes the park.
extends "res://tools/test_world_jungle_addons.gd"

const OOZE := [2502,2160,1000,Vector2i(24,19),Vector2i(30,21),12]
const STROKES := [[24,15,3],[30,15,6],[34,15,8],[34,21,11],[28,21,14],[24,21,16]]

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","cold","attach","verify"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var stage:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if not await resume_world("hallow","R" if stage=="build" else ("Y" if stage=="verify" else "X")):return
	if stage=="build":
		if not await construct_ooze():return
	if not check_extras(1 if stage=="verify" else 0):return
	if stage=="build" and not await save_checkpoint("X"):return
	if stage=="attach":
		if not await research_extras():return
		if not await buy_extra(OOZE,0):return
		if not await save_checkpoint("Y"):return
	shot("ooze_"+stage)
	print("WORLD_OOZE_OK ",stage," ",loader.ParkTurn)
	quit(1 if failed else 0)

func construct_ooze() -> bool:
	var start=read_jungle_state()
	if not park_visitors.ResearchDone(2160) or start.Objects.any(func(o):return o.TypeId==2160):
		return stop("researched Ooze Crooz on Halloween R")
	for y in [19,18]:
		if not start.Paths.any(func(t):return local_grid(t)==Vector2i(20,y)):return stop("existing road")
	wanted_title="Ooze Crooz"
	if not await offer(5000,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Ooze Crooz"):return stop("water catalogue")
	for i in 3:await key(KEY_W)
	if not await world_tile(Vector2i(24,19)):return false
	var draft=root.find_child("KartBuilder",true,false)
	if not draft or draft.LastSection!=Vector2i(24,17) or draft.SectionCount!=2 or draft.Price!=5000:
		return stop("rotated Halloween water station with two included sections")
	for stroke in STROKES:
		var goal:=Vector2i(stroke[0],stroke[1])
		var pos:Vector2i=draft.LastSection
		while pos!=goal:
			pos+=(goal-pos).sign()*2
			if not draft.IsSectionAvailable(pos.x,pos.y):return stop("blocked section "+str(pos))
		if not await world_tile(goal):return false
		print("WORLD_OOZE_STROKE ",goal," ",draft.LastSection," ",draft.SectionCount," ",draft.Price)
		if draft.SectionCount!=stroke[2] or draft.LastSection!=goal or draft.Price!=5000+500*(stroke[2]-2):
			return stop("stroke or price "+str(goal))
	if not draft.Complete or read_jungle_state().Objects.size()!=start.Objects.size():return stop("uncommitted route")
	shot("01_ooze")
	if not await press_and_check("TrackBuild",12000):return false
	if cursor.get("_tool")!=5:return stop("water queue")
	if not await world_tile(Vector2i(20,19)):return false
	if cursor.get("_tool")==6:
		if not await world_tile(Vector2i(20,18)):return false
	if cursor.get("_tool")!=0:return stop("queue and exit connected")
	await frames(32)
	var state:=read_jungle_state()
	if state.Objects.size()!=start.Objects.size()+1:return stop("one new ride")
	for p in start.Paths:
		if not state.Paths.has(p):return stop("preserve streets")
	return true

func check_extras(count:int) -> bool:
	var state:=read_jungle_state()
	if state.Objects.any(func(o):return o.TypeId==2502):return stop("no independent ogre")
	var sites=state.Objects.filter(func(o):return o.TypeId==2160)
	if sites.size()!=1:return stop("one Ooze Crooz")
	var site=sites[0]
	if site.Angle!=90 or local_grid(site.TopLeft)!=Vector2i(23,20) or site.get("Circuit",[]).size()!=16:
		return stop("saved Halloween station, orientation, route")
	if site.QueueOpen or site.Queue.size()!=2 or local_grid(site.Queue[0])!=Vector2i(22,19) or local_grid(site.Exit)!=Vector2i(23,18):
		return stop("saved water queue and exit")
	var ordered:Array[Vector2i]=[Vector2i(24,19),Vector2i(24,17)]
	for spec in STROKES:
		var goal:=Vector2i(spec[0],spec[1])
		while ordered[-1]!=goal:ordered.append(ordered[-1]+(goal-ordered[-1]).sign()*2)
	for i in ordered.size():
		if ordered[i]!=Vector2i(site.Circuit[i].X,site.Circuit[i].Y):return stop("water section "+str(i))
	var entries:Array=state.VisitorState.Rides.filter(func(r):return r.TypeId==2160)
	if entries.size()!=1:return stop("Halloween water RSE")
	var pool=state.VisitorState.get("Bumpers")
	if not pool:return stop("water BUMP")
	var links:Array=pool.Bindings.filter(func(b):return b.TypeId==2160 and b.VisitorRide==entries[0].Ride.Id)
	if links.size()!=1 or links[0].AnchorX!=site.TopLeft.X or links[0].AnchorY!=site.TopLeft.Y:return stop("water binding")
	var arenas:Array=pool.World.Rides.filter(func(r):return r.Index==links[0].Index and r.Type==-5)
	if arenas.size()!=1 or arenas[0].Track.Path!=site.Circuit:return stop("water BUMP route")
	var items=site.get("TrackAddons",[])
	if items.size()!=count or (count==1 and (items[0].TypeId!=2502 or items[0].Section!=12)):
		return stop("Halloween ogre on sections 12 and 13")
	var routes=loader.find_children("Circuit","Node3D",true,false).filter(func(n):return n.get_child_count()==14)
	if routes.size()!=1:return stop("one water layout")
	for i in 14:
		if routes[0].get_child(i).visible==(count==1 and i+2 in [12,13]):return stop("ordinary section visibility")
	print("WORLD_OOZE_CHECK ",site.TypeId," ",site.Angle," ",links[0].Index," ",site.Circuit.size()," ",items)
	return true

func research_extras() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"):return false
	for c in [4,0]:
		var slider:HSlider=control("WorldEffort"+str(c))
		if not slider: return stop("World effort "+str(c))
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.end.x-1 if c==4 else rect.position.x+1,rect.get_center().y))
	for item in [OOZE]:
		var id:int=item[0]
		if park_visitors.ResearchDone(id): continue
		var reached:=false
		for i in 64:
			var board=JSON.parse_string(loader.CapturePark()).VisitorState.Research.World
			var index:=int(board.Selected[4])
			if index<0: return stop("no eligible project")
			if board.Pending[index].ObjectId==id:
				reached=true
				break
			if not await use(control("WorldNext4"),"select "+str(id)):return false
		if not reached:return stop("unreachable track add-on "+str(id))
		shot(str(id)+"_research")
		if not await until(func():return park_visitors.ResearchDone(id),16000,"research "+str(id)):return false
		print("WORLD_EXTRA_DONE ",id," ",loader.ParkTurn)
	return await use(control("ResearchDone"),"leave research")

func press_and_check(name:String, cost:int) -> bool:
	var button: Button = control(name)
	if not button or button.disabled: return stop("active "+name)
	var at := button.get_global_rect().get_center()
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion,true)
	await frames(2)
	var before := int(loader.ParkBalance)
	for down in [true,false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = at
		event.global_position = at
		root.push_input(event,true)
	var amount := before-int(loader.ParkBalance)
	print("WORLD_KART_PRICE ",name," ",amount," ",cost," ",loader.ParkTurn)
	if amount!=cost: return stop("one charge during "+name)
	await frames(6)
	return true

func local_grid(tile:Dictionary) -> Vector2i:
	var p := Vector2i(tile.X,tile.Y)-Vector2i(loader.ParkShadeOrigin)
	return Vector2i(p.y,p.x)
