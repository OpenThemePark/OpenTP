# Godot .NET --fixed-fps 30 --script res://tools/capture_route_rides.gd -- hallow /absolute/output/dir rides/haunt
# Needs a graphics device. Places catalog objects and seeks their clips to show route following.
extends SceneTree

func _initialize():
	start.call_deferred()

func bounds(item):
	var box = AABB()
	var first = true
	for mesh in item.find_children("*","MeshInstance3D",true,false):
		if not mesh.is_visible_in_tree() or mesh.mesh == null: continue
		for i in mesh.mesh.get_surface_count():
			for v in mesh.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX]:
				var w = mesh.global_transform * v
				if first:
					box = AABB(w, Vector3.ZERO)
					first = false
				else: box = box.expand(w)
	return box

func start():
	var args = OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 4: await process_frame
	var camera = Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)
	for id in args.slice(2):
		var item
		for n in range(128*128):
			item = loader.PlaceCatalogObjectAtTileById(id, n % 128, n / 128)
			if item: break
		if not item:
			print("NO_PLACEMENT ", id)
			continue
		for i in 90: await process_frame
		var still = bounds(item)
		var reach = maxf(still.size.length(), 40.0)
		camera.global_position = still.get_center() + Vector3(0.7, 0.8, 1.0).normalized() * reach * 1.4
		camera.look_at(still.get_center())
		var clips = item.find_children("*_compact_anim","Node",true,false)
		print("PLACED ", id, " box=", still, " clips=", clips.map(func(c): return str(c.name)))
		var shots = 0
		for clip in clips:
			if shots >= 3 or not loader.CanControlAnimation(clip): continue
			var name = str(clip.name).trim_suffix("_compact_anim")
			if not name.to_lower().right(1) in ["m","s","r","e"]: continue
			shots += 1
			loader.SeekAnimation(clip, 0.5)
			for layer in root.find_children("*","CanvasLayer",true,false): layer.visible = false
			camera.make_current()
			await process_frame
			camera.make_current()
			await RenderingServer.frame_post_draw
			var file = "%s/%s_%s_%s.png" % [args[1], args[0], id.get_file(), name]
			root.get_texture().get_image().save_png(file)
			print("SHOT ", file, " box=", bounds(item))
	quit(0)
