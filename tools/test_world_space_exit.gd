# World, Space Z. Older versions skipped the E marker of Rock 'n Roll.
# A real path from the existing central street is the only intervention.
extends "res://tools/test_world_space_route.gd"

func rock(data:Dictionary)->Dictionary:
	for r in data.VisitorState.Rides:
		if r.TypeId==3112:return r
	return {}

func screen_door(data:Dictionary)->Dictionary:
	for obj in data.Objects:
		if obj.TypeId==3112:return obj
	return {}

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["repair","cold"]:
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	var cold:=args[0]=="cold"
	var slot:="U" if cold else "Z"
	if not await resume_world("space",slot):return
	var disk=JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/space/New save"+slot+".otpsave"))
	var live:Dictionary=state()
	if live.Objects!=disk.Objects or live.Paths!=disk.Paths or original!=book():return stop("unchanged Space layout on load")
	var vessel:=rock(live)
	var site:=screen_door(live)
	if vessel.is_empty() or site.is_empty() or vessel.Ride.Id!=3 or site.Queue.size()!=3:
		return stop("original Rock 'n Roll")
	if not cold:
		var waiting=live.VisitorState.Visitors.People.filter(func(p):return p.RideId==3 and p.State==20)
		if disk.Turn!=5385 or waiting.size()!=10 or site.Exit!=null or vessel.Status!=1 or vessel.Ride.Customers!=0:
			return stop("ten passengers aboard the old Space attraction")
		print("SPACE_STRANDED ",waiting.map(func(p):return int(p.Id))," at ",live.Turn)
		# End one tile short on purpose. The neighbour of the SAM E at
		# external (51,30) must be present before the handoff can finish.
		if not await use(label_button(["Path","Chemin"]),"Space exit"):return
		for point in [Vector2i(51,24),Vector2i(51,29)]:
			if not await world_tile(point):return
		await frames(12)
		var short_path:Dictionary=state()
		if short_path.Paths.size()!=live.Paths.size()+5 or screen_door(short_path).Exit!=null or rock(short_path).Ride.Customers!=0:
			return stop("unconnected exit still blocked")
		for point in [Vector2i(51,29),Vector2i(51,30)]:
			if not await world_tile(point):return
		if not await use(label_button(["Select","Sélection"]),"select"):return
		var limit:int=loader.ParkTurn+450
		var after:Dictionary=state()
		while rock(after).Ride.Customers<10 and loader.ParkTurn<limit:
			await frames(12)
			after=state()
		if after.Paths.size()!=live.Paths.size()+6 or after.Objects.size()!=live.Objects.size():
			return stop("only six new path tiles")
		for p in waiting:
			if not after.VisitorState.Visitors.People.any(func(v):return v.Id==p.Id and v.Ridden.has(3.0) and v.Spent>=p.Spent+100):
				return stop("paid release for "+str(p.Id))
		live=after
		if not await save_checkpoint("U"):return
	var result=rock(live).Ride
	var door=screen_door(live).Exit
	if not door or door.X!=34 or door.Y!=50 or result.Id!=3 or result.Customers<10 or result.Takings<1000:
		return stop("original ten guests paid at restored E door")
	if book()!=original:return stop("Space wallet unchanged")
	shot("03_released")
	print("SPACE_EXIT_OK ",args[0]," ",live.Turn," door=",door," guests=",result.Customers," receipts=",result.Takings)
	quit(1 if failed else 0)
