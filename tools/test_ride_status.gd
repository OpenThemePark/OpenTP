# Godot .NET --fixed-fps 30 --script res://tools/test_ride_status.gd -- science bellows [/absolute/shots]
# Places a ride and walks it through every status, checking the wall and the script.
extends SceneTree

const NAMES = ["open", "closed", "broken", "condemned", "upgrade"]
var failures := 0
var out := ""

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

# Everything the script can move, to tell whether a status changes the animation.
func pose(ride: Node3D) -> Array:
	return ride.find_children("*", "MeshInstance3D", true, false).filter(func(m): return not m.get_parent().name.begins_with("hoarding")).map(func(m): return [m.global_transform, m.is_visible_in_tree(), m.mesh.get_aabb() if m.mesh else AABB()])

func start():
	var args = OS.get_cmdline_user_args()
	if args.size() > 2: out = args[2]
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
	var vm = null
	for child in ride.get_children():
		if child.name.ends_with("_rse"): vm = child
	var camera := Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)
	await frames(600)
	for status in [1, 0, 2, 3, 4, 0]:
		var last = pose(ride)
		var moves := 0
		loader.SetRideStatus(ride, status)
		for i in 20:
			await frames(10)
			if status == 1 and i == 2: await check_rising(ride, camera)
			var now = pose(ride)
			if now != last: moves += 1
			last = now
		# A ride still playing its opening clip breaks down once that is over.
		var waited := 0
		while status == 2 and vm and vm.GetVar("VAR_BROKEN", -1) != 1 and waited < 1800:
			await frames(30)
			waited += 30
		if waited > 0: print("     the breakdown began %.0f s later" % (waited / 30.0))
		var wall = ride.find_children("hoarding", "Node3D", false, false)[0]
		var shown := 0
		for i in wall.PanelCount():
			if wall.PanelRise(i) >= (0.95 if i % 2 == 0 else 0.76): shown += 1  # the original leaves the last ones a little short
		if status == 0:
			check(shown == 0, "open: the wall is gone")
		else:
			check(shown == wall.PanelCount() and shown >= 4, "%s: %d panels up, every second one lower" % [NAMES[status], shown])
		if vm:
			var closed: int = vm.GetVar("VAR_RIDECLOSED", -1)
			var broken: int = vm.GetVar("VAR_BROKEN", -1)
			check(closed == (0 if status in [0, 2] else 1), "%s: VAR_RIDECLOSED %d" % [NAMES[status], closed])
			check(broken == (1 if status == 2 else 0), "%s: the script reports VAR_BROKEN %d" % [NAMES[status], broken])
		print("     ", NAMES[status], " model moved in ", moves, "/20 samples after the change")
		await shot(ride, camera, NAMES[status])
	# The same change from the debug menu (F1, Attractions tab).
	for layer in root.find_children("*", "CanvasLayer", true, false): layer.visible = true
	var key := InputEventKey.new()
	key.keycode = KEY_F1
	key.pressed = true
	root.push_input(key)
	await frames(3)
	var tabs = root.find_children("Attractions", "VBoxContainer", true, false)
	check(tabs.size() == 1, "the debug menu has an Attractions tab")
	if tabs.size() == 1:
		tabs[0].get_parent().current_tab = tabs[0].get_index()
		await frames(5)
		var list = tabs[0].find_children("*", "ItemList", true, false)[0]
		check(list.item_count == 1, "the placed ride is listed")
		for button in tabs[0].find_children("*", "Button", true, false):
			if button.text == "Condemned": button.pressed.emit()
		await frames(90)
		check(vm.GetVar("VAR_RIDECLOSED", -1) == 1 and list.get_item_text(0).ends_with("Condemned"), "its button condemns the ride: %s" % list.get_item_text(0))
		if out != "":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/status_menu.png" % out)
	print("RIDE_STATUS %s failures=%d" % [args[0], failures])
	quit(failures)

# One second in (a fifth of the way): the first panels are out, the last still in the ground.
func check_rising(ride: Node3D, camera: Camera3D):
	var wall = ride.find_children("hoarding", "Node3D", false, false)[0]
	var first: float = wall.PanelRise(0)
	var last: float = wall.PanelRise(wall.PanelCount() - 1)
	check(first > 0.4 and last == 0.0, "rising in turn: first %.2f, last %.2f" % [first, last])
	await shot(ride, camera, "rising")


func shot(ride: Node3D, camera: Camera3D, label: String):
	if out == "": return
	for layer in root.find_children("*", "CanvasLayer", true, false): layer.visible = false
	camera.global_position = ride.global_position + Vector3(75, 55, 75)
	camera.look_at(ride.global_position + Vector3(25, 0, -25))
	camera.make_current()
	await frames(3)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/status_%s.png" % [out, label])
