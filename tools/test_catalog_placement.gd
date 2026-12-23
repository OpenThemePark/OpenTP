# Godot .NET --headless --fixed-fps 30 --script res://tools/test_catalog_placement.gd -- jungle
# Places every catalog object once and reports lost geometry and unbound clips.
# Windowed, a second argument also saves two screenshots per object:
# -- jungle /absolute/output/dir [catalog ids...]
extends SceneTree

var camera: Camera3D
var out := ""

func _initialize():
	start.call_deferred()

# Drawn triangles only: hidden nodes keep their vertices but lose their indices.
func drawn(item):
	var box = AABB()
	var count = 0
	for mesh in item.find_children("*","MeshInstance3D",true,false):
		if mesh.mesh == null or not mesh.is_visible_in_tree(): continue
		for i in mesh.mesh.get_surface_count():
			var arrays = mesh.mesh.surface_get_arrays(i)
			var v = arrays[Mesh.ARRAY_VERTEX]
			var idx = arrays[Mesh.ARRAY_INDEX]
			for t in range(0, idx.size(), 3):
				if idx[t] == idx[t+1] and idx[t] == idx[t+2]: continue
				for k in 3:
					var w = mesh.global_transform * v[idx[t+k]]
					box = AABB(w, Vector3.ZERO) if count == 0 and k == 0 else box.expand(w)
				count += 1
	return [count, box]

func shot(item, name):
	if out == "": return
	var box = drawn(item)[1]
	if box.size == Vector3.ZERO: box = AABB(item.global_position, Vector3(20, 20, 20))
	camera.global_position = box.get_center() + Vector3(0.45, 0.65, 1.0).normalized() * maxf(box.size.length(), 25.0) * 1.35
	camera.look_at(box.get_center())
	for layer in root.find_children("*","CanvasLayer",true,false): layer.visible = false
	camera.make_current()
	await process_frame
	camera.make_current()
	await RenderingServer.frame_post_draw
	var image = root.get_texture().get_image()
	if OS.get_cmdline_user_args().size() <= 2: image.resize(480, 270)
	image.save_png("%s/%s.png" % [out, name])

func start():
	var args = OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	for i in 6: await process_frame
	if args.size() > 1:
		out = args[1]
		camera = Camera3D.new()
		camera.far = 5000.0
		root.add_child(camera)
	var ids = []
	for template in loader.get_node("_placement_templates").get_children():
		ids.append(str(template.get_meta("dbg_catalog_id", "")))
	ids.sort()
	if args.size() > 2: ids = args.slice(2)
	var placed = 0
	var broken = 0
	for id in ids:
		var item
		# Freed objects keep their footprint, so each search finds the next free spot.
		for n in range(128*128):
			item = loader.PlaceCatalogObjectAtTileById(id, n % 128, n / 128)
			if item: break
		if not item:
			print("NO_PLACEMENT ", id)
			continue
		placed += 1
		print("OBJECT ", id)
		var name = id.replace("/", "_")
		var empty = false
		for step in [[45, "a"], [420, "b"]]:
			for i in step[0]: await process_frame
			var now = drawn(item)
			empty = empty or now[0] == 0
			var box = now[1]
			print("STATE ", id, " ", step[1], " triangles=", now[0], " size=", box.size.round(), " offset=", (box.position - item.global_position).round())
			await shot(item, "%s_%s" % [name, step[1]])
		for clip in item.find_children("*_compact_anim","Node",true,false):
			if clip.get_meta("dbg_anim_status","") != "bound":
				print("UNBOUND ", id, " ", clip.get_meta("dbg_anim_file",""), " ", clip.get_meta("dbg_anim_status",""))
		if empty:
			broken += 1
			print("EMPTY ", id)
		item.queue_free()
		for i in 3: await process_frame
	print("PLACEMENT_TEST ", args[0], " placed=", placed, "/", ids.size(), " empty=", broken, " passed=", broken == 0)
	quit(0 if broken == 0 else 1)
