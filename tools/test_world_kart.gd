# Jungle E at T8700, Dino Karts legitimately researched. Three W presses
# put the station at 90 degrees. Map, ride, account and saves use the UI.
extends "res://tools/test_world_crowd.gd"

const KART_ROUTE := [[82,7,6], [90,7,10], [90,23,18], [82,23,22], [82,19,24]]
const TOTAL := 6500 + 22 * 400

func kart_state() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","cold","race"]:
		quit(2)
		return
	player = "OpenTP"
	out = args[-1]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if args[0]=="build":
		if not await resume_world("jungle","E"): return
		if not await build_kart(): return
		if not await save_checkpoint("U"): return
	else:
		if not await resume_world("jungle","U"): return
		if not check_kart(): return
		shot("05_restored")
		if args[0]=="race" and not await drive_kart(): return
	print("WORLD_KART_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(0)

func choose_dino() -> bool:
	wanted_title = "Dino Karts"
	if not await offer(6500,false): return false
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Dino Karts"): return stop("Dino Karts purchase")
	for i in 3: await key(KEY_W)
	if not await world_tile(Vector2i(82,17)): return false
	var draft = root.find_child("KartBuilder",true,false)
	if not draft or draft.LastSection!=Vector2i(82,15) or draft.SectionCount!=2 or draft.Price!=6500:
		return stop("two station sections at 90 degrees with catalogue price")
	if draft.IsSectionAvailable(80,17) or draft.IsSectionAvailable(80,16):
		return stop("entry and exit outside station remain free")
	return true

# Compare the balance during the actual UI event, before other rides, gates
# and monthly costs can change it on the next simulation turn.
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

func build_kart() -> bool:
	if not park_visitors.ResearchDone(1150) or kart_state().Objects.any(func(o):return o.TypeId==1150):
		return stop("Jungle E researched, no station yet")
	if not await use(label_button(["Path","Chemin"]),"approach path"): return false
	for point in [Vector2i(78,24),Vector2i(78,15)]:
		if not await world_tile(point): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	var before := kart_state()
	if not await choose_dino(): return false
	if not await world_tile(Vector2i(82,13)): return false
	if root.find_child("KartBuilder",true,false).SectionCount!=3: return stop("first extension")
	shot("01_draft")
	if not await press_and_check("TrackCancel",0): return false
	var after := kart_state()
	if before.Objects!=after.Objects or before.Paths!=after.Paths or loader.has_node("KartStationDraft") or loader.has_node("CircuitDraft"):
		return stop("cancel without an orphan or any terrain changes")
	if not await choose_dino(): return false
	var draft = root.find_child("KartBuilder",true,false)
	for spec in KART_ROUTE:
		var point := Vector2i(spec[0],spec[1])
		if not await world_tile(point): return false
		print("WORLD_KART_SECTION ",point," ",draft.SectionCount," ",draft.LastSection," ",draft.Price)
		if draft.SectionCount!=spec[2] or draft.LastSection!=point: return stop("kart stroke "+str(point))
	if not draft.Complete or draft.Price!=TOTAL: return stop("closed route at quoted price")
	await key(KEY_BACKSPACE)
	if draft.Complete or draft.SectionCount!=23: return stop("open the last edge again")
	if not await world_tile(Vector2i(82,19)): return false
	if not draft.Complete or draft.Price!=TOTAL: return stop("close again")
	shot("02_complete")
	if not await press_and_check("TrackBuild",TOTAL): return false
	var built := kart_state()
	var objects: Array = built.Objects.filter(func(o):return o.TypeId==1150)
	print("WORLD_KART_PLACED ",objects," ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if objects.size()!=1 or cursor.get("_tool")!=5 or objects[0].Queue.size()!=1:
		return stop("one placed instance starts its queue")
	if not await world_tile(Vector2i(78,17)): return false
	if cursor.get("_tool")==6:
		if not await world_tile(Vector2i(78,16)): return false
	if cursor.get("_tool")!=0: return stop("connected rotated queue and exit")
	await frames(30)
	shot("03_built")
	return check_kart()

func local_grid(tile:Dictionary) -> Vector2i:
	var p := Vector2i(tile.X,tile.Y)-Vector2i(loader.ParkShadeOrigin)
	return Vector2i(p.y,p.x)

func check_kart() -> bool:
	var data := kart_state()
	var objects: Array = data.Objects.filter(func(o):return o.TypeId==1150)
	if objects.size()!=1: return stop("one Dino Karts")
	var site = objects[0]
	if site.Angle!=90 or local_grid(site.TopLeft)!=Vector2i(81,18) or site.get("Circuit",[]).size()!=24:
		return stop("saved angle, anchor and complete section list")
	if site.QueueOpen or site.Queue.size()!=2 or local_grid(site.Queue[0])!=Vector2i(80,17) or local_grid(site.Exit)!=Vector2i(81,16):
		return stop("rotated queue, exit and path")
	var expected: Array[Vector2i] = [Vector2i(82,17),Vector2i(82,15)]
	for spec in KART_ROUTE:
		var goal := Vector2i(spec[0],spec[1])
		while expected[-1]!=goal:
			expected.append(expected[-1]+(goal-expected[-1]).sign()*2)
	for i in expected.size():
		if expected[i]!=Vector2i(site.Circuit[i].X,site.Circuit[i].Y): return stop("ordered route "+str(i))
	var entries: Array = data.VisitorState.Rides.filter(func(r):return r.TypeId==1150)
	if entries.size()!=1: return stop("World RSE attached to a visitable queue")
	var pool = data.VisitorState.get("Bumpers")
	if not pool: return stop("BUMP context")
	var bindings: Array = pool.Bindings.filter(func(b):return b.TypeId==1150 and b.VisitorRide==entries[0].Ride.Id)
	if bindings.size()!=1 or bindings[0].AnchorX!=site.TopLeft.X or bindings[0].AnchorY!=site.TopLeft.Y:
		return stop("kart pool binding at placed station")
	var arena: Array = pool.World.Rides.filter(func(r):return r.Index==bindings[0].Index and r.Type==-4)
	if arena.size()!=1 or arena[0].Track.Path!=site.Circuit: return stop("same track in BUMP and terrain")
	print("WORLD_KART_BINDING ",bindings[0].Index," ",entries[0].Ride.Id," ",arena[0].Track.Station)
	return true

func drive_kart() -> bool:
	var until_turn := int(loader.ParkTurn)+5000
	var driver := -1
	var initial := Vector3.ZERO
	var distance := 0.0
	var start
	var clients := -1
	while loader.ParkTurn<until_turn:
		await frames(8)
		var data := kart_state()
		var ride = data.VisitorState.Rides.filter(func(r):return r.TypeId==1150)[0].Ride
		var cars: Array = data.VisitorState.Bumpers.World.Vehicles
		var people: Array = data.VisitorState.Visitors.People
		if driver<0:
			var aboard := people.filter(func(p):return p.State==20 and p.RideId==ride.Id)
			if aboard.is_empty(): continue
			start = aboard[0]
			driver = int(start.Id)
			clients = int(ride.Customers)
			print("WORLD_KART_DRIVER ",driver," ",ride.Id," ",data.Turn)
			shot("06_aboard")
		var same := people.filter(func(p):return p.Id==driver)
		if same.size()!=1: return stop("original passenger")
		var guest = same[0]
		for car in cars:
			if not car.Riders.any(func(id):return int(id)==driver): continue
			var view := loader.get_node_or_null("bumpers/boat_%d"%car.Slot) as Node3D
			if not view or view.get_child_count()==0 or not view.get_child(0).is_visible_in_tree():
				return stop("visible kart")
			if initial==Vector3.ZERO: initial=view.global_position
			distance=maxf(distance,view.global_position.distance_to(initial))
		if guest.State!=20 and guest.Ridden[0]==ride.Id:
			if ride.Customers<=clients or distance<30 or guest.Owed!=0 or guest.Spent-start.Spent!=start.Owed:
				return stop("one ride and fare")
			print("WORLD_KART_EXIT ",driver," ",distance," ",guest.Spent-start.Spent," ",data.Turn)
			shot("07_return")
			return true
	return stop("completed race")
