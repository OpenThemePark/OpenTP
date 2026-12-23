# Godot .NET --fixed-fps 30 --script res://tools/test_lobby.gd [-- /absolute/shots]
# Lobby: island choice, key lock, gate and dive into the park, and back again.
# Screenshots need a window (use a virtual display).
extends SceneTree

var loader: Node
var failures := 0

func _initialize():
	start.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1

func frames(n: int):
	for i in n: await process_frame

func press(code: int):
	var key := InputEventKey.new()
	key.keycode = code
	key.pressed = true
	root.push_input(key)
	await frames(2)

var out := ""
func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func lobby() -> Node:
	return loader.get_node_or_null("LobbyController")

func start():
	var args := OS.get_cmdline_user_args()
	out = args[0] if args.size() > 0 else ""
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = "lobby"
	root.add_child(scene)
	await frames(60)
	var c := lobby()
	check(c != null, "lobby controller exists")
	check(c.Flying, "the view flies in from the sky")
	await shot("arriving")
	var playing := false
	for i in 300:
		OS.delay_msec(10)
		await process_frame
		playing = c.find_children("*", "AudioStreamPlayer", true, false).any(func(p): return p.playing)
		if playing: break
	check(playing, "the island music plays")
	await frames(200)
	check(not c.Flying, "and settles on the island")
	var sky: Node = c.Atmosphere
	check(sky.Flyers == 70, "butterflies and bats: %d" % sky.Flyers)
	for i in 4:
		await frames(130)
		await shot("orbit_%s" % c.SelectedPark)
		if c.SelectedPark == "hallow":
			var strikes: int = sky.Strikes
			await frames(300)
			check(sky.Strikes > strikes and sky.RainAmount > 50, "a storm over Halloween: %d strikes, rain %d" % [sky.Strikes - strikes, sky.RainAmount])
			await shot("storm")
			strikes = sky.Strikes
			for k in 900:
				await process_frame
				if sky.Strikes > strikes: break
			await shot("bolt")
		else:
			check(sky.RainAmount == 0, "no rain on " + c.SelectedPark)
		var from := root.get_camera_3d().global_position
		await press(KEY_RIGHT)
		await frames(5)
		check(c.Flying and root.get_camera_3d().global_position.distance_to(from) < 60, "the view travels to the next island")
	check(c.SelectedPark == "jungle", "four islands wrap round: " + c.SelectedPark)
	await press(KEY_LEFT)
	check(c.SelectedPark == "space", "previous from the first is the last: " + c.SelectedPark)
	await press(KEY_ENTER)
	check(c.Phase == "Orbit", "a locked park (5 keys) is refused: " + c.Phase)
	await shot("locked")
	await press(KEY_RIGHT)
	await press(KEY_ENTER)
	check(c.Phase == "Align", "jungle opens with one key")
	await press(KEY_ESCAPE)
	check(c.Phase == "Orbit", "escape cancels")
	await press(KEY_ENTER)
	var n := 0
	while c.Phase == "Align" and n < 300:
		await process_frame
		n += 1
	check(c.Phase == "Dive", "camera reaches the gate side after %d frames" % n)
	await shot("aligned")
	await frames(30)
	check(c.Phase == "Dive", "the dive is slow enough to be stopped")
	await press(KEY_ESCAPE)
	check(c.Phase == "Orbit" and c.Flying, "escape during the dive flies back out")
	await frames(60)
	await press(KEY_ENTER)
	n = 0
	while c.Phase == "Align" and n < 300:
		await process_frame
		n += 1
	await frames(30)
	if is_instance_valid(c) and c.Phase == "Dive": await shot("diving")
	for i in 600:
		await process_frame
		if loader.CurrentLevel == "jungle" and lobby() == null: break
	await frames(90)
	check(loader.CurrentLevel == "jungle" and lobby() == null, "jungle park loaded: " + loader.CurrentLevel)
	var camera := root.get_camera_3d()
	check(camera != null and camera.name == "Camera", "park camera is back")
	var hud = scene.get_node_or_null("GameUiRoot")
	check(hud != null and hud.process_mode != Node.PROCESS_MODE_DISABLED, "park HUD is back")
	await shot("park")
	loader.Reload("lobby")
	await frames(90)
	check(lobby() != null and root.get_camera_3d().name == "LobbyCamera", "park to lobby: " + str(root.get_camera_3d().name))
	await shot("back")
	lobby().Enter()
	for i in 900:
		await process_frame
		if loader.CurrentLevel == "jungle" and lobby() == null: break
	await frames(60)
	check(loader.CurrentLevel == "jungle" and root.get_camera_3d().name == "Camera" and hud != null and hud.process_mode != Node.PROCESS_MODE_DISABLED, "and into the park again")
	await shot("park_again")
	var cursor: Node
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCursorController.cs"): cursor = node
	var paths := func(): return loader.find_children("*", "MeshInstance3D", true, false).filter(func(n): return n.has_meta("dbg_path_map_x") and n.get_meta("dbg_path_tile_value", 0) != 8).size()
	var before: int = paths.call()
	cursor.SetTool(1)
	for k in 30 * 30:
		var tile := Vector2i(30 + k / 30, 30 + k % 30)
		cursor.HandlePathClick(tile)
		cursor.HandlePathClick(tile + Vector2i(0, 3))
		await process_frame
		if paths.call() > before: break
		cursor.SetTool(1)
	check(paths.call() > before, "paths can be built after coming from the lobby: %d -> %d" % [before, paths.call()])
	print("LOBBY failures=%d" % failures)
	quit(failures)
