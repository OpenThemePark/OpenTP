# Godot .NET --fixed-fps 30 --script res://tools/test_staff_sprites.gd -- science /absolute/shots
# An employee is drawn from the .TPC in the park view and from the .FPC in the camcorder.
# Needs a window (use a virtual display).
extends "res://tools/test_camcorder.gd"

func texture_of(node: Node) -> Texture2D:
	return node.find_children("*", "MeshInstance3D", true, false)[0].material_override.albedo_texture

# A real click: the staff screen's buttons have no Godot "pressed" signal.
func click_control(control: Control) -> void:
	var at := control.get_global_transform_with_canvas() * (control.size / 2.0)
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(3)
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = at
		root.push_input(event, true)
		await frames(2)
	await frames(3)

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var out: String = args[1]
	var scene: Node = load("res://scenes/main.tscn").instantiate()
	var loader: Node = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(30)
	var settled := 0
	for i in 1800:
		var dismiss = root.find_child("mission_dismiss", true, false)
		if dismiss and dismiss.is_visible_in_tree():
			await click_control(dismiss)
		settled = settled + 1 if root.get_camera_3d()==scene.get_node("Camera") and not paused else 0
		if settled >= 150:break
		await frames(1)
	RenderingServer.force_draw()
	root.get_texture().get_image().save_png(out.path_join("guard_start.png"))
	var controller: Node = root.find_child("ParkCursorController", true, false)
	var park: Camera3D = root.get_camera_3d()

	# Hire the first guard of the pool through the screen.
	await click_control(root.find_child("giz_staff", true, false))
	await frames(5)
	var items = root.find_child("ToolbarPopup", true, false).find_children("*", "Button", true, false)
	if items.is_empty():
		check(false, "staff menu opened")
		quit(1)
		return
	await click_control(items[0])
	await frames(20)
	var dialog: Node = root.find_child("HireStaff", true, false)
	await click_control(dialog.find_child("Guard", true, false))
	await frames(8)
	var list: Tree = dialog.find_child("Candidates", true, false)
	RenderingServer.force_draw()
	root.get_texture().get_image().save_png(out.path_join("guard_hire.png"))
	for i in 1500:
		if list.get_root() and list.get_root().get_first_child():break
		await frames(2)
	if not list.get_root() or not list.get_root().get_first_child():
		check(false, "guard candidate available")
		quit(1)
		return
	list.get_root().get_first_child().select(0)
	await frames(8)
	RenderingServer.force_draw()
	root.get_texture().get_image().save_png("%s/%s_staff_portrait.png" % [out, args[0]])
	await click_control(dialog.find_child("Hire", true, false))
	await frames(5)
	var holder: Node = null
	for row in range(40, 100, 3):
		for column in range(48, 100, 3):
			controller.HandleStaffPlacementClick(Vector2i(row, column))
			holder = loader.get_node_or_null("park_staff")
			if holder != null and holder.get_child_count() > 0: break
		if holder != null and holder.get_child_count() > 0: break
	check(holder != null and holder.get_child_count() > 0, "a guard is hired and put down")
	if not holder or holder.get_child_count()==0:
		quit(1)
		return
	var guard: Node3D = holder.get_child(0)

	controller.SetTool(0)
	park.set("_target", guard.global_position)
	park.set("_zoom", 0.5)
	await frames(60)
	RenderingServer.force_draw()
	var above := texture_of(guard)
	root.get_texture().get_image().get_region(Rect2i(440, 210, 400, 300)).save_png("%s/%s_staff_park.png" % [out, args[0]])

	var camcorder: Camera3D = root.find_child("CamcorderCamera", true, false)
	var palette: Node = root.find_children("*", "HBoxContainer", true, false).filter(
		func(n): return n.get_script() != null and n.get_script().resource_path.ends_with("IncToolPalette.cs"))[0]
	await click_control(palette.get_children()[3])
	await frames(3)
	await click_centre()
	check(root.get_camera_3d() == camcorder, "the camcorder is on")
	camcorder.GroundPosition = guard.global_position + Vector3(12, 0, 0)
	camcorder.LookToward(guard.global_position)
	await frames(30)
	RenderingServer.force_draw()
	root.get_texture().get_image().save_png("%s/%s_staff_camcorder.png" % [out, args[0]])
	var eye := texture_of(guard)
	check(guard.EyeLevel and eye != above and eye.get_height() > above.get_height(),
		"the camcorder shows the taller eye level frame: %s then %s" % [above.get_size(), eye.get_size()])
	await press(KEY_ESCAPE)
	await frames(5)
	# The guard can have taken another step while the camcorder was open.
	check(not guard.EyeLevel and texture_of(guard) != eye, "leaving the camcorder brings the park view back")
	print("SPRITE_TEST failures=", failures)
	quit(1 if failures else 0)
