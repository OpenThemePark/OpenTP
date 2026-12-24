# Godot .NET --headless --fixed-fps 30 --script res://tools/test_world_lobby_ui.gd
# Requires the original Theme Park World ui.wad, not a merged Inc installation.
extends SceneTree

var failures := 0

func _initialize():
    start.call_deferred()

func check(ok: bool, message: String):
    if not ok:
        push_error(message)
        failures += 1
    else:
        print("ok   ", message)

func click(button: Button):
    var at := button.get_global_rect().get_center()
    var move := InputEventMouseMotion.new()
    move.position = at
    move.global_position = at
    root.push_input(move, true)
    await process_frame
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        event.position = at
        event.global_position = at
        root.push_input(event, true)
        await process_frame
    await process_frame

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "lobby"
    root.add_child(scene)
    for i in 12: await process_frame
    var lobby = loader.get_node_or_null("LobbyController")
    var hud = scene.find_child("WorldLobbyHud", true, false)
    check(lobby != null and hud != null, "original island lobby loaded")
    if not lobby or not hud:
        quit(1)
        return
    var right: Button = hud.get_node("b_lobright")
    var left: Button = hud.get_node("b_lobleft")
    var enter: Button = hud.get_node("b_entpark")
    var panel = hud.find_child("IslandLobby", true, false)
    check(panel.get_node("islandlobby_0").mesh.get_surface_count() == 4, "four panel materials")
    check(panel.get_node("s_key_0").visible and panel.get_node("s_X1_0").visible, "Jungle costs one gold key")
    check(hud.get_node("b_worldview").disabled, "online action disconnected")
    var particles = hud.get_node("KeyParticles")
    var spin = hud.find_child("SpendingKey", true, false)
    check(particles.visible and particles.get_meta("particle_id") == 97, "KeySparkle on affordable island")
    for size in [Vector2i(1024, 768), Vector2i(1920, 1080)]:
        root.content_scale_size = size
        for i in 3: await process_frame
        var rect := right.get_global_rect()
        var scale: float = size.y / 1536.0
        check(rect.position.is_equal_approx(Vector2(260, 1299) * scale), "right hit target at %s" % size)
        check(absf(hud.get_node("KeysOwned").get_global_rect().position.x - (size.x - 360 * scale)) < 1.0, "counter at %s" % size)
        await click(right)
        check(lobby.SelectedPark == "fantasy" and panel.get_node("s_key_1").visible and panel.get_node("s_X1_7").visible, "Fantasy costs three grey keys")
        check(not particles.visible, "locked price has no sparkle")
        await click(enter)
        check(lobby.Phase == "Orbit", "locked park refused")
        await click(left)
        check(lobby.SelectedPark == "jungle" and panel.get_node("s_X1_0").visible, "previous island restores gold")
    await click(left)
    check(lobby.SelectedPark == "space" and panel.get_node("s_X1_9").visible, "back wraps to Space with five grey keys")
    await click(left)
    check(lobby.SelectedPark == "hallow" and panel.get_node("s_X1_0").visible, "Halloween costs one gold key")
    await click(enter)
    check(lobby.Phase != "Orbit" and not panel.get_node("s_key_0").visible, "enter starts approach and hides the price")
    check(not panel.visible and not right.visible and not hud.get_node("ParkName").visible and not hud.get_node("KeysOwned").visible, "entry hides the whole interface")
    check(spin.visible and particles.get_meta("particle_id") == 98, "spending key and KeyPuff")
    var pose = spin.basis
    for i in 4: await process_frame
    check(spin.visible and not pose.is_equal_approx(spin.basis), "key rotates during entry")
    lobby.Cancel()
    for i in 2: await process_frame
    check(not spin.visible and particles.get_meta("particle_id") == 97 and panel.visible, "early cancel removes puff and restores sparkle")
    await click(enter)
    for i in 40: await process_frame
    check(not hud.visible, "interface stays hidden after the effect")
    var esc := InputEventKey.new()
    esc.keycode = KEY_ESCAPE
    esc.pressed = true
    root.push_input(esc, true)
    for i in 6: await process_frame
    check(lobby.Phase == "Orbit" and panel.get_node("s_key_0").visible and not right.disabled, "cancel restores controls")
    print("WORLD LOBBY UI failures=", failures)
    scene.queue_free()
    for i in 12: await process_frame
    quit(failures)
