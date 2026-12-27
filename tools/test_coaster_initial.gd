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
	var tested := 0
	var errors := 0
	var types = loader.DebugCoasterTypes()
	for id in types:
		for turn in 4:
			var draft = loader.DebugInitialCoaster(id,turn,Vector2i(44,40))
			if not draft:
				print("NO_DRAFT ",id," ",turn)
				continue
			var station = draft.get_meta("audit_station")
			if id==3185:
				for frame in 50:await process_frame
			var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,draft)
			if not draft.get_meta("audit_fit") or real.is_empty() or real.buried>0:
				errors+=1
			var points:PackedVector3Array=station.get_meta("coaster_station")
			if not check_contacts(draft,station,id,turn,points):errors+=1
			if id==3185 and not check_wheels(draft,turn,points):
				print("KING_WHEEL_FAIL ",turn)
				errors+=1
			if not report_feet(loader,draft,id,turn,points):errors+=1
			var axis:Vector3=(points[2]-points[0]).normalized()
			if turn == 0 or errors>0:
				camera.look_at_from_position(points[1]+Vector3.UP*24+axis.cross(Vector3.UP)*72,points[1])
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/"+str(id)+"_"+str(turn)+".png")
			if id==3185:
				camera.look_at_from_position(points[2]+Vector3.UP*11+axis*24+axis.cross(Vector3.UP)*26,points[2]-Vector3.UP*5)
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/wheel_"+str(turn)+".png")
			loader.ClearTrackDraft()
			station.free()
			await process_frame
			tested+=1
	print("INITIAL_STATION ",args[0]," tested ",tested," of ",types.size()*4," errors ",errors)
	quit(0 if tested==types.size()*4 and tested>0 and errors==0 else 1)

# Measure the real mesh vertices in the parked station frame. A single
# support can contain a separate base and head. Keep their combined range.
func report_feet(loader:Node, draft:Node3D, id:int, turn:int, ends:PackedVector3Array) -> bool:
	var lo:=[INF,INF,INF]
	var base:=[INF,INF,INF]
	var hi:=[-INF,-INF,-INF]
	var height:=[-INF,-INF,-INF]
	var focus:=[Vector3.ZERO,ends[0],ends[2]]
	for part in draft.get_children():
		if not part is MeshInstance3D or not part.has_meta("dbg_model") or not part.mesh:continue
		var b:Vector3=part.to_global(part.mesh.get_aabb().get_center())
		var index:=0
		for k in [1,2]:
			var d:Vector3=b-focus[k]
			if Vector2(d.x,d.z).length()<6.0:index=k
		for v:Vector3 in part.mesh.get_faces():
			var p:Vector3=part.to_global(v)
			base[index]=minf(base[index],p.y-part.global_position.y)
			var h:float=loader.DebugGroundClearance(p)
			if not is_finite(h):continue
			lo[index]=minf(lo[index],h)
			hi[index]=maxf(hi[index],h)
			height[index]=maxf(height[index],p.y)
	print("DRAFT_SUPPORT ",id," ",turn," feet ",lo," tops ",hi," relative ",height[1]-ends[0].y," ",height[2]-ends[2].y)

	# Tight against the original MD2 footing. The model pivot of Sinbad
	# has a horizontal offset, and the King Tut wheel has its own legs.
	var expected:float=-0.02978 if id==3185 else (0.009995 if id in [3190,4150] else 0.0)
	print("DRAFT_BASE ",id," ",turn," ",base)
	for k in 3:
		if not is_finite(lo[k]) or hi[k]<=0 or absf(base[k]-expected)>0.002:return false
	return true

# Both exposed 3185 wheels lie in XY. Project the actual rendered vertices
# along and across the station's rail. A quarter turn swaps the two spans.
func check_wheels(draft:Node3D, turn:int, ends:PackedVector3Array)->bool:
	var forward:Vector3=ends[2]-ends[0]
	forward.y=0
	forward=forward.normalized()
	var across:=forward.cross(Vector3.UP)
	for k in [0,2]:
		var seen:=0
		for part in draft.get_children():
			if not part is MeshInstance3D or not part.mesh or str(part.get_meta("dbg_model","")).to_lower()!="pylon.md2":continue
			var offset:Vector3=part.global_position-ends[k]
			if Vector2(offset.x,offset.z).length()>.01:continue
			var lo:=Vector2(INF,INF)
			var hi:=-lo
			for v:Vector3 in part.mesh.get_faces():
				var p:Vector3=part.to_global(v)-ends[k]
				var q:=Vector2(p.dot(forward),p.dot(across))
				lo=lo.min(q)
				hi=hi.max(q)
			var span:=hi-lo
			print("KING_WHEEL ",turn," end ",k," thickness ",span.x," diameter ",span.y)
			if not span.is_finite() or absf(span.x-.723276)>.005 or absf(span.y-9.894092)>.005:return false
			seen+=1
		if seen!=1:return false
	return true

# Expected heights relative to each separate datum, from the station
# hierarchy, 00476f02 and the two ends of the pylon L animation.
func check_contacts(draft:Node3D, station:Node3D, id:int, turn:int, points:PackedVector3Array)->bool:
	var lifts:={1185:16.8973465,1190:11.999606,2123:11.077963,2180:11.077963,2190:11.077963,3185:25.49479,3190:10.0,
		4105:11.12299,4110:11.07796,4112:13.28057,4150:17.78708,4160:5.42792,4170:22.99517,4185:11.07796,
		4201:21.71023,4208:16.94187,4300:13.97379,4500:20.0}
	if not lifts.has(id):return false
	var centre:float=lifts[id]
	var outside:={3190:11.0,4112:13.28679,4150:13.65898,4160:8.729181,4208:23.0,4300:13.98345}
	var height:float=outside.get(id,centre)
	var worst:=absf(points[1].y-station.global_position.y-centre)
	for k in [0,2]:
		var seen:=false
		for part in draft.get_children():
			if not part is MeshInstance3D or not part.has_meta("dbg_model") or not part.mesh:continue
			var delta:Vector3=part.to_global(part.mesh.get_aabb().get_center())-points[k]
			if Vector2(delta.x,delta.z).length()>=6.0:continue
			var file:=str(part.get_meta("dbg_model")).to_lower()
			if id==4110 and file!="pole.md2":return false
			if id in [4208,4500]:
				var forward:Vector3=points[2]-points[0]
				forward.y=0
				var dot:float=(-part.global_basis.z).normalized().dot(forward.normalized())
				print("SINGLE_AXIS ",id," turn ",turn," end ",k," dot ",dot)
				if file!="pylon.md2" or dot<.99999:return false
			seen=true
			worst=maxf(worst,absf(points[k].y-part.global_position.y-height))
		if not seen:return false
	print("STATION_HEIGHT ",id," turn ",turn," error ",worst)
	return is_finite(worst) and worst<.002
