# Launch a lap only in a disposable copy. The first live snapshot has
# to equal the save. Arguments are park name and an empty output folder.
extends "res://tools/test_campaign_replay.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["science","arabian"]:
		quit(2)
		return
	var level := args[0]
	out = args[1]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel==level,600,"park"):return
	var source := "user://saves/Astra/"+level
	var files:=Array(DirAccess.get_files_at(source)).filter(func(f):return f.ends_with(".otpsave"))
	if files.size()!=1:return stop("one source save in isolated profile")
	var expected=JSON.parse_string(FileAccess.get_file_as_string(source.path_join(files[0])))
	var actual=JSON.parse_string(loader.CapturePark())
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if actual[field]!=expected[field]:return stop("first frame "+field)
	await frames(120)
	var count:=0
	for obj in expected.Objects:
		if obj.get("Track") and obj.Track.get("Closed",false):
			count+=1
			print("ACTUAL_TRACK ",level," ",obj.TypeId," ",obj.TopLeft," pylons=",obj.Track.Pylons.size())
	var found:=0
	var ok:=true
	for train in loader.find_children("train","Node3D",true,false):
		if not train.has_meta("track_loops"):continue
		found+=1
		if not await check_train(train,level+"_"+str(found)):ok=false
	if not ok or not count or count!=found:return stop("saved rail clearance, expected "+str(count)+" found "+str(found))
	print("ACTUAL_OK ",level," turn=",expected.Turn," tracks=",found)
	quit(1 if failed else 0)

const Ground=preload("res://tools/coaster_ground_layers.gd")

func packed(parts:Array) -> PackedVector3Array:
	var xyz:=PackedVector3Array()
	for part:MeshInstance3D in parts:
		xyz.append_array(part.global_transform*part.mesh.get_faces())
	return xyz

func check_train(train, label:String) -> bool:
	var holder:Node3D=train.get_parent()
	var station:Node3D
	for site in loader.get_node("rides").find_children("*","Node3D",true,false):
		if loader.TrainOf(site)==train:
			station=site
			break
	if not station:
		for site in loader.get_node("rides").get_children():
			if site is Node3D and loader.TrainOf(site)==train:station=site
	var ground=Ground.new()
	ground.read_ground(loader,station)
	var rails:=[]
	for part in holder.get_children():
		if part is MeshInstance3D and part.transform==Transform3D.IDENTITY and not part.has_meta("dbg_model") and part.mesh and part.is_visible_in_tree():
			rails.append(part)
	var result:Dictionary=ground.measure(label+"_rail",packed(rails))
	if not is_finite(result.minimum) or train.Looping or train.get_child_count()==0:return false
	var low:Vector3=result.point
	var parts:=[]
	for car in train.get_children():
		var old:=parts.size()
		for part in car.find_children("*","MeshInstance3D",true,false):
			if part.is_visible_in_tree() and part.mesh:
				parts.append(part)
		if parts.size()==old:return false
	var cam:=Camera3D.new()
	root.add_child(cam)
	cam.current=true
	cam.fov=57
	cam.look_at_from_position(low+Vector3(-19,6,26),low)
	var closest:=INF
	var closest_faces:=PackedVector3Array()
	var smallest:=INF
	var smallest_faces:=PackedVector3Array()
	var checks:=0
	var steps:=0
	var worst_bound:=INF
	var ok:bool=result.ok
	var started:=false
	# Finish any saved departure. Use one explicit lap on this disposable copy.
	while train.Running and steps<5000:
		await process_frame
		steps+=1
	if train.Running:return false
	var lead:Node3D=train.get_child(0)
	var start:=lead.global_position
	steps=0
	train.Launch()
	while train.Running and steps<5000:
		await process_frame
		steps+=1
		var distance:=lead.global_position.distance_to(low)
		if distance<closest:
			closest=distance
			closest_faces=packed(parts)
			if distance<12.0:shot(label+"_car_low")
		if lead.global_position.distance_to(start)>10.0:started=true
		var bound:=INF
		for part:MeshInstance3D in parts:
			var box:AABB=part.global_transform*part.mesh.get_aabb()
			var high:float=ground.upper(box)
			if not is_finite(high):return false
			bound=minf(bound,box.position.y-high)
		worst_bound=minf(worst_bound,bound)
		if bound<=smallest or bound<=0.0:
			checks+=1
			var detail:Dictionary=ground.measure(label+"_candidate_"+str(steps),packed(parts))
			if not detail.ok:ok=false
			if detail.minimum<smallest:
				smallest=detail.minimum
				smallest_faces=packed(parts)
	var exact:Dictionary=ground.measure(label+"_at_min_rail",closest_faces)
	var minimum:Dictionary=ground.measure(label+"_min_car",smallest_faces)
	# A legacy save retains its old arc distance. Record that first difference
	# separately. The current station must be identical on successive returns.
	if train.Running or not started:return false
	var dock:Vector3=lead.global_position
	var dock_at:float=train.Travelled
	var saved_delta:=dock.distance_to(start)
	print("ACTUAL_RESTORE ",label," saved_to_dock=",saved_delta," dock_offset=",dock_at)
	var repeat_steps:=0
	var left:=false
	train.Launch()
	while train.Running and repeat_steps<5000:
		await process_frame
		repeat_steps+=1
		if lead.global_position.distance_to(dock)>10.0:left=true
	if not left or train.Running or absf(train.Travelled-dock_at)>.001:return false
	print("ACTUAL_LAP ",label," steps=",steps," cars=",train.get_child_count()," models=",parts.size()," near=",closest," rail_min=",result.minimum," at_low=",exact.minimum," candidates=",checks," lowest_bound=",worst_bound," min_all_frames=",minimum.minimum," came_back=",lead.global_position.distance_to(dock))
	cam.queue_free()
	return ok and started and not train.Running and closest<12.0 and exact.ok and minimum.ok and lead.global_position.distance_to(dock)<0.001
