# World, Halloween, Q from hallow82b. Only UI input changes the park.
# A fresh process reads V, verifies the restored geometry, then observes another sale.
extends "res://tools/test_world_hallow_recent.gd"

const PHANTOM:=2119
const QUOTE:=2000
const STUB:=Vector2i(24,16)
const ORIGIN:=Vector2i(4,0)

func phantom_ride(data:Dictionary)->Dictionary:
	var list:Array=data.VisitorState.Rides.filter(func(r):return int(r.TypeId)==PHANTOM)
	return list[0] if list.size()==1 else {}

func phantom_map(at)->Vector2i:
	return Vector2i(int(at.Y),int(at.X)-4)

func has_path(data:Dictionary,point:Vector2i)->bool:
	return data.Paths.any(func(at):return phantom_map(at)==point)

func connected(data:Dictionary)->bool:
	var new_rides:Array=data.Objects.filter(func(o):return int(o.TypeId)==PHANTOM)
	var live:=phantom_ride(data)
	if data.Objects.size()!=13 or new_rides.size()!=1 or data.VisitorState.Rides.size()!=13 or live.is_empty():
		return stop("one new 2119 object and its own controller")
	var o:Dictionary=new_rides[0]
	if int(o.Angle)!=0 or phantom_map(o.TopLeft)!=Vector2i(21,14) or not o.Entrance or not o.Exit:
		return stop("unrotated 3x5 station with two doors")
	if phantom_map(o.Entrance)!=Vector2i(22,14) or phantom_map(o.Exit)!=Vector2i(23,16):
		return stop("2 at the bottom and E on the right")
	if o.QueueOpen or o.Queue.size()!=6:return stop("six-cell queue")
	for i in 6:
		if phantom_map(o.Queue[i])!=Vector2i(22,13-i):return stop("ordered queue "+str(i))
	for x in range(20,25):
		if not has_path(data,Vector2i(x,7)):return stop("east street "+str(x))
	for y in range(8,17):
		if not has_path(data,Vector2i(24,y)):return stop("east return "+str(y))
	if not live.Script or live.Status!=0 or live.Entrance.X!=22 or live.Entrance.Y!=14 or live.Path.X!=22 or live.Path.Y!=7:
		return stop("open controller at the entrance and path")
	print("PHANTOM_CONNECTED T",data.Turn," door=",o.Exit," stub=",STUB," seats=",live.Ride.Queue.size()," customers=",live.Ride.Customers," receipts=",live.Ride.Takings)
	return true

func construct_phantom(initial:Dictionary)->bool:
	if not park_visitors.ResearchDone(PHANTOM) or loader.ParkBalance<QUOTE:return stop("paid research 2119 and enough cash")
	if not await use(label_button(["Path","Chemin"]),"extend west street"):return false
	for point in [Vector2i(20,7),Vector2i(24,7)]:
		if not await world_tile(point):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var road:=read_jungle()
	for x in range(20,25):
		if not has_path(road,Vector2i(x,7)):return stop("road before construction")
	wanted_title="<PHANTOM>"
	if not await offer(QUOTE,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy 2119"):return stop("place Phantom")
	var cash:int=loader.ParkBalance
	if not await world_tile(Vector2i(22,16)):return false
	await frames(8)
	var placed:=read_jungle()
	var rides:Array=placed.Objects.filter(func(o):return int(o.TypeId)==PHANTOM)
	print("PHANTOM_PURCHASE T",placed.Turn," price=",QUOTE," balance_before=",cash," after=",loader.ParkBalance," objects=",rides)
	if rides.size()!=1 or not rides[0].Exit or phantom_map(rides[0].Exit)!=Vector2i(23,16) or not has_path(placed,STUB):
		return stop("E generated the path stub on the right")
	if rides[0].Queue.size()!=1 or phantom_map(rides[0].Queue[0])!=Vector2i(22,13):return stop("first queue tile")
	shot("01_placed")
	for y in [8,7]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(22,y)):return false
	if cursor.get("_tool")!=6 or cursor.ExitPathEnd()-ORIGIN!=Vector2i(16,24):
		return stop("exit tool starts at E on (24,16)")
	shot("02_lateral")
	if not await world_tile(Vector2i(24,7)):return false
	await frames(14)
	if cursor.get("_tool")!=0:return stop("automatic exit tool completion")
	var built:=read_jungle()
	if not connected(built):return false
	for old in initial.Objects:
		if not built.Objects.has(old):return stop("preserve ride "+str(old.TypeId))
	for p in initial.Paths:
		if not built.Paths.has(p):return stop("preserve all earlier roads")
	# The original twelve rides already charge 100. Use the same price control
	# as the western branch, from the ride list, including this thirteenth ride.
	if not await paid_rides(13):return false
	shot("03_open")
	return true

func follow_phantom(start:Dictionary)->bool:
	var first:Dictionary=phantom_ride(start).Ride
	var watched:Dictionary={}
	var previous:=-1
	var queued:=false
	var deadline:int=loader.ParkTurn+3800
	while loader.ParkTurn<deadline and Time.get_ticks_msec()<485000:
		await frames(1 if not watched.is_empty() else 9)
		if previous==loader.ParkTurn:continue
		previous=loader.ParkTurn
		var data:=read_jungle()
		var control_state:=phantom_ride(data)
		if control_state.is_empty():return stop("2119 controller retained")
		var ride:Dictionary=control_state.Ride
		if not queued and not ride.Queue.is_empty():
			queued=true
			print("PHANTOM_QUEUE T",data.Turn," riders=",ride.Queue)
		if previous%100==0 or control_state.Status!=0:
			print("PHANTOM_STATUS T",data.Turn," status=",control_state.Status," queue=",ride.Queue.size()," customers=",ride.Customers," receipts=",ride.Takings)
		if control_state.Status==1:return stop("exit remains connected while unloading")
		for p in data.VisitorState.Visitors.People:
			var id:=int(p.Id)
			if int(p.State)==20 and p.RideId==ride.Id and p.Owed>0:
				if not watched.has(id):
					watched[id]=[int(p.Spent),int(p.Cash),int(p.Owed),int(p.RidesTried)]
					print("PHANTOM_BOARD T",data.Turn," visitor=",id," owed=",p.Owed)
					if watched.size()==1:shot("04_aboard")
			elif watched.has(id) and p.Ridden[0]==ride.Id:
				var prior:Array=watched[id]
				if p.Landing.X!=STUB.x or p.Landing.Y!=STUB.y:return stop("passenger lands on lateral path")
				if p.Owed!=0 or p.Spent-prior[0]!=prior[2] or prior[1]-p.Cash!=prior[2] or p.RidesTried!=prior[3]+1:
					return stop("passenger pays once on release")
				if ride.Customers<=first.Customers or ride.Takings-first.Takings<prior[2]:return stop("new paid admission")
				print("PHANTOM_EXIT T",data.Turn," visitor=",id," owed_before=",prior[2]," spent_delta=",p.Spent-prior[0]," landing=",p.Landing," customers=",ride.Customers," receipts=",ride.Takings)
				shot("05_paid")
				return true
	return stop("paid passenger on lateral stub before deadline")

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["play","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var cold:=args[0]=="cold"
	var slot:="V" if cold else "Q"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	if not await resume_world("hallow",slot):return
	var disk=JSON.parse_string(FileAccess.get_file_as_string(HALLOW_DIR+"New save"+slot+".otpsave"))
	var live:=read_jungle()
	if loader.ParkShadeOrigin!=ORIGIN or live.Objects!=disk.Objects or live.Paths!=disk.Paths or original!=book():
		return stop("original park, doors, paths and wallet")
	if not cold:
		if disk.Turn!=17342 or disk.Objects.size()!=12 or not phantom_ride(disk).is_empty():return stop("unmodified Q")
		if not await construct_phantom(live):return
		if book()!=original:return stop("no ticket cost")
	else:
		if not connected(disk) or not connected(live):return
		var old:Dictionary=phantom_ride(disk).Ride
		var current:Dictionary=phantom_ride(live).Ride
		if old.Customers<1 or old.Takings<=0 or current.Id!=old.Id or current.Customers<old.Customers or current.Takings<old.Takings:
			return stop("paid history and ride identification restored")
		print("PHANTOM_RELOAD T",live.Turn," id=",current.Id," sales=",old.Customers," receipts=",old.Takings)
	var start:=read_jungle()
	if not connected(start) or not await follow_phantom(start):return
	if not cold and not await save_checkpoint("V"):return
	print("PHANTOM_",args[0].to_upper(),"_OK ",loader.ParkTurn," wallet=",JSON.stringify(book()))
	quit(1 if failed else 0)
