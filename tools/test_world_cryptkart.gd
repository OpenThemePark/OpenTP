# Disposable copy of the real Halloween profile, including the 2160 and its Ogre.
extends "res://tools/test_world_ooze.gd"

const CRYPT := [[2500,2150,1250,Vector2i(61,21),Vector2i(57,16),6],[2501,2150,900,Vector2i(61,21),Vector2i(61,16),8]]
const KART_STROKES := [[55,20,4],[55,16,6],[65,16,11],[65,20,13],[63,20,14]]

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=4 or args[0] not in ["build","cold","attach","verify","race"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var stage:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if not await resume_world("hallow",args[1]):return
	if stage=="build" and not await construct_crypt():return
	if not check_extras(2 if stage in ["verify","race"] else 0):return
	if stage=="race" and not await watch_crypt():return
	if stage=="attach":
		if not park_visitors.ResearchDone(2500) or not park_visitors.ResearchDone(2501):
			if not await research_extras():return
		for i in 2:
			if not await buy_extra(CRYPT[i],i):return
	if stage in ["build","attach"]:
		if not await save_checkpoint(args[2]):return
	shot("crypt_"+stage)
	print("CRYPT_",stage.to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(1 if failed else 0)

func construct_crypt() -> bool:
	var start=read_jungle_state()
	if not park_visitors.ResearchDone(2150) or start.Objects.any(func(o):return o.TypeId==2150):
		return stop("researched CryptKarts, no previous station")
	for x in [60,61]:
		if not start.Paths.any(func(t):return local_grid(t)==Vector2i(x,24)):return stop("existing road")
	wanted_title="CryptKarts"
	if not await offer(4000,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy CryptKarts"):return stop("CryptKarts catalogue")
	for i in 2:await key(KEY_W)
	if not await world_tile(Vector2i(61,21)):return false
	var draft=root.find_child("KartBuilder",true,false)
	if draft:print("CRYPT_STATION ",draft.LastSection," count ",draft.SectionCount," price ",draft.Price)
	if not draft or draft.LastSection!=Vector2i(59,20) or draft.SectionCount!=2 or draft.Price!=4000:
		return stop("180 degree CryptKarts station")
	for stroke in KART_STROKES:
		var goal:=Vector2i(stroke[0],stroke[1])
		var pos:Vector2i=draft.LastSection
		while pos!=goal:
			pos+=(goal-pos).sign()*2
			if not draft.IsSectionAvailable(pos.x,pos.y):return stop("blocked section "+str(pos))
		if not await world_tile(goal):return false
		print("CRYPT_STROKE ",goal," ",draft.LastSection," ",draft.SectionCount," ",draft.Price)
		if draft.SectionCount!=stroke[2] or draft.LastSection!=goal or draft.Price!=4000+400*(stroke[2]-2):
			return stop("stroke or price "+str(goal))
	if not draft.Complete or read_jungle_state().Objects.size()!=start.Objects.size():return stop("uncommitted route")
	shot("01_crypt")
	if not await press_and_check("TrackBuild",8800):return false
	print("CRYPT_CONNECTION ",cursor.get("_tool")," ",cursor.ExitPathEnd()," ",read_jungle_state().Objects.filter(func(o):return o.TypeId==2150))
	if cursor.get("_tool")==5:
		if not await world_tile(Vector2i(61,24)):return false
	if cursor.get("_tool")==6:
		if not await world_tile(Vector2i(60,24)):return false
	if cursor.get("_tool")!=0:return stop("queue and exit connected")
	await frames(32)
	for poll in 60:
		var check:=read_jungle_state()
		var refs:Array=check.VisitorState.Bumpers.Bindings.filter(func(b):return b.TypeId==2150)
		var rides:Array=check.VisitorState.Rides.filter(func(r):return r.TypeId==2150)
		if poll%5==0 or not refs.is_empty():print("CRYPT_WAIT ",loader.ParkTurn," ",refs," visitor ",rides.map(func(r):return [r.Ride.Id,r.Ride.Queue,r.Ride.Customers]))
		if not refs.is_empty():break
		await frames(24)
	var state:=read_jungle_state()
	if state.Objects.size()!=start.Objects.size()+1:return stop("one new ride")
	for p in start.Paths:
		if not state.Paths.has(p):return stop("preserve streets")
	return true

func check_extras(count:int) -> bool:
	var state:=read_jungle_state()
	if state.Objects.any(func(o):return o.TypeId in [2500,2501,2502]):return stop("no independent accessories")
	var boats=state.Objects.filter(func(o):return o.TypeId==2160)
	if boats.size()!=1 or boats[0].get("TrackAddons",[]).size()!=1 or boats[0].TrackAddons[0].TypeId!=2502:return stop("Ogre intact")
	var sites=state.Objects.filter(func(o):return o.TypeId==2150)
	if sites.size()!=1:return stop("one CryptKarts")
	var site=sites[0]
	print("CRYPT_MAP ",site.TopLeft," ",site.Angle," ",site.Queue," ",site.Exit," ",site.get("TrackAddons",[]))
	if site.Angle!=180 or local_grid(site.TopLeft)!=Vector2i(62,22) or site.get("Circuit",[]).size()!=14:
		return stop("saved kart orientation and route")
	if site.QueueOpen or site.Queue.size()!=1 or local_grid(site.Queue[0])!=Vector2i(61,23) or local_grid(site.Exit)!=Vector2i(60,22):
		return stop("saved kart queue and exit")
	var ordered:Array[Vector2i]=[Vector2i(61,20),Vector2i(59,20)]
	for spec in KART_STROKES:
		var goal:=Vector2i(spec[0],spec[1])
		while ordered[-1]!=goal:ordered.append(ordered[-1]+(goal-ordered[-1]).sign()*2)
	for i in ordered.size():
		if ordered[i]!=Vector2i(site.Circuit[i].X,site.Circuit[i].Y):return stop("kart section "+str(i))
	var entries:Array=state.VisitorState.Rides.filter(func(r):return r.TypeId==2150)
	if entries.size()!=1:return stop("CryptKarts RSE")
	# GoKarts.RSE reads the initial capacity from variable 2 at word 40.
	# An immediately connected station never went through the closed state.
	var capacity:int=int(entries[0].Script.Machine.Variables[2])
	print("CRYPT_OCCUPANCY ",capacity," customers ",entries[0].Ride.Customers," queue ",entries[0].Ride.Queue)
	if capacity!=4:return stop("initial CryptKarts capacity from SAM")
	var pool=state.VisitorState.get("Bumpers")
	if not pool:return stop("no BUMP")
	var links:Array=pool.Bindings.filter(func(b):return b.TypeId==2150 and b.VisitorRide==entries[0].Ride.Id)
	if links.size()!=1 or links[0].AnchorX!=site.TopLeft.X or links[0].AnchorY!=site.TopLeft.Y:return stop("kart binding")
	var arenas:Array=pool.World.Rides.filter(func(r):return r.Index==links[0].Index and r.Type==-4)
	if arenas.size()!=1 or arenas[0].Track.Path!=site.Circuit:return stop("kart BUMP route")
	var items=site.get("TrackAddons",[])
	if items.size()!=count:return stop("attached count")
	for i in count:
		if items[i].TypeId!=CRYPT[i][0] or items[i].Section!=CRYPT[i][5]:return stop("wrong attachment")
	var routes=loader.find_children("Circuit","Node3D",true,false).filter(func(n):return n.get_child_count()==12)
	if routes.size()!=1:return stop("one kart layout")
	for i in 12:
		if routes[0].get_child(i).visible==(i>=4 and i<4+2*count):return stop("ordinary section visibility")
	print("CRYPT_CHECK ",site.TypeId," ",site.Angle," ",links[0].Index," ",site.Circuit.size()," ",items)
	return true
func research_extras() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"):return false
	for c in [4,0]:
		var slider:HSlider=control("WorldEffort"+str(c))
		if not slider: return stop("World effort "+str(c))
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.end.x-1 if c==4 else rect.position.x+1,rect.get_center().y))
	for item in CRYPT:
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


# Only observe live vehicles. Check the flat interior at each model's centre,
# away from the seams, inclines and high edges of the road.
func watch_crypt() -> bool:
	var routes:=loader.find_children("Circuit","Node3D",true,false).filter(func(n):return n.get_child_count()==12)
	if routes.size()!=1:return stop("unique CryptKarts circuit")
	var station:Node3D=routes[0].get_parent()
	var bases:={2150:station.global_position.y}
	for obj in station.get_children():
		var id:int=obj.get_meta("world_track_addon",0)
		if id in [2500,2501]:bases[id]=obj.global_position.y
	if bases.size()!=3:return stop("missing CryptKarts models")
	var arena:=loader.get_node_or_null("bumpers") as Node3D
	if not arena:return stop("no BUMP pool")
	var observed:={}
	var last_print:int=int(loader.ParkTurn)-301
	var until_tick:=int(loader.ParkTurn)+5000
	while loader.ParkTurn<until_tick:
		await process_frame
		if loader.ParkTurn-last_print>=300:
			last_print=loader.ParkTurn
			var sample=read_jungle_state().VisitorState.Rides.filter(func(r):return r.TypeId==2150)[0]
			print("CRYPT_OBSERVE ",last_print," clients ",sample.Ride.Customers," queue ",sample.Ride.Queue," running ",sample.Script.Machine.Variables[9]," decks ",observed)
		for model in arena.get_children():
			if not model is Node3D or model.get_child_count()==0 or not model.is_visible_in_tree():continue
			var file:=str(model.get_child(0).get_meta("dbg_model","")).to_lower()
			if not file.begins_with("gk_"):continue
			var p:Vector3=model.global_position
			if not p.is_finite():return stop("bad transform "+file)
			for spec in [[2150,610,210,2.439],[2500,590,170,2.439],[2501,630,170,8.019]]:
				if observed.has(spec[0]) or absf(p.x-spec[1])>5.0 or absf(p.z+spec[2])>2.9:continue
				var deck:float=p.y-bases[spec[0]]
				print("CRYPT_DECK ",spec[0]," ",file," ",p," relative ",deck," vs ",spec[3])
				if absf(deck-spec[3])>0.04:return stop("deck "+str(spec[0]))
				observed[spec[0]]=true
		if observed.size()==3:
			for i in 200:
				var entry=read_jungle_state().VisitorState.Rides.filter(func(r):return r.TypeId==2150)[0]
				if entry.Ride.Customers>0:
					print("CRYPT_SERVED ",loader.ParkTurn," ",entry.Ride.Customers," takings ",entry.Ride.Takings)
					return true
				await frames(24)
			return stop("CryptKarts customer through exit")
	return stop("missing passages "+str(observed))
