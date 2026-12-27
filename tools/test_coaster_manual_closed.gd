# Run in a disposable fresh park. Each placement uses the same unreserved tiles.
extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var args := OS.get_cmdline_user_args()
	var seen := ConfigFile.new()
	seen.set_value("arrivals",args[0],true)
	seen.set_value("campaign","briefed",0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 12: await process_frame
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.current = true
	var id := 1185 if args[0]=="science" else 4170
	var editor = loader.DebugManualCoaster(id,Vector2i(44,40))
	if not editor:
		print("FAIL no station on a free stretch")
		quit(1)
		return
	var initial:Vector2i=editor.EndTile+Vector2i(0,3 if id==1185 else 6)
	for dx in [0,3,11,14]:
		var tile := initial+Vector2i(0,dx)
		if dx in [0,14]: editor.ChangeLevel(3)
		elif dx==3: editor.ChangeLevel(-3)
		if not editor.AddPylon(tile):
			print("FAIL rejected pylon ",id," ",tile," available ",editor.ValidTiles())
			quit(1)
			return
		print("MANUAL_POINT ",id," ",editor.EndTile)
		await process_frame
	# The station comes from the same disposable placement as the stress preview.
	# Purchase and keep an actual closed track, with the original four supports intact.
	var before:int = loader.ParkBalance
	var start:Vector2i = editor.StartTile
	editor.ChangeLevel(-2)
	if not return_to_station(editor) or not editor.CanLink():
		print("FAIL no eligible return ",editor.EndTile," -> ",start)
		quit(1)
		return
	var count:int = editor.PylonCount
	print("MANUAL_RETURN ",id," ",editor.EndTile," -> ",start," supports ",count)
	if not editor.Finish():
		print("FAIL did not finish, balance ",before)
		quit(1)
		return
	for i in 3: await process_frame
	var candidates := []
	for part in loader.get_children():
		if part.has_node("train") and part.has_meta("coaster_station"):
			candidates.append(part)
	var paid:int = before-loader.ParkBalance
	if candidates.size()!=1 or paid<=0 or loader.DebugCurrentCoasterDraft()!=null:
		print("FAIL expected one paid linked circuit ",candidates.size()," paid ",paid)
		quit(1)
		return
	var track:Node3D = candidates.front()
	var train = track.get_node("train")
	var curve:Curve3D = train.get_meta("debug_rail_curve")
	var points:PackedVector3Array = track.get_meta("coaster_station")
	if not curve or curve.point_count!=count+5 or points.size()!=3 or train.Looping or train.Running or train.get_child_count()==0:
		print("FAIL unexpected train/station topology")
		quit(1)
		return
	for i in 3:
		if track.to_global(curve.get_point_position(i+1)).distance_to(points[i])>0.001:
			print("FAIL displaced station marker ",i)
			quit(1)
			return
	var inclines_ok := verify_inclines(track,curve,id)
	var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,track)
	if real.is_empty():
		quit(1)
		return
	var sample:=preload("res://tools/coaster_clearance.gd").measure(loader,track)
	if sample.is_empty() or sample.buried>0:
		print("FAIL closed height field")
		quit(1)
		return
	print("MANUAL_CLOSED_FLOOR ",id," ",real.minimum," ",real.buried," paid ",paid)
	var p:Vector3=real.lowest
	camera.look_at_from_position(p+Vector3(-3,9,24),p)
	await process_frame
	RenderingServer.force_draw(false)
	root.get_texture().get_image().save_png(args[1]+"/closed_"+args[0]+".png")
	# No rider or visitor injection. Start the regular one-lap train on the
	# purchased geometry and check every frame including its return to the station.
	var car:Node3D = train.get_child(0)
	var parked:Vector3 = car.global_position
	var length := curve.get_baked_length()
	var begin := curve.get_closest_offset(curve.get_point_position(5))
	var end := curve.get_closest_offset(curve.get_point_position(6))
	var previous:float = train.Travelled
	var travelled := 0.0
	var worst := 0.0
	var alignment := 1.0
	var trough := 0
	var captured := false
	var frames := 0
	train.Launch()
	while train.Running and frames<5000:
		await process_frame
		frames+=1
		var distance:float = train.Travelled
		travelled+=fposmod(distance-previous,length)
		previous=distance
		var expected := track.to_global(curve.sample_baked(distance,true))
		var next := track.to_global(curve.sample_baked(fposmod(distance+1.0,length),true))
		worst=maxf(worst,car.global_position.distance_to(expected))
		alignment=minf(alignment,(-car.global_basis.z).normalized().dot((next-expected).normalized()))
		if distance>begin and distance<end:
			trough+=1
			if trough==1:
				var target := track.to_global(curve.sample_baked((begin+end)*0.5,true))
				camera.look_at_from_position(target+Vector3(-12,18,55),target)
			if not captured and distance>=(begin+end)*0.5:
				captured=true
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/train_"+args[0]+".png")
	print("MANUAL_LAP ",id," frames ",frames," trough ",trough," length ",length," travelled ",travelled," error ",worst," axis ",alignment," dock ",parked.distance_to(car.global_position))
	var ok:bool = not train.Running and trough>0 and absf(length-travelled)<0.02 and worst<0.001 and alignment>0.9999 and parked.distance_to(car.global_position)<0.001
	ok=ok and inclines_ok and real.buried==0 and real.minimum>0
	print(("MESH_CLEARANCEOK " if ok else "FAIL "),args[0]," closed")
	quit(0 if ok else 1)

func return_to_station(editor) -> bool:
	var start:Vector2i = editor.StartTile
	var end:Vector2i = editor.EndTile
	for width in [8,6,11]:
		for side in [-1,1]:
			var goals:Array[Vector2i]=[end+Vector2i(side*5,2),end+Vector2i(side*width,-3)]
			var y:=end.y-9
			while y>start.y+1:
				goals.append(Vector2i(start.x+side*width,y))
				y-=6
			goals.append(start+Vector2i(side*width,-2))
			goals.append(start+Vector2i(side*4,-5))
			goals.append(start+Vector2i(0,-5))
			for target in goals:
				var best:Vector2i=editor.EndTile
				var score:=INF
				for cell:Vector2i in editor.ValidTiles():
					if cell.x==start.x and cell.y>=start.y and cell.y<=end.y: continue
					var d:=Vector2(cell-target).length_squared()
					if d>=score: continue
					var used:=false
					for i in editor.PylonCount:
						if cell==editor.TileAt(i): used=true
					if not used:
						score=d
						best=cell
				if score>36 or not editor.AddPylon(best): break
				if editor.CanLink():
					for j in range(4,editor.PylonCount):
						print("MANUAL_RETURN_POINT ",j," ",editor.TileAt(j))
					return true
			while editor.PylonCount>4: editor.Undo()
	return false

# Both original StdPyloni clips have two marker rotations (-45°, +45°)
# at ticks 0 and 20, and fInclineAnimMultiplier 3. Their deformed rim
# is slightly oblique even at rest. Test head and axis independently.
func verify_inclines(track:Node3D,curve:Curve3D,id:int) -> bool:
	var expected := [[0.58504313,0.43878233,0.46449852],[-0.51703250,-0.38777438,-0.42064875]] if id==1185 else [[0.63095707,0.47321780,0.49415988],[-0.54242444,-0.40681833,-0.44238300]]
	var ok:=true
	for i in [5,6]:
		var here:=curve.get_point_position(i)
		var prev:Vector3=curve.get_point_position(i-1)
		var after:Vector3=curve.get_point_position(i+1)
		var request:=((after-here).normalized()-(prev-here).normalized()).normalized()
		var angle:float=-asin(clampf(request.y,-1.0,1.0))
		var along:=Vector3(request.x,0,request.z).normalized()
		var target:float=lerpf(-PI/4,PI/4,clampf(0.5+angle*3.0/TAU,0,1))
		var axis:Vector3=along*cos(target)+Vector3.DOWN*sin(target)
		var arrival:Vector3=-curve.get_point_in(i).normalized()
		var departure:Vector3=curve.get_point_out(i).normalized()
		var a:float=arrival.dot(axis)
		var d:float=departure.dot(axis)
		var measured:=INF
		var forward:=0.0
		var found:=0
		for child in track.get_children():
			if not child is MeshInstance3D or not str(child.get_meta("dbg_model","")).to_lower().ends_with("stdpylon.md2"): continue
			var offset:Vector3=child.global_position-track.to_global(here)
			offset.y=0
			if offset.length()>0.05: continue
			var h:Vector3=-child.global_basis.z.normalized()
			forward=h.dot(track.global_basis*along)
			# Native +Z becomes local -Z in Godot. Average both upper
			# corners of each edge to remove the transverse bank.
			var rim:=[-INF,-INF,-INF,-INF]
			var edge_z:=[0.0,0.0,0.0,0.0]
			for point:Vector3 in child.mesh.get_faces():
				var k:=int(point.x>0)+2*int(point.z<0)
				if point.y>rim[k]:
					rim[k]=point.y
					edge_z[k]=point.z
			if -INF in rim: continue
			var span:float=(edge_z[0]+edge_z[1]-edge_z[2]-edge_z[3])*0.5
			if absf(span-7.0)>0.001: continue
			var rise:float=(rim[0]+rim[1]-rim[2]-rim[3])*0.5
			measured=atan2(rise,span)
			found+=1
		var ref:Array=expected[i-5]
		print("MANUAL_AXIS ",id," ",i," input ",angle," marker ",target," rim ",measured," in ",a," out ",d," heading ",forward," heads ",found)
		ok=ok and found==1 and forward>0.99999 and minf(a,d)>0.99999 and absf(angle-ref[0])<0.001 and absf(target-ref[1])<0.001 and absf(measured-ref[2])<0.001
	return ok
