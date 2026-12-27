# Three fresh processes: place on the released 78, load + ride on 79,
# then reopen the new in-flight save. Only the ordinary park UI writes saves.
extends "res://tools/test_world_jurassic.gd"

const JURASSIC_PROGRAM := "E9FCB8CBA43C84041C61D26627E6EEA82D45B4C264E77E9A9B38DFEDD8F2C213"

func read_slot(letter:String) -> Dictionary:
	var path := "user://saves/OpenTP/jungle/New save%s.otpsave"%letter
	if not FileAccess.file_exists(path): return {}
	return JSON.parse_string(FileAccess.get_file_as_string(path))

func same_old_rides(earlier:Dictionary, current:Dictionary) -> bool:
	for ride in earlier.VisitorState.Rides:
		var matches: Array=current.VisitorState.Rides.filter(func(r):return r.Ride.Id==ride.Ride.Id)
		if matches.size()!=1 or matches[0].TypeId!=ride.TypeId or matches[0].Entrance!=ride.Entrance or matches[0].Path!=ride.Path:
			return stop("old ride, entrance and path preserved for id %d"%ride.Ride.Id)
	return true

func platform(data:Dictionary) -> Dictionary:
	var stations:Array=data.Objects.filter(func(o):return o.TypeId==1170)
	return stations[0] if stations.size()==1 else {}

func old_park(original:Dictionary,data:Dictionary) -> bool:
	if data.is_empty() or data.Level!="jungle":return stop("78 park Y")
	if data.VisitorState.Rides.any(func(r):return r.TypeId==1170) or data.VisitorState.Rides.size()!=original.VisitorState.Rides.size() or data.VisitorState.NextRide!=original.VisitorState.NextRide:
		return stop("78 placed station without controller or id allocation")
	if not same_old_rides(original,data):return false
	var site:=platform(data)
	if site.is_empty() or site.QueueOpen or site.Queue.size()!=3 or site.Angle!=0 or site.TopLeft.X!=23 or site.TopLeft.Y!=73:
		return stop("one completed 78 station at 73,19")
	# The Jungle save stores grid (x,z) as (z+4,x). Check the full
	# queue, its northern path and the three paths south of the exit.
	if site.Entrance.X!=23 or site.Entrance.Y!=74 or site.Exit.X!=25 or site.Exit.Y!=74:
		return stop("78 entrance and exit")
	for j in 3:
		if site.Queue[j].X!=22-j or site.Queue[j].Y!=74:return stop("78 queue north")
	for row in [19,26,27,28]:
		if not data.Paths.any(func(p):return p.X==row and p.Y==74):return stop("78 connections")
	print("WORLD_MIGRATION_SOURCE ",data.Turn," ",data.VisitorState.NextRide," ",site)
	return true

func registered(legacy:Dictionary,data:Dictionary) -> bool:
	if data.is_empty() or platform(legacy)!=platform(data) or data.Paths!=legacy.Paths:return stop("unchanged 78 station and paths")
	if not same_old_rides(legacy,data):return false
	var expected:int=legacy.VisitorState.NextRide
	var info:=tour(data)
	if info.is_empty() or info.Ride.Id!=expected or data.VisitorState.NextRide!=expected+1 or data.VisitorState.Rides.size()!=legacy.VisitorState.Rides.size()+1:
		return stop("exactly one new ride id from 78 NextRide")
	if not info.Script or not info.Script.get("WorldTour") or info.Script.Machine.ProgramId!=JURASSIC_PROGRAM:
		return stop("native Jurassic Tours program")
	# A connected platform without a previous controller must have the
	# launch settings of a new level-0 station before anyone can board.
	var settings:Array=info.Script.Machine.Variables
	print("WORLD_MIGRATION_SETTINGS ",data.Turn," ",info.Status," ",settings.slice(2,4))
	if settings.size()<4 or settings[2]!=9 or settings[3]!=40:
		return stop("Jurassic Tours capacity 9 and duration 40")
	if data.Turn<legacy.Turn+100 and info.Status!=0:return stop("migrated station is open")
	var registry=info.Script.WorldTour.Registry
	if registry.Serial!=expected or registry.Station!=1+73+128*19 or registry.Degrees!=0 or info.Entrance.X!=74 or info.Entrance.Y!=19 or info.Path.X!=74 or info.Path.Y!=15:
		return stop("stable serial, station, orientation, entrance and queue connection")
	print("WORLD_MIGRATION_ID ",data.Turn," ",expected," ",data.VisitorState.NextRide," ",registry)
	return true

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["legacy","migrate","resume"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var phase:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:=read_slot("E")
	if original.is_empty() or original.Objects.any(func(o):return o.TypeId==1170):return stop("Jungle E without Jurassic Tours")
	if phase=="legacy":
		if not await resume_world("jungle","E"):return
		if not await build_legacy():return
		if not old_park(original,read_tour_park()):return
		if not await save_checkpoint("Y"):return
		if not old_park(original,read_slot("Y")):return
	else:
		var legacy:=read_slot("Y")
		if not old_park(original,legacy):return
		if not await resume_world("jungle","Y" if phase=="migrate" else "W"):return
		if not registered(legacy,read_tour_park()):return
		shot("00_migrated")
		if phase=="migrate":
			if not await price_migrated():return
			if not await find_flight():return
		var disk:=read_slot("W")
		if not registered(legacy,disk):return
		var passenger:=boarding(disk)
		if passenger.is_empty():return stop("W has a paying guest")
		print("WORLD_MIGRATION_PASSENGER ",passenger.guest.Id," ",passenger.model," ",passenger.seat," ",passenger.guest.Owed," ",disk.Turn)
		if not await follow_flight(disk):return
		if not registered(legacy,read_tour_park()):return
	print("WORLD_MIGRATION_",phase.to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(0)

func build_legacy() -> bool:
	var start := read_tour_park()
	if start.Objects.any(func(o):return o.TypeId==1170):return stop("no previous Jungle tour station in E")
	if not await use(label_button(["Path","Chemin"]),"north approach"):return false
	for tile_at in [Vector2i(78,24),Vector2i(78,15),Vector2i(78,15),Vector2i(74,15)]:
		if not await world_tile(tile_at):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	wanted_title="Jurassic Tours"
	if not await offer(3000,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Jurassic Tours"):return stop("Jurassic Tours purchase")
	if not await world_tile(Vector2i(74,20)):return false
	await frames(5)
	var built: Array=read_tour_park().Objects.filter(func(o):return o.TypeId==1170)
	print("WORLD_TOUR_PLACED ",built," ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if built.size()!=1 or built[0].Queue.is_empty():return stop("Jurassic Tours station")
	for row in [16,15]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(74,row)):return false
	if cursor.get("_tool")==6 and not await world_tile(Vector2i(74,24)):return false
	if cursor.get("_tool")!=0:return stop("Jungle queue and exit")
	await frames(40)
	shot("01_platform")
	return true

func price_migrated() -> bool:
	var info := tour(read_tour_park())
	if info.is_empty() or not info.Script or not info.Script.get("WorldTour"):return stop("Jurassic Tours registered")
	print("WORLD_TOUR_SCRIPT ",info.Ride.Id," ",info.Script.Machine.InstructionPointer," ",info.Script.Machine.Variables," ",info.Script.WorldTour.Registry)
	var birds = loader.get_node_or_null("JurassicTours_%d"%info.Ride.Id)
	if not birds or birds.get_child_count()!=3:return stop("three bird instances")
	if not await world_tile(Vector2i(74,20)):return false
	await frames(8)
	var panel = control("Ride")
	if not panel: return stop("Jurassic Tours ride dialog")
	var slider:HSlider = panel.find_child("Price",true,false)
	if not slider: return stop("Jurassic Tours fare")
	var rect := slider.get_global_rect()
	await click(Vector2(rect.position.x+0.20*rect.size.x,rect.get_center().y))
	var priced := tour(read_tour_park())
	print("WORLD_TOUR_FARE ",slider.value," ",priced.Ride.Price," ",priced.Ride.Id," ",priced.Ride.Customers)
	if slider.value<=0 or priced.Ride.Price!=slider.value:return stop("price changed on this ride")
	return await use(control("Done"),"done")

