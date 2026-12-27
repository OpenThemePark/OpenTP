# World, Halloween. Remove only the external tile of a functioning Ghost Ship,
# observe the pending handoff, save, then reconnect the same ship after restart.
extends "res://tools/test_world_hallow_recent.gd"

func ship(data:Dictionary)->Dictionary:
	for r in data.VisitorState.Rides:
		if r.TypeId==2117:return r
	return {}

func site_of_ship(data:Dictionary)->Dictionary:
	for o in data.Objects:
		if o.TypeId==2117:return o
	return {}

func absent_path(data:Dictionary)->bool:
	return not data.Paths.any(func(p):return p.X==36 and p.Y==8)

func blocked(data:Dictionary)->int:
	var ride:=ship(data)
	if ride.is_empty() or ride.Status!=1:return 0
	var pending:int=ride.Script.Machine.Variables[1]
	if pending>0 and data.VisitorState.Visitors.People.any(func(p):return p.Id==pending and p.State==20 and p.RideId==ride.Ride.Id):
		return pending
	return 0

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["legacy","cut","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var stage:=args[0]
	var slot:="U" if stage=="cold" else ("N" if stage=="legacy" else "T")
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	if not await resume_world("hallow",slot):return
	var disk=JSON.parse_string(FileAccess.get_file_as_string(HALLOW_DIR+"New save"+slot+".otpsave"))
	var live:=read_jungle()
	if book()!=original or disk.Objects!=live.Objects or disk.Paths!=live.Paths:
		return stop("preserve actual paths, doors and profile on "+slot)
	var site:=site_of_ship(live)
	var ride:=ship(live)
	if site.is_empty() or ride.is_empty() or not site.Exit or site.Exit.Y!=8:return stop("ship doorway retained")
	print("GHOST_START ",slot," at ",live.Turn," ship=",site," status=",ride.Status," pending=",blocked(live))
	if stage=="legacy":
		if disk.Turn!=8176 or site.Exit.X!=36 or blocked(live)!=105 or live.Paths.any(func(p):return p.X==37 and p.Y==8):
			return stop("preserve N blocked exit and pending customer, no road through fence")
		shot("01_legacy")
	elif stage=="cut":
		if site.Exit.X!=35 or absent_path(live) or ride.Status!=0:return stop("functioning vessel in T")
		if not await use(label_button(["Demolish","Démolir"]),"remove only the path outside ship"):return
		for i in 2:
			if not await world_tile(Vector2i(8,32)):return
		if not await use(label_button(["Select","Sélection"]),"select"):return
		var cut:=read_jungle()
		if not absent_path(cut) or cut.Paths.size()+1!=live.Paths.size() or cut.Objects!=live.Objects:
			return stop("only one normal path removed")
		var limit:int=loader.ParkTurn+1800
		while blocked(cut)==0 and loader.ParkTurn<limit:
			await frames(24)
			cut=read_jungle()
		if blocked(cut)==0:return stop("wait for release at missing path")
		print("GHOST_WAIT ",cut.Turn," id=",blocked(cut)," customers=",ship(cut).Ride.Customers," receipts=",ship(cut).Ride.Takings)
		shot("02_cut")
		if not await save_checkpoint("U"):return
	else:
		var waiting:=blocked(disk)
		if site.Exit.X!=35 or not absent_path(live) or waiting==0 or waiting!=blocked(live):
			return stop("same waiting passenger and missing path after restart")
		var before=ship(disk).Ride
		if ride.Ride.Customers!=before.Customers or ride.Ride.Takings!=before.Takings:
			return stop("no sale before the path is repaired")
		if not await use(label_button(["Path","Chemin"]),"repair exit"):return
		for point in [Vector2i(9,32),Vector2i(8,32)]:
			if not await world_tile(point):return
		if not await use(label_button(["Select","Sélection"]),"select"):return
		var done:=read_jungle()
		var limit:int=loader.ParkTurn+300
		while ship(done).Ride.Customers==before.Customers and loader.ParkTurn<limit:
			await frames(8)
			done=read_jungle()
		var sale=ship(done).Ride
		if absent_path(done) or done.Paths.size()!=live.Paths.size()+1 or done.Objects!=live.Objects:
			return stop("same vessel and one restored tile")
		if sale.Id!=before.Id or sale.Customers<=before.Customers or sale.Takings<=before.Takings:
			return stop("first paid release from the same vessel")
		if not done.VisitorState.Visitors.People.any(func(p):return p.Id==waiting and p.State!=20 and p.Ridden.has(before.Id)):
			return stop("named passenger released and remembers the ship")
		print("GHOST_RELEASE ",done.Turn," id=",waiting," customers=",sale.Customers," receipts=",sale.Takings)
		shot("03_repaired")
	if book()!=original:return stop("no wallet change during exit test")
	print("GHOST_RESTORE_OK ",stage," ",loader.ParkTurn)
	quit(1 if failed else 0)
