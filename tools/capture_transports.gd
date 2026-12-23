# Godot .NET --fixed-fps 30 --script res://tools/capture_transports.gd -- water /absolute/output/dir
# Needs a graphics device. Saves views of each transport while arriving and stopped.
extends SceneTree

func _initialize():
	start.call_deferred()

func centre(item):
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
	root.add_child(scene)
	for i in 4: await process_frame
	var camera = Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)
	var items = {}
	for name in ["bus","heli","mono","seaplane","ferry"]:
		var item = loader.get_node_or_null("features/" + name)
		if item: items[name] = item
	var frame = 0
	for shot in [["arriving", 210], ["stopped", 690], ["later", 1050]]:
		while frame < shot[1]:
			await process_frame
			frame += 1
		for name in items:
			for layer in root.find_children("*","CanvasLayer",true,false): layer.visible = false
			var box = centre(items[name])
			var reach = maxf(box.size.length(), 20.0)
			camera.global_position = box.get_center() + Vector3(0.7, 0.6, 1.0).normalized() * reach * 1.8
			camera.look_at(box.get_center())
			camera.make_current()
			await process_frame
			camera.make_current()
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/%s_%s_%s.png" % [args[1], args[0], name, shot[0]])
			print("SHOT ", name, " ", shot[0], " box=", box)
	quit(0)
