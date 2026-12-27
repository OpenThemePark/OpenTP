# U is the existing 90-degree circuit. Inputs only, including the price
# change, cancellation and V checkpoint with an identified guest on board.
extends "res://tools/test_world_kart.gd"

# Number of W presses, angle, last station section, first extension, return.
# All four share the centre (76,9). Test this second draft next to the ride
# already in service. No angle or placement metadata is set by the test.
const HEADINGS := [
	[0,0,Vector2i(77,9),Vector2i(79,9),Vector2i(73,9)],
	[1,270,Vector2i(75,10),Vector2i(75,12),Vector2i(75,6)],
	[2,180,Vector2i(74,8),Vector2i(72,8),Vector2i(78,8)],
	[3,90,Vector2i(76,7),Vector2i(76,5),Vector2i(76,11)],
]

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["angles","paid","resume"]:
		quit(2)
		return
	player = "OpenTP"
	out = args[-1]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await resume_world("jungle","V" if args[0]=="resume" else "U"): return
	if not check_kart(): return
	if args[0]=="angles":
		if not await angles(): return
	elif args[0]=="paid":
		if not await set_kart_price(): return
		if not await save_driver(): return
	else:
		var file := "user://saves/OpenTP/jungle/New saveV.otpsave"
		if not FileAccess.file_exists(file): return stop("V on disk")
		var disk = JSON.parse_string(FileAccess.get_file_as_string(file))
		if not await follow_paid(disk): return
	print("WORLD_KART_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(0)

# During a single input event the park cannot take other fares.
func free_click(point:Vector2i) -> bool:
	var goal: Vector3 = loader.MapTileCentre(Vector2i(point.y,point.x)+loader.ParkShadeOrigin)
	var cam := root.get_camera_3d()
	var dx:float = point.x - cam.global_position.x / 10
	var dy:float = point.y + cam.global_position.z / 10 - 6
	if not Rect2(85,85,1750,815).has_point(cam.unproject_position(goal)):
		if absf(dx)>2: await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
		if absf(dy)>2: await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))
	var at := cam.unproject_position(goal)
	if not Rect2(40,40,1840,910).has_point(at): return stop("visible station click "+str(point))
	root.warp_mouse(at)
	var event := InputEventMouseMotion.new()
	event.position = at
	event.global_position = at
	root.push_input(event,true)
	await frames(2)
	var cash := int(loader.ParkBalance)
	for down in [true,false]:
		var button := InputEventMouseButton.new()
		button.button_index=MOUSE_BUTTON_LEFT
		button.pressed=down
		button.global_position=at
		button.position=at
		root.push_input(button,true)
		if int(loader.ParkBalance)!=cash: return stop("preview charged the account")
	await frames(4)
	return true

func angles() -> bool:
	var before := kart_state()
	for heading in HEADINGS:
		wanted_title="Dino Karts"
		if not await offer(6500,false): return false
		var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
		if buy.size()!=1 or not await use(buy[0],"Dino Karts"): return stop("selected catalogue entry")
		for i in heading[0]: await key(KEY_W)
		if not await free_click(Vector2i(76,9)): return false
		var draft = root.find_child("KartBuilder",true,false)
		if not draft: return stop("draft "+str(heading[1]))
		print("WORLD_KART_ANGLE ",heading[1]," ",draft.LastSection," ",draft.Price)
		if draft.LastSection!=heading[2] or draft.SectionCount!=2 or draft.Price!=6500:
			return stop("selected heading "+str(heading[1]))
		if not await free_click(heading[4]): return false
		if draft.SectionCount!=2: return stop("no departure through return arrow")
		if not await free_click(heading[3]): return false
		if draft.LastSection!=heading[3] or draft.SectionCount!=3 or draft.Price!=6900:
			return stop("one external root at heading "+str(heading[1]))
		if not await press_and_check("TrackUndo",0): return false
		if draft.SectionCount!=2 or draft.Price!=6500: return stop("preview quote after undo")
		if not await free_click(heading[3]): return false
		shot("draft_"+str(heading[1]))
		if not await press_and_check("TrackCancel",0): return false
		var after := kart_state()
		if before.Objects!=after.Objects or before.Paths!=after.Paths or loader.has_node("KartStationDraft") or loader.has_node("CircuitDraft"):
			return stop("preserve the park after cancellation "+str(heading[1]))
	return check_kart()

func kart_ride(data:Dictionary) -> Dictionary:
	return data.VisitorState.Rides.filter(func(r):return r.TypeId==1150)[0].Ride

func set_kart_price() -> bool:
	for p in [Vector2i(82,17),Vector2i(81,17),Vector2i(83,17)]:
		if not await world_tile(p): return false
		await frames(8)
		if control("Ride"): break
	var panel = control("Ride")
	if not panel: return stop("Dino Karts ride dialog")
	var slider:HSlider = panel.find_child("Price",true,false)
	if not slider: return stop("Dino Karts price control")
	var bounds := slider.get_global_rect()
	await click(Vector2(bounds.position.x+0.20*bounds.size.x,bounds.get_center().y))
	var ride := kart_ride(kart_state())
	print("WORLD_KART_FARE ",slider.value," ",ride.Price," ",ride.Id," ",ride.Customers)
	if slider.value<=0 or ride.Price!=slider.value: return stop("positive fare on the right instance")
	shot("01_price")
	return await use(control("Done"),"done")

func boarding(data:Dictionary) -> Dictionary:
	var ride := kart_ride(data)
	var cars: Array = data.VisitorState.Bumpers.World.Vehicles
	for person in data.VisitorState.Visitors.People:
		if person.State!=20 or person.RideId!=ride.Id or person.Owed<=0 or person.Owed!=ride.Price: continue
		for car in cars:
			if car.Riders.any(func(id):return id==person.Id):
				return {"guest":person,"car":car}
	return {}

func save_driver() -> bool:
	var deadline := int(loader.ParkTurn)+5000
	while loader.ParkTurn<deadline:
		await frames(6)
		var data := kart_state()
		var start := boarding(data)
		if start.is_empty(): continue
		print("WORLD_KART_ONBOARD ",start.guest.Id," ",start.car.Slot," ",start.guest.Owed," ",data.Turn)
		shot("02_onboard")
		if not await save_checkpoint("V"): return false
		var disk = JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/jungle/New saveV.otpsave"))
		if boarding(disk).is_empty(): return stop("passenger saved aboard")
		return await follow_paid(disk)
	return stop("queued guest to enter a priced kart")

func follow_paid(disk:Dictionary) -> bool:
	var start := boarding(disk)
	if start.is_empty(): return stop("priced passenger on disk")
	var person = start.guest
	var initial := kart_ride(disk)
	var origin := Vector3.ZERO
	var distance := 0.0
	var deadline := int(loader.ParkTurn)+2000
	var seen_turn := false
	while loader.ParkTurn<deadline:
		await frames(5)
		var data := kart_state()
		var visitors: Array = data.VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)
		var ride := kart_ride(data)
		if visitors.size()!=1 or ride.Id!=initial.Id or ride.Price!=initial.Price: return stop("same driver, ride and fare")
		var now = visitors[0]
		var cars: Array = data.VisitorState.Bumpers.World.Vehicles.filter(func(v):return v.Riders.any(func(id):return id==person.Id))
		if now.State==20 and now.RideId==ride.Id:
			if now.Spent!=person.Spent or now.Cash!=person.Cash or now.Owed!=person.Owed: return stop("no charge while on board")
			if cars.is_empty(): continue
			if cars.size()!=1 or cars[0].Slot!=start.car.Slot or cars[0].Model!=start.car.Model: return stop("same kart")
			var node := loader.get_node_or_null("bumpers/boat_%d"%start.car.Slot) as Node3D
			if not node or node.get_child_count()==0 or not node.get_child(0).is_visible_in_tree(): return stop("rendered vehicle")
			if origin==Vector3.ZERO: origin=node.global_position
			distance=maxf(distance,node.global_position.distance_to(origin))
			if not seen_turn and distance>55:
				seen_turn=true
				shot("03_track")
		elif now.Ridden[0]==ride.Id:
			if not cars.is_empty() or now.Owed!=0 or now.RidesTried!=person.RidesTried+1 or now.Spent-person.Spent!=person.Owed or person.Cash-now.Cash!=person.Owed:
				return stop("passenger returned and paid once")
			if not seen_turn or ride.Customers<=initial.Customers or ride.Takings-initial.Takings<person.Owed:
				return stop("movement and recorded receipts")
			await frames(4)
			var released = kart_state().VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)[0]
			if released.State==20 or released.ChainIndex<0 or released.Spent!=now.Spent or released.Cash!=now.Cash:
				return stop("back on foot with unchanged balance")
			print("WORLD_KART_RECEIPT ",person.Id," ",initial.Id," ",person.Owed," ",now.Spent-person.Spent," ",ride.Customers-initial.Customers," ",ride.Takings-initial.Takings," ",distance," ",data.Turn)
			shot("04_exit")
			return true
	return stop("paid kart exit")
