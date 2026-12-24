# Godot .NET --fixed-fps 30 --script res://tools/test_click_select.gd -- science bellows [/absolute/shots]
# A click opens a ride's or the gate's window, hovering brightens the object, and
# Ctrl+click picks up another copy of a placed object.
extends SceneTree

var failures := 0
var camera: Camera3D
var cursor: Node

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

# Looks straight down on the object and returns the screen point of one of its meshes.
func aim(object: Node3D) -> Vector2:
	var box := AABB()
	for mesh in object.find_children("*", "MeshInstance3D", true, false):
		if not mesh.mesh or mesh.get_parent().name.begins_with("hoarding"): continue
		var one: AABB = mesh.global_transform * mesh.get_aabb()
		box = one if box.size == Vector3.ZERO else box.merge(one)
	var centre := box.get_center()
	camera.global_position = centre + Vector3(0, 250, 120)
	camera.look_at(centre)
	await frames(2)
	return camera.unproject_position(centre)

func click(at: Vector2, ctrl := false):
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = true
	event.position = at
	event.ctrl_pressed = ctrl
	cursor._unhandled_input(event)
	await frames(3)

func shot(out: String, name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out + "/" + name + ".png")

func window(name: String) -> Node:
	return root.find_child(name, true, false)

func start():
	var args = OS.get_cmdline_user_args()
	var out: String = args[2] if args.size() > 2 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	loader.PreloadCatalog = true
	root.add_child(scene)
	await frames(30)
	var id := ""
	for template in loader.get_node("_placement_templates").get_children():
		if template.get_meta("dbg_catalog_wad", "") == args[1]: id = template.get_meta("dbg_catalog_id")
	var ride: Node3D = null
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			ride = loader.PlaceCatalogObjectAtTileById(id, row, column)
			if ride: break
		if ride: break
	check(ride != null, "ride placed")
	await frames(60)
	camera = scene.get_node("Camera")
	camera.process_mode = Node.PROCESS_MODE_DISABLED
	cursor = root.find_child("ParkCursorController", true, false)

	var at := await aim(ride)
	await shot(out, "plain")
	var interactor = ride.find_children("*", "Node3D", true, false).filter(func(n): return n.is_in_group("object_interactors"))[0]
	# Hover as the interactor does it; a virtual display has no pointer to move.
	interactor.set_process(false)
	interactor.call("UpdateHoverState", true)
	await frames(5)
	var levels := []
	for mesh in ride.find_children("*", "MeshInstance3D", true, false):
		if not mesh.mesh: continue
		for i in mesh.mesh.get_surface_count():
			var material = mesh.get_surface_override_material(i)
			if material == null: material = mesh.get_active_material(i)
			if material is ShaderMaterial: levels.append(material.get_shader_parameter("HoverBrightness"))
	check(not levels.is_empty() and levels.all(func(v): return v != null and v > 1.0), "hover brightens every surface (%d)" % levels.size())
	await shot(out, "hover")
	interactor.call("UpdateHoverState", false)

	await click(at)
	var dialog = window("Ride")
	check(dialog != null and dialog.visible, "a click opens the ride's window")
	await shot(out, "ride_window")
	if dialog: dialog.hide()
	await frames(5)

	await click(at, true)
	check(window("Ride") == null, "Ctrl+click opens nothing")
	await frames(5)
	var preview = window("cursor_preview")
	Input.warp_mouse(at + Vector2(250, 120))
	await frames(5)
	check(preview != null and preview.get_children().any(func(c): return c.visible), "Ctrl+click holds a copy")
	await shot(out, "copy")
	cursor.SetTool(0)

	var gate: Node3D = null
	for node in loader.find_children("*", "Node3D", true, false):
		if not node.is_in_group("object_interactors"): continue
		var vm = node.get_parent().get_node_or_null(str(node.get_parent().name) + "_rse")
		if vm and str(node.get_parent().name).to_lower().contains("gate"): gate = node.get_parent()
	check(gate != null, "gate found")
	if gate:
		await click(await aim(gate))
		var park = window("Entrance")
		check(park != null and park.visible, "a click on the gate opens the park window")
		await shot(out, "gate_window")

	print("failures=%d" % failures)
	quit(1 if failures else 0)
