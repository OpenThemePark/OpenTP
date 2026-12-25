# Godot .NET --headless --fixed-fps 30 --script res://tools/test_special_rides.gd -- science
# Windowed, a second argument saves closed/open screenshots: -- science /absolute/output/dir
extends SceneTree

const RIDES = {
	"water": ["dbdrop", "husky", "slghswg", "wspout"],
	"arabian": ["apcoast", "g-spnr", "gokarts", "scorps"],
	"science": ["logmill", "tourride", "vict_hs", "wateride"],
}

func _initialize():
	start.call_deferred()

# Triangles that are actually drawn: hidden nodes are removed from the index buffer.
func drawn(item):
	var count = 0
	var box = AABB()
	var first = true
	for mesh in item.find_children("*","MeshInstance3D",true,false):
		if not mesh.is_visible_in_tree() or mesh.mesh == null: continue
		for i in mesh.mesh.get_surface_count():
			var arrays = mesh.mesh.surface_get_arrays(i)
			var v = arrays[Mesh.ARRAY_VERTEX]
			var idx = arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX] != null else range(v.size())
			for t in range(0, idx.size(), 3):
				if idx[t] == idx[t + 1] and idx[t] == idx[t + 2]: continue
				count += 1
				for k in 3:
					var w = mesh.global_transform * v[idx[t + k]]
					if first:
						box = AABB(w, Vector3.ZERO)
						first = false
					else: box = box.expand(w)
	return [count, box]

func click_open(item):
	for child in item.get_children():
		if not child.has_method("ShowContextMenu"): continue
		child.ShowContextMenu(Vector2(50,50))
		for popup in root.find_children("*","PopupMenu",true,false):
			if not popup.visible: continue
			for index in popup.item_count:
				if popup.get_item_text(index) == "Open":
					popup.id_pressed.emit(popup.get_item_id(index))
					popup.hide()
					return true
			popup.hide()
	return false

func shot(camera, box, file):
	camera.global_position = box.get_center() + Vector3(0.7, 0.8, 1.0).normalized() * maxf(box.size.length(), 40.0) * 1.3
	camera.look_at(box.get_center())
	for layer in root.find_children("*","CanvasLayer",true,false): layer.visible = false
	camera.make_current()
	await process_frame
	camera.make_current()
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(file)

func start():
	var args = OS.get_cmdline_user_args()
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	for i in 120: await process_frame
	var camera = Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)
	var passed = true
	for id in RIDES.get(args[0], []):
		var item = root.find_child(id, true, false)
		var vm = item.get_node_or_null(str(item.name) + "_rse") if item else null
		if vm == null:
			print("RIDE ", id, " vm=false")
			passed = false
			continue
		var closed = drawn(item)
		var closed_special = vm.GetVar("VAR_SPECIAL", -1)
		var frame = closed[1]
		if args.size() > 1: await shot(camera, closed[1], "%s/%s_%s_closed.png" % [args[1], args[0], id])
		var clicked = click_open(item)
		for i in 900: await process_frame
		var opened = drawn(item)
		if args.size() > 1: await shot(camera, opened[1], "%s/%s_%s_open.png" % [args[1], args[0], id])
		var special = vm.GetVar("VAR_SPECIAL", -1)
		# A closed ride only loops clip "o"; opening makes the script request others.
		var requested = str(vm.get_meta("dbg_rse_last_trigger", ""))
		var ok = closed_special == 0 and clicked and special == 1 and requested != "" and not requested.begins_with("11|")
		passed = passed and ok
		print("RIDE ", id, " closed_triangles=", closed[0], " open_triangles=", opened[0], " special=", closed_special, ">", special, " ok=", ok)
	print("SPECIAL_RIDES ", args[0], " passed=", passed)
	quit(0 if passed else 1)
