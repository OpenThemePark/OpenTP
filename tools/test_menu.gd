# Godot .NET --fixed-fps 30 --script res://tools/test_menu.gd [-- /absolute/shots]
# Title screen: default start, every page, lobby and park and back. Needs a window (use a virtual display).
extends SceneTree

var loader: Node
var out := ""
var failures := 0
var player_settings := PackedByteArray()

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func press(code: int):
	var key := InputEventKey.new()
	key.keycode = code
	key.pressed = true
	root.push_input(key)
	await frames(3)

# A real click, in the 1920x1080 canvas.
func click(at: Vector2):
	var move := InputEventMouseMotion.new()
	move.position = at
	move.global_position = at
	root.push_input(move, true)
	await frames(2)
	for down in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = down
		button.position = at
		button.global_position = at
		root.push_input(button, true)
		await frames(1)
	await frames(3)

func menu() -> Node:
	return loader.get_node_or_null("MainMenu")

func page() -> String:
	return str(menu().Page) if menu() else "-"

func tile(n: int) -> Vector2:
	var found := menu().find_children("tile%d" % n, "Button", true, false).filter(func(b): return not b.get_parent().is_queued_for_deletion())
	return found[0].get_global_rect().get_center()

func button(text: String) -> Button:
	for node in root.find_children("*", "Button", true, false):
		if node.text.strip_edges().to_lower() == text.to_lower() and node.is_visible_in_tree() and not node.is_queued_for_deletion(): return node
	return null

func icon(name: String) -> Vector2:
	var found := menu().find_children("icon_%s" % name, "Button", true, false).filter(func(b): return not b.get_parent().get_parent().is_queued_for_deletion())
	return found[0].get_global_rect().get_center()

func wait_level(name: String):
	for i in 900:
		await process_frame
		if loader.CurrentLevel == name: break
	await frames(60)

# A named button or slider of the options screen.
func option(name: String) -> Control:
	for node in menu().find_children(name, "", true, false):
		if not (node is Button or node is HSlider or node is Label): continue
		var alive := true
		var up: Node = node
		while up != null:
			if up.is_queued_for_deletion(): alive = false
			up = up.get_parent()
		if alive: return node
	return null

func use(name: String):
	await click(option(name).get_global_rect().get_center())

func saved(key: String) -> String:
	var config := ConfigFile.new()
	config.load("user://opentp_options.cfg")
	return str(config.get_value("graphics", key, "?"))

func settings_checks(dialog: Control):
	for name in ["msaa_next", "sampling_next", "render_scale"]:
		check(option(name) != null and dialog.get_global_rect().encloses(option(name).get_global_rect()), "graphics row on screen: " + name)
	var msaa := root.msaa_3d
	await use("msaa_next")
	check(root.msaa_3d == msaa, "nothing changes before Apply")
	await use("sampling_next")
	await use("sampling_next")
	option("render_scale").value = 75
	await use("upscaler_next")
	await use("apply")
	check(root.msaa_3d == Viewport.MSAA_8X and saved("msaa") == "8", "anti-aliasing applied and saved")
	check(is_equal_approx(root.scaling_3d_scale, 0.75) and root.scaling_3d_mode == Viewport.SCALING_3D_MODE_FSR, "render scale and upscaler applied")
	check(load("res://shaders/surface_opaque.gdshader").code.contains("filter_linear_mipmap_anisotropic"), "surfaces filter anisotropically")
	check(option("revert") == null, "no confirmation for a rendering change")
	await shot("options_changed")

	await use("screen_mode_next")
	await use("apply")
	check(option("keep") != null and saved("screen_mode") == "Borderless", "a new display mode asks for confirmation")
	await shot("options_confirm")
	await press(KEY_ESCAPE)
	await frames(10)
	check(option("keep") == null and saved("screen_mode") == "Windowed" and dialog.visible, "escape reverts it and keeps the options open")
	await use("screen_mode_next")
	await use("apply")
	await use("keep")
	check(saved("screen_mode") == "Borderless" and DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_FULLSCREEN, "keeping it works")
	await use("screen_mode_previous")
	await use("apply")
	await use("keep")

	await use("defaults")
	await use("apply")
	check(root.msaa_3d == Viewport.MSAA_4X and is_equal_approx(root.scaling_3d_scale, 1.0), "defaults restore the graphics")
	check(load("res://shaders/surface_opaque.gdshader").code.contains("filter_linear_mipmap;") or not load("res://shaders/surface_opaque.gdshader").code.contains("anisotropic"), "and the filtering")

	await use("show_fps_next")
	await use("apply")
	await frames(10)
	var counter := root.get_node_or_null("FpsCounter")
	check(counter != null and counter.visible, "the frame rate readout shows")
	await use("show_fps_previous")
	await use("apply")
	check(counter != null and not counter.visible, "and hides")

	# Needs a screen larger than the window.
	if not option("resolution_next").disabled:
		var size := DisplayServer.window_get_size()
		await use("resolution_next")
		await use("apply")
		await frames(10)
		check(DisplayServer.window_get_size().x > size.x and option("keep") != null, "a larger window: %s" % DisplayServer.window_get_size())
		await use("revert")
		await frames(10)
		check(DisplayServer.window_get_size() == size, "reverting restores the size")

	for tab in ["sound", "camera", "game", "keyboard", "language"]:
		await use("tab_" + tab)
		await shot("options_" + tab)
	await use("language_next")
	await use("apply")
	check(option("tab_graphics").tooltip_text == "Graphismes", "the options follow the language at once")
	await use("tab_graphics")
	await shot("options_french")
	await use("tab_language")
	await use("language_previous")
	await use("apply")

func start():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var path := "user://opentp_options.cfg"
	if FileAccess.file_exists(path):
		player_settings = FileAccess.get_file_as_bytes(path)
		DirAccess.remove_absolute(path)
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(90)
	check(menu() != null and page() == "main", "with no level asked, the game opens on the menu: " + loader.CurrentLevel)
	await shot("main")
	await click(tile(2))
	check(page() == "main", "multiplayer is disabled")
	await press(KEY_ESCAPE)
	await press(KEY_P)
	check(not paused and page() == "main", "escape and P leave the main page alone")
	await click(icon("settings"))
	var dialog := menu().find_children("*", "Control", true, false).filter(func(n): return n.get_script() and n.get_script().resource_path.ends_with("OptionsMenuDialog.cs"))
	check(dialog.size() == 1 and dialog[0].visible, "the round settings button opens the options")
	await shot("options")
	await settings_checks(dialog[0])
	await press(KEY_ESCAPE)
	check(not dialog[0].visible, "escape closes them")
	await click(icon("mods"))
	check(page() == "mods", "workshop page: " + page())
	var folder := OS.get_environment("OPENTPI_MODS") if OS.has_environment("OPENTPI_MODS") else ProjectSettings.globalize_path("res://mods")
	var open_folder := option("OpenModsFolder")
	check(open_folder != null and open_folder.is_visible_in_tree() and root.get_visible_rect().encloses(open_folder.get_global_rect()), "mods folder button on screen")
	check(option("ModsPath").text == folder and open_folder.tooltip_text == folder, "active mods path displayed")
	await shot("mods")
	var toggles := menu().find_children("mod_*", "Button", true, false)
	check(toggles.size() == DirAccess.get_directories_at(folder).size(), "one card per mod: %d" % toggles.size())
	await press(KEY_ESCAPE)
	await click(tile(0))
	check(page() == "campaign", "campaign page: " + page())
	await shot("campaign")
	await click(tile(1))
	await wait_level("wIntro")
	check(loader.CurrentLevel == "wIntro" and menu() == null, "Theme Park Inc opens wIntro")
	check(scene.find_children("*", "Node", false, false).any(func(n): return n.get_script() and n.get_script().resource_path.ends_with("CameraIntro.cs")), "and plays its intro")
	await shot("inc")
	loader.call("Reload", "menu")
	await wait_level("menu")
	await click(tile(0))
	await click(icon("back"))
	check(page() == "main", "the back button reaches the main page")
	await click(tile(0))
	await click(tile(0))
	await wait_level("lobby")
	check(loader.get_node_or_null("LobbyController") != null and menu() == null, "Theme Park World opens the lobby")
	await shot("lobby")
	await press(KEY_ESCAPE)
	await wait_level("menu")
	check(menu() != null, "escape in the lobby returns to the menu")
	await click(tile(1))
	check(page() == "free", "free play: " + page())
	await shot("free")
	await click(tile(4))
	await wait_level("science")
	# The persistent camcorder must no longer clamp to the menu's empty bounds.
	var camcorder = scene.get_node("CamcorderCamera")
	var centre: Vector2 = loader.ParkWorldBounds.get_center()
	camcorder.GroundPosition = Vector3(centre.x, 0, centre.y)
	var start_pos: Vector3 = camcorder.GroundPosition
	check(Vector2(start_pos.x, start_pos.z).is_equal_approx(centre), "camcorder uses the loaded park bounds")
	camcorder.MoveGround(Vector2.DOWN, 0.1, 1.0)
	check(start_pos.distance_to(camcorder.GroundPosition) > 0.1, "camcorder can move after menu start")
	var camera := root.get_camera_3d()
	var hud = scene.get_node_or_null("GameUiRoot")
	check(loader.CurrentLevel == "science" and camera != null and camera.name == "Camera" and not root.disable_3d, "free play loads the park")
	check(hud != null and hud.process_mode != Node.PROCESS_MODE_DISABLED and hud.find_children("*", "CanvasLayer", true, false).any(func(l): return l.visible), "with its HUD")
	await shot("park")
	await press(KEY_ESCAPE)
	var back := button("Menu principal")
	if back == null: back = button("Main menu")
	check(back != null, "the pause menu offers the main menu")
	if back != null:
		await shot("pause")
		back.pressed.emit()
		await wait_level("menu")
		check(menu() != null and not paused, "and returns to it")
		await shot("returned")
	if player_settings.is_empty():
		DirAccess.remove_absolute("user://opentp_options.cfg")
	else:
		var file := FileAccess.open("user://opentp_options.cfg", FileAccess.WRITE)
		file.store_buffer(player_settings)
		file.close()
	print("MENU failures=%d" % failures)
	quit(failures)
