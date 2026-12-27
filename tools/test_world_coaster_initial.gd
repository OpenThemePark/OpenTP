# Disposable park. Expected contact Y is relative to each separate datum.
extends SceneTree

const PARKS := {"jungle":[1180,1185,1190],"hallow":[2180,2185,2190],
	"space":[3180,3185,3190],"fantasy":[4180,4185,4190]}
const CONTACTS := {
	1180:[12.042,12.042,12.042],1185:[20,20,20],1190:[29,29,29],
	2180:[4,2.042,4],2185:[14,14,14],2190:[5,3.5,5],
	3180:[44.086,44.082,44.086],3185:[17.426,21.559,42.319],3190:[12.042,12.042,12.042],
	4180:[11.078,11.078,11.078],4185:[12.695,12.695,12.695],4190:[10,7.091,10]}

func _initialize():
	run.call_deferred()

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or not PARKS.has(args[0]):
		quit(2)
		return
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
	for id in PARKS[args[0]]:
		for turn in 4:
			var draft = loader.DebugInitialCoaster(id, turn, Vector2i(44,40))
			if not draft:
				print("WORLD_NO_DRAFT ",id," ",turn)
				continue
			var station = draft.get_meta("audit_station")
			var points:PackedVector3Array = station.get_meta("coaster_station")
			var rail:PackedVector3Array = draft.get_meta("audit_knots")
			var ok:bool = draft.get_meta("audit_fit") and rail.size()==4 and points.size()==3
			var direction:Vector3 = points[2]-points[0]
			direction.y = 0
			direction = direction.normalized()
			var worst := absf(points[1].y-station.global_position.y-CONTACTS[id][1])
			for k in 3:
				if rail.size()==4: worst=maxf(worst,rail[k+1].distance_to(points[k]))
				if k==1:continue
				var centre:Vector3 = loader.MapTileCentre(loader.MapTileAt(points[k]))
				worst=maxf(worst,Vector2(centre.x-points[k].x,centre.z-points[k].z).length())
				var found := 0
				for part in draft.get_children():
					if not part is MeshInstance3D or str(part.get_meta("dbg_model","")).to_lower()!="stdpylon.md2":continue
					var p:Vector3 = part.to_global(Vector3(5,0,-5) if id==1190 else Vector3.ZERO)
					var delta:Vector3 = p-points[k]
					if Vector2(delta.x,delta.z).length()>.01:continue
					worst=maxf(worst,absf(-delta.y-CONTACTS[id][k]))
					var forward:Vector3 = -part.global_basis.z.normalized()
					if forward.dot(direction)<.99999 or part.mesh.get_faces().is_empty():ok=false
					found+=1
				if found!=1:ok=false
			ok=ok and worst<.002
			print("WORLD_CONTACT ",id," ",turn," error ",worst," fit ",draft.get_meta("audit_fit")," ok ",ok)
			if not ok:errors+=1
			if turn==0 or not ok:
				camera.look_at_from_position(points[1]+Vector3.UP*33+direction.cross(Vector3.UP)*85,points[1])
				await process_frame
				await process_frame
				RenderingServer.force_draw(false)
				root.get_texture().get_image().save_png(args[1]+"/"+str(id)+"_"+str(turn)+".png")
			loader.ClearTrackDraft()
			station.free()
			await process_frame
			tested+=1
	print("WORLD_STATIONS ",args[0]," tested ",tested," errors ",errors)
	quit(0 if tested==12 and errors==0 else 1)
