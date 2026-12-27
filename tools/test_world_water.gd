# World Jungle R, Splish Splash researched by normal play. Only UI input.
# Compare the two even lengths on either side of the strict >50 target.
extends "res://tools/test_world_kart_score.gd"

# After the three W rotations, the station's 2 and N markers lie at x=81.
const WATER_QUEUE_START := Vector2i(80,27)
const WATER_EXIT_APPROACH := Vector2i(80,26)
var water_length := 52

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["limit","build","cold"]:
		quit(2)
		return
	player = "OpenTP"
	out = args[-1]
	var cold := args[0]=="cold"
	if args[0]=="limit": water_length=50
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await resume_world("jungle","W" if cold else "R"): return
	var original: Dictionary=book()
	var balance:=int(loader.WorldTickets)
	if (int(original.Global)&4)!=(4 if cold else 0): return stop("start with the expected water ticket")
	if not cold and not await build_water(): return
	if not check_water(): return
	if not await await_review(2): return
	var won := not cold and water_length>50
	var expected:=original.duplicate(true)
	if won: expected.Global=float(int(original.Global)|4)
	if book()!=expected or loader.WorldTickets!=balance+int(won):
		return stop("one ticket above 50, none at 50 or after cold reload")
	shot("03_checked")
	if won and not await save_checkpoint("W"): return
	print("WORLD_WATER_",args[0].to_upper(),"_OK ",loader.ParkTurn," sections ",water_length," ",JSON.stringify(book()))
	quit(1 if failed else 0)

func water_strokes() -> Array:
	# The Jungle fence includes its 2x2 posts, even on the lit side of the
	# polygon. Stay clear of x=70 and take the extra turn above the station.
	var west := 124-water_length
	var corners:Array[Vector2i]=[Vector2i(82,23),Vector2i(80,23),Vector2i(80,21),
		Vector2i(88,21),Vector2i(88,5),Vector2i(west,5),Vector2i(west,3),
		Vector2i(90,3),Vector2i(90,29),Vector2i(82,29)]
	var result := []
	var last := Vector2i(82,25)
	var count := 2
	for goal in corners:
		while last!=goal:
			for i in 3:
				last+=(goal-last).sign()*2
				count+=1
				if last==goal: break
			result.append([last.x,last.y,count])
	return result

func water_probe(draft, point:Vector2i, label:String):
	var shade := []
	var map_cell:Vector2i=loader.ParkShadeOrigin+Vector2i(point.y,point.x)
	for off in [Vector2i.ZERO,Vector2i.DOWN,Vector2i.RIGHT,Vector2i.ONE]:
		shade.append(loader.ParkShadeAt(map_cell+off))
	var cam := root.get_camera_3d()
	var target:Vector3=loader.MapTileCentre(map_cell)
	var hovered:=root.gui_get_hovered_control()
	print("WORLD_WATER_PROBE ",label," section=",point," map=",map_cell," available=",draft.IsSectionAvailable(point.x,point.y),
		" shade=",shade," screen=",cam.unproject_position(target)," mouse=",root.get_mouse_position(),
		" ui=",str(hovered.get_path()) if hovered else "none"," camera=",cam.global_position,
		" last=",draft.LastSection," count=",draft.SectionCount," price=",draft.Price)

func build_water() -> bool:
	var start:=kart_state()
	if not park_visitors.ResearchDone(1160) or start.Objects.any(func(o):return o.TypeId==1160):
		return stop("Jungle R after water research, without a water station")
	for y in [26,27]:
		if not start.Paths.any(func(t):return local_grid(t)==Vector2i(78,y)): return stop("existing road for queue and exit")
	wanted_title="Splish Splash"
	if not await offer(5000,false): return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Splish Splash"): return stop("water catalogue")
	for i in 3: await key(KEY_W)
	if not await world_tile(Vector2i(82,27)): return false
	var draft=root.find_child("KartBuilder",true,false)
	if draft: print("WORLD_WATER_DRAFT ",draft.LastSection," ",draft.Price," ",draft.SectionCount)
	if not draft or draft.LastSection!=Vector2i(82,25) or draft.SectionCount!=2 or draft.Price!=5000:
		return stop("rotated water station with two included sections")
	for door in [WATER_QUEUE_START,WATER_EXIT_APPROACH]:
		if draft.IsSectionAvailable(door.x,door.y): return stop("keep water access clear "+str(door))
	# Record why the old turn failed. Never place anything on this square.
	water_probe(draft,Vector2i(70,5),"west fence")
	for spec in water_strokes():
		var point:=Vector2i(spec[0],spec[1])
		var prev:Vector2i=draft.LastSection
		var cell:=prev
		while cell!=point:
			cell+=(point-cell).sign()*2
			if not draft.IsSectionAvailable(cell.x,cell.y):
				water_probe(draft,cell,"reserved")
				return stop("blocked 2x2 water section "+str(cell)+" toward "+str(point))
		if not await world_tile(point):
			water_probe(draft,point,"camera")
			return false
		print("WORLD_WATER_STROKE ",point," ",draft.SectionCount," ",draft.LastSection," ",draft.Price)
		if draft.SectionCount!=spec[2] or draft.LastSection!=point or draft.Price!=5000+(spec[2]-2)*500:
			cell=prev
			while cell!=point:
				cell+=(point-cell).sign()*2
				water_probe(draft,cell,"rejected stroke")
			return stop("water stroke "+str(prev)+" to "+str(point)+" expected count "+str(spec[2]))
	if not draft.Complete or kart_state().Objects.size()!=start.Objects.size(): return stop("uncommitted water preview")
	await key(KEY_BACKSPACE)
	if draft.Complete or draft.SectionCount!=water_length-1: return stop("open water circuit again")
	if not await world_tile(Vector2i(82,29)): return false
	if not draft.Complete: return stop("closed water circuit")
	shot("01_water_draft")
	if not await press_and_check("TrackBuild",5000+(water_length-2)*500): return false
	if cursor.get("_tool")!=5: return stop("new water queue")
	if not await world_tile(Vector2i(78,27)): return false
	if cursor.get("_tool")==6:
		if not await world_tile(Vector2i(78,26)): return false
	if cursor.get("_tool")!=0: return stop("queue and exit connected")
	await frames(30)
	var state:=kart_state()
	if state.Objects.size()!=start.Objects.size()+1: return stop("one new ride")
	for p in start.Paths:
		if not state.Paths.has(p): return stop("path lost under the water track")
	shot("02_water_built")
	return true

func check_water() -> bool:
	var data:=kart_state()
	var objects:Array=data.Objects.filter(func(o):return o.TypeId==1160)
	if objects.size()!=1: return stop("one Splish Splash")
	var site=objects[0]
	print("WORLD_WATER_PLACED ",site.Angle," ",local_grid(site.TopLeft)," ",site.get("Queue",[])," ",site.get("Exit")," ",site.get("Circuit",[]).size())
	if site.Angle!=90 or local_grid(site.TopLeft)!=Vector2i(81,28) or site.get("Circuit",[]).size()!=water_length:
		return stop("saved water origin, heading and length")
	if site.QueueOpen or site.Queue.size()!=2 or local_grid(site.Queue[0])!=WATER_QUEUE_START or local_grid(site.Exit)!=WATER_EXIT_APPROACH+Vector2i.RIGHT:
		return stop("saved water queue and exit")
	var ordered:Array[Vector2i]=[Vector2i(82,27),Vector2i(82,25)]
	for spec in water_strokes():
		var goal:=Vector2i(spec[0],spec[1])
		while ordered[-1]!=goal:
			ordered.append(ordered[-1]+(goal-ordered[-1]).sign()*2)
	for i in ordered.size():
		if ordered[i]!=Vector2i(site.Circuit[i].X,site.Circuit[i].Y): return stop("water section "+str(i))
	var entries:Array=data.VisitorState.Rides.filter(func(r):return r.TypeId==1160)
	if entries.size()!=1: return stop("World water RSE")
	var pool=data.VisitorState.get("Bumpers")
	if not pool: return stop("World water BUMP")
	var links:Array=pool.Bindings.filter(func(b):return b.TypeId==1160 and b.VisitorRide==entries[0].Ride.Id)
	if links.size()!=1 or links[0].AnchorX!=site.TopLeft.X or links[0].AnchorY!=site.TopLeft.Y: return stop("water BUMP binding")
	var arenas:Array=pool.World.Rides.filter(func(r):return r.Index==links[0].Index and r.Type==-5)
	if arenas.size()!=1 or arenas[0].Track.Path!=site.Circuit: return stop("water BUMP route")
	print("WORLD_WATER_BINDING ",links[0].Index," ",entries[0].Ride.Id," ",arenas[0].Track.Station)
	return true
