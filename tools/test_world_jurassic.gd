# Jungle E and the permanent Jurassic Tours reveal. Ride state is observed
# through the regular park snapshot. Every input uses the active UI.
extends "res://tools/test_world_crowd.gd"

func read_tour_park() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func tour(data:Dictionary) -> Dictionary:
	var rides: Array = data.VisitorState.Rides.filter(func(r):return r.TypeId==1170)
	return rides[0] if rides.size()==1 else {}

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","fly","resume"]:
		quit(2)
		return
	player = "OpenTP"
	out = args[-1]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await resume_world("jungle","W" if args[0]=="resume" else "E"): return
	if args[0]!="resume":
		if not await build_jurassic(): return
		if args[0]=="build":
			print("WORLD_TOUR_BUILD_OK ",loader.ParkTurn," ",loader.ParkBalance)
			quit(0)
			return
		if not await find_flight(): return
	var path := "user://saves/OpenTP/jungle/New saveW.otpsave"
	if not FileAccess.file_exists(path):return stop("W missing")
	var disk = JSON.parse_string(FileAccess.get_file_as_string(path))
	if not await follow_flight(disk):return
	print("WORLD_TOUR_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance)
	quit(0)

func build_jurassic() -> bool:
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

func boarding(data:Dictionary) -> Dictionary:
	var info := tour(data)
	if info.is_empty() or not info.Script.WorldTour.Image:return {}
	var blob:=Marshalls.base64_to_raw(info.Script.WorldTour.Image)
	if blob.size()!=0x122c or blob.decode_s32(0x138)!=9:return {}
	for i in absi(blob.decode_s32(0xe8)):
		var person_id:=blob.decode_s32(0xec+4*i)
		var people: Array=data.VisitorState.Visitors.People.filter(func(p):return p.Id==person_id)
		if people.size()!=1:continue
		var rider=people[0]
		if rider.RideId!=info.Ride.Id or rider.State!=20 or rider.Owed<=0 or rider.Owed!=info.Ride.Price:continue
		return {"guest":rider,"model":blob.decode_s32(0x11c),"seat":(blob.decode_s32(0x134)+i+1)%9+1,"phase":blob.decode_s32(0xdc)}
	return {}

func find_flight()->bool:
	var deadline:=int(loader.ParkTurn)+5000
	var last:=-1
	while loader.ParkTurn<deadline:
		await frames(6)
		var data:=read_tour_park()
		var ride:=tour(data)
		if ride.is_empty():return stop("connected Jurassic Tours")
		var onboard:=boarding(data)
		if last<0 or int(loader.ParkTurn)-last>200:
			last=int(loader.ParkTurn)
			print("WORLD_TOUR_WAIT ",last," ",ride.Ride.Queue.size()," ",ride.Ride.Customers," ",ride.Script.Machine.InstructionPointer," ",ride.Script.Machine.Variables)
		if onboard.is_empty() or onboard.phase<2:continue
		print("WORLD_TOUR_ONBOARD ",onboard.guest.Id," ",onboard.guest.Owed," ",onboard.model," ",onboard.seat," ",onboard.phase," ",data.Turn)
		shot("02_departure")
		return await save_checkpoint("W")
	return stop("paid flight to leave the platform")

func follow_flight(disk:Dictionary)->bool:
	var start:=boarding(disk)
	if start.is_empty():return stop("W saved aboard")
	var initial:=tour(disk)
	var clips: Array = initial.Script.get("BirdClips",[])
	if not clips.any(func(c):return c.Channel==start.model and int(c.Index) in [4,5]):return stop("flying bird clip saved at departure")
	var path := "JurassicTours_%d/Bird_%d"%[initial.Ride.Id,start.model]
	var model:=loader.get_node_or_null(path) as Node3D
	if not model or not model.is_visible_in_tree() or model.get_child_count()==0:return stop("bird visible after reload")
	var origin:=model.global_position
	var distance:=0.0
	var seen:=false
	var wing_time:=-1.0
	var wing_changes:=0
	# A changing clip clock alone cannot prove a moving mesh. Compare the
	# local vertices. UploadPose rebuilds the surfaces of a single MD2 mesh.
	var mesh_start:Dictionary={}
	var moved_parts:Dictionary={}
	var views:=0
	var head_samples:=0
	var seat_origin:=Vector3.ZERO
	var drift:=0.0
	var prior_camera:=root.get_camera_3d()
	var observer:=Camera3D.new()
	root.add_child(observer)
	observer.current=true
	var deadline:=int(loader.ParkTurn)+4500
	while loader.ParkTurn<deadline:
		await frames(5)
		var data:=read_tour_park()
		var info:=tour(data)
		if info.is_empty() or info.Ride.Id!=initial.Ride.Id or info.Script.WorldTour.Registry!=initial.Script.WorldTour.Registry:return stop("same restored station")
		var people:Array=data.VisitorState.Visitors.People.filter(func(p):return p.Id==start.guest.Id)
		if people.size()!=1:return stop("same visitor")
		var person=people[0]
		if person.State==20 and person.RideId==initial.Ride.Id:
			if person.Cash!=start.guest.Cash or person.Spent!=start.guest.Spent or person.Owed!=start.guest.Owed:return stop("no duplicate fare")
			distance=maxf(distance,model.global_position.distance_to(origin))
			var current:=boarding(data)
			if not current.is_empty() and current.guest.Id==person.Id and (current.model!=start.model or current.seat!=start.seat):
				return stop("same seat and bird in flight")
			for clip in info.Script.get("BirdClips",[]):
				if clip.Channel==start.model and int(clip.Index) in [4,5] and clip.Playing and clip.Loop:
					if wing_time>=0 and clip.Elapsed!=wing_time: wing_changes+=1
					wing_time=clip.Elapsed
			var centre:=model.global_position
			observer.look_at_from_position(centre+Vector3(14,11,19),centre)
			if distance>55 and not current.is_empty() and current.phase in [2,3,4,5]:
				seen=true
				for part:MeshInstance3D in model.find_children("*","MeshInstance3D",true,false):
					if not part.is_visible_in_tree() or not part.mesh:continue
					if moved_parts.has(part):continue
					var vertices:=PackedVector3Array()
					for index in part.mesh.get_surface_count():
						vertices.append_array(part.mesh.surface_get_arrays(index)[Mesh.ARRAY_VERTEX])
					if vertices.is_empty():continue
					if not mesh_start.has(part):mesh_start[part]=vertices
					var old:PackedVector3Array=mesh_start[part]
					if old.size()!=vertices.size():return stop("bird topology")
					for j in vertices.size():
						if old[j].distance_to(vertices[j])>0.01:
							moved_parts[part]=true
							break
				var head:=park_visitors.get_node_or_null("visitor_%d"%person.Id) as Sprite3D
				if head and head.is_visible_in_tree() and head.texture:
					var here:=model.to_local(head.global_position)
					if head_samples==0:seat_origin=here
					drift=maxf(drift,seat_origin.distance_to(here))
					head_samples+=1
				if views in [2,6,12,25,48]:
					shot("03_flight_%02d"%views)
				views+=1
		elif person.Ridden[0]==initial.Ride.Id:
			print("WORLD_TOUR_RENDER ",moved_parts.size(),"/",mesh_start.size()," meshes, head frames ",head_samples," seat ",seat_origin," drift ",drift)
			prior_camera.current=true
			observer.queue_free()
			if moved_parts.is_empty() or head_samples<2:return stop("animated bird geometry and mounted visitor")
			if wing_changes<2:return stop("looping wing animation advanced")
			print("WORLD_TOUR_WINGS ",start.model," ",wing_changes)
			if not seen or person.Owed!=0 or person.RidesTried!=start.guest.RidesTried+1 or person.Spent-start.guest.Spent!=start.guest.Owed or start.guest.Cash-person.Cash!=start.guest.Owed:
				return stop("paid once on return")
			if info.Ride.Customers<=initial.Ride.Customers or info.Ride.Takings-initial.Ride.Takings<start.guest.Owed:return stop("station income")
			await frames(5)
			var released=read_tour_park().VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)[0]
			if released.State==20 or released.ChainIndex<0 or released.Cash!=person.Cash or released.Spent!=person.Spent:return stop("returned to the path")
			print("WORLD_TOUR_RECEIPT ",person.Id," ",info.Ride.Id," ",start.guest.Owed," ",person.Spent-start.guest.Spent," ",distance," ",data.Turn)
			shot("04_return")
			return true
	return stop("Jurassic Tours landing")
