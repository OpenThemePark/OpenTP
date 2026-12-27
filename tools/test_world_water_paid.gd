# World Jungle W, real 52-piece circuit from test_world_water. The initially
# free riders do not count. Save Y with a new, identified paying passenger.
extends "res://tools/test_world_water.gd"

const WATER_PAID_SAVE := "user://saves/OpenTP/jungle/New saveY.otpsave"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["paid","resume"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	var cold := args[0]=="resume"
	if not await resume_world("jungle","Y" if cold else "W"): return
	if not check_water(): return
	if (int(book().Global)&4)==0: return stop("earned water ticket")
	if not cold:
		if FileAccess.file_exists(WATER_PAID_SAVE): return stop("unused Y slot")
		if not await price_water(): return
		if not await save_passenger(): return
	if not FileAccess.file_exists(WATER_PAID_SAVE): return stop("Y on disk")
	var disk=JSON.parse_string(FileAccess.get_file_as_string(WATER_PAID_SAVE))
	if not await follow_ring(disk): return
	if not check_water(): return
	print("WORLD_WATER_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(1 if failed else 0)

func water_ride(data:Dictionary) -> Dictionary:
	return data.VisitorState.Rides.filter(func(r):return r.TypeId==1160)[0].Ride

func ring_pool(data:Dictionary) -> int:
	return int(data.VisitorState.Bumpers.Bindings.filter(func(b):return b.TypeId==1160)[0].Index)

func price_water() -> bool:
	for p in [Vector2i(82,27),Vector2i(81,27),Vector2i(83,27)]:
		if not await world_tile(p): return false
		await frames(8)
		if control("Ride"): break
	var panel=control("Ride")
	if not panel: return stop("Splish Splash ride dialog")
	var slider:HSlider=panel.find_child("Price",true,false)
	if not slider: return stop("Splish Splash price control")
	var bounds:=slider.get_global_rect()
	await click(Vector2(bounds.position.x+0.20*bounds.size.x,bounds.get_center().y))
	var ride:=water_ride(kart_state())
	print("WORLD_WATER_FARE ",slider.value," ",ride.Price," ",ride.Id," ",ride.Customers)
	if slider.value<=0 or ride.Price!=slider.value: return stop("positive fare for Splish Splash")
	shot("01_price")
	return await use(control("Done"),"done")

func boarding_ring(data:Dictionary) -> Dictionary:
	var ride:=water_ride(data)
	var pool:=ring_pool(data)
	for ring in data.VisitorState.Bumpers.World.Vehicles:
		if ring.Ride!=pool or ring.Model!=0: continue
		for person in data.VisitorState.Visitors.People:
			if person.State!=20 or person.RideId!=ride.Id or person.Owed<=0 or person.Owed!=ride.Price: continue
			if ring.Riders.has(person.Id): return {"guest":person,"ring":ring}
	return {}

func save_passenger() -> bool:
	var deadline:=int(loader.ParkTurn)+5000
	var next_log:=int(loader.ParkTurn)
	while loader.ParkTurn<deadline:
		await frames(6)
		var data:=kart_state()
		var start:=boarding_ring(data)
		if data.Turn>=next_log:
			var ride:=water_ride(data)
			print("WORLD_WATER_WAIT ",data.Turn," queue=",ride.Queue," customers=",ride.Customers," takings=",ride.Takings)
			next_log+=250
		if start.is_empty(): continue
		print("WORLD_WATER_ONBOARD ",start.guest.Id," ",start.ring.Slot," ",start.guest.Owed," ",data.Turn)
		shot("02_onboard")
		if not await save_checkpoint("Y"): return false
		var disk=JSON.parse_string(FileAccess.get_file_as_string(WATER_PAID_SAVE))
		var saved:=boarding_ring(disk)
		if saved.is_empty() or saved.guest.Id!=start.guest.Id or saved.ring.Slot!=start.ring.Slot:
			return stop("same paying passenger and ring saved aboard")
		return true
	return stop("queued guest to enter a priced ring")

# Frame the station and first bends with the normal pan controls. A cold
# load starts over the gate, independently of the camera used for the save.
func frame_water():
	var cam:=root.get_camera_3d()
	var dx:float=84-cam.global_position.x/10
	var dy:float=22+cam.global_position.z/10-6
	if absf(dx)>2: await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
	if absf(dy)>2: await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))

func follow_ring(disk:Dictionary) -> bool:
	var start:=boarding_ring(disk)
	if start.is_empty(): return stop("priced passenger in Y")
	var person:Dictionary=start.guest
	var initial:=water_ride(disk)
	var pool:=ring_pool(disk)
	var origin:=Vector3.ZERO
	var distance:=0.0
	var seen_passenger:=false
	var deadline:=int(loader.ParkTurn)+3000
	print("WORLD_WATER_FOLLOW ",person.Id," slot=",start.ring.Slot," ride=",initial.Id," fare=",person.Owed," saved=",disk.Turn," now=",loader.ParkTurn)
	await frame_water()
	while loader.ParkTurn<deadline:
		await frames(5)
		var data:=kart_state()
		var visitors:Array=data.VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)
		var ride:=water_ride(data)
		if visitors.size()!=1 or ride.Id!=initial.Id or ride.Price!=initial.Price or ring_pool(data)!=pool:
			return stop("same passenger, ride, pool and fare")
		var now=visitors[0]
		var rings:Array=data.VisitorState.Bumpers.World.Vehicles.filter(func(v):return v.Riders.has(person.Id))
		if now.State==20 and now.RideId==ride.Id:
			if now.Spent!=person.Spent or now.Cash!=person.Cash or now.Owed!=person.Owed:
				return stop("unchanged fare while on board")
			# The script releases the ring before the visitor steps outside.
			if rings.is_empty(): continue
			if rings.size()!=1 or rings[0].Ride!=pool or rings[0].Slot!=start.ring.Slot or rings[0].Model!=0:
				return stop("same Splish Splash ring")
			var node:=loader.get_node_or_null("bumpers/boat_%d"%start.ring.Slot) as Node3D
			if not node or node.get_child_count()==0: return stop("ring node")
			var mesh:=node.get_child(0) as MeshInstance3D
			if not mesh or not mesh.is_visible_in_tree() or not mesh.mesh or mesh.mesh.get_surface_count()==0 or str(mesh.get_meta("dbg_model","")).to_lower()!="wr_ring.md2":
				return stop("visible wr_ring.md2 geometry")
			if origin==Vector3.ZERO: origin=node.global_position
			distance=maxf(distance,node.global_position.distance_to(origin))
			var sprite:=park_visitors.get_node_or_null("visitor_%d"%person.Id) as Sprite3D
			var cam:=root.get_camera_3d()
			if not seen_passenger and sprite and sprite.is_visible_in_tree() and sprite.texture and cam.is_position_in_frustum(node.global_position):
				var gap:=sprite.global_position.distance_to(node.global_position)
				if gap<10.0 and distance>55:
					seen_passenger=true
					print("WORLD_WATER_RENDER ",person.Id," ",mesh.get_meta("dbg_model")," slot=",start.ring.Slot," position=",node.global_position," sprite_gap=",gap," frame=",sprite.get_meta("dbg_head_frame",-1)," turn=",data.Turn)
					shot("03_track")
		elif now.Ridden[0]==ride.Id:
			print("WORLD_WATER_EXIT ",person.Id," ",data.Turn," distance=",distance," rendered=",seen_passenger," owed=",now.Owed," spent=",now.Spent-person.Spent," cash=",person.Cash-now.Cash)
			if not rings.is_empty() or now.Owed!=0 or now.RidesTried!=person.RidesTried+1 or now.Spent-person.Spent!=person.Owed or person.Cash-now.Cash!=person.Owed:
				return stop("passenger returned and paid once")
			if not seen_passenger or ride.Customers<=initial.Customers or ride.Takings-initial.Takings<person.Owed:
				return stop("moving ring with visible rider and recorded receipts")
			await frames(4)
			var released=kart_state().VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)[0]
			if released.State==20 or released.ChainIndex<0 or released.Spent!=now.Spent or released.Cash!=now.Cash:
				return stop("back on foot with unchanged balance")
			print("WORLD_WATER_RECEIPT ",person.Id," ",initial.Id," ",person.Owed," ",now.Spent-person.Spent," ",ride.Customers-initial.Customers," ",ride.Takings-initial.Takings," ",distance," ",data.Turn)
			shot("04_exit")
			return true
	return stop("paid Splish Splash exit")
