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
		# Use the actual blue boxes from ShowGhost, before committing each of the
		# two low/high supports. The latter must not include the previous span.
		var samples := PackedVector3Array()
		var real:Dictionary = {}
		if dx in [11,14]:
			var ghost:Node3D = editor.DebugTrackGhost(tile)
			if not ghost:
				print("FAIL no eligible hover ",tile)
				quit(1)
				return
			var faces:=PackedVector3Array()
			for part:MeshInstance3D in ghost.get_children():
				if part.is_queued_for_deletion(): continue
				for point:Vector3 in part.mesh.get_faces():
					faces.append(part.to_global(point))
				var half:float = (part.mesh as BoxMesh).size.z*0.5
				samples.append(part.to_global(Vector3(0,0,half)))
				samples.append(part.to_global(Vector3(0,0,-half)))
			if faces.is_empty():
				print("FAIL no blue boxes")
				quit(1)
				return
			# Pass the triangles in world space to the same floor oracle that
			# checks the committed mesh. No artificial geometry is made visible.
			var proxy:=Node3D.new()
			root.add_child(proxy)
			proxy.visible=false
			var arrays:=[]
			arrays.resize(Mesh.ARRAY_MAX)
			arrays[Mesh.ARRAY_VERTEX]=faces
			var mesh:=ArrayMesh.new()
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			var instance:=MeshInstance3D.new()
			instance.mesh=mesh
			proxy.add_child(instance)
			real=preload("res://tools/coaster_floor_triangles.gd").measure(loader,proxy)
			var fallback:=preload("res://tools/coaster_clearance.gd").measure(loader,proxy)
			proxy.queue_free()
			if real.is_empty() or fallback.is_empty() or fallback.buried>0:
				print("FAIL no measurement")
				quit(1)
				return
			print("HOVER_FLOOR ",id," ",dx," triangle ",real.minimum," sampled ",fallback.minimum," buried ",real.buried," boxes ",samples.size()/2)
			var p:Vector3=real.lowest
			camera.look_at_from_position(p+Vector3(-3,9,24),p)
			RenderingServer.force_draw(false)
			root.get_texture().get_image().save_png(args[1]+"/hover_"+str(dx)+".png")
		if not editor.AddPylon(tile):
			print("FAIL rejected pylon ",id," ",tile)
			quit(1)
			return
		if not samples.is_empty():
			var draft:Node3D = loader.DebugCurrentCoasterDraft()
			var curve:Curve3D = draft.get_meta("debug_open_rail")
			var err:=0.0
			for sample in samples:
				var point := draft.to_local(sample)
				err=maxf(err,point.distance_to(curve.get_closest_point(point)))
			print("HOVER_VS_COMMITTED ",id," ",dx," max_error ",err)
			if real.buried>0 or real.minimum<=0 or err>0.02:
				print("FAIL embedded or divergent ghost ",tile)
				quit(1)
				return
		await process_frame
	print("HOVER_OK ",args[0])
	quit(0)
