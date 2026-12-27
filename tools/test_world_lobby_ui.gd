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
    var panel = hud.find_child("IslandLobby", true, false)
    check(hud.get_node_or_null("b_lobright") == null, "the original buttons are gone")
    check(panel.get_node("s_key_0").visible and panel.get_node("s_X1_0").visible, "Jungle costs one gold key")
    var particles = hud.get_node("KeyParticles")
    var spin = hud.find_child("SpendingKey", true, false)
    check(particles.visible and particles.get_meta("particle_id") == 97, "KeySparkle on affordable island")
    lobby.Step(1)
    for i in 3: await process_frame
    check(lobby.SelectedPark == "fantasy" and panel.get_node("s_key_1").visible and panel.get_node("s_X1_7").visible, "Fantasy costs three grey keys")
    check(not particles.visible, "locked price has no sparkle")
    lobby.Enter()
    check(lobby.Phase == "Orbit", "locked park refused")
    lobby.Step(-1)
    for i in 3: await process_frame
    check(lobby.SelectedPark == "jungle" and panel.get_node("s_X1_0").visible, "previous island restores gold")
    lobby.Step(-1)
    for i in 3: await process_frame
    check(lobby.SelectedPark == "space" and panel.get_node("s_X1_9").visible, "back wraps to Space with five grey keys")
    lobby.Step(-1)
    for i in 3: await process_frame
    check(lobby.SelectedPark == "hallow" and panel.get_node("s_X1_0").visible, "Halloween costs one gold key")
    lobby.Enter()
    for i in 3: await process_frame
    check(lobby.Phase != "Orbit" and not panel.get_node("s_key_0").visible, "enter starts approach and hides the price")
    check(not panel.visible and not hud.get_node("ParkName").visible and not hud.get_node("KeysOwned").visible, "entry hides the whole interface")
    check(spin.visible and particles.get_meta("particle_id") == 98, "spending key and KeyPuff")
    var pose = spin.basis
    for i in 4: await process_frame
    check(spin.visible and not pose.is_equal_approx(spin.basis), "key rotates during entry")
    lobby.Cancel()
    for i in 2: await process_frame
    check(not spin.visible and particles.get_meta("particle_id") == 97 and panel.visible, "early cancel removes puff and restores sparkle")
    lobby.Enter()
    for i in 3: await process_frame
    for i in 40: await process_frame
    check(not hud.visible, "interface stays hidden after the effect")
    var esc := InputEventKey.new()
    esc.keycode = KEY_ESCAPE
    esc.pressed = true
    root.push_input(esc, true)
    for i in 6: await process_frame
    check(lobby.Phase == "Orbit" and panel.get_node("s_key_0").visible , "cancel restores controls")
    lobby.Cancel()
    check(lobby.AskingToLeave and lobby.Phase == "Orbit", "back asks before leaving")
    lobby.Cancel()
    check(not lobby.AskingToLeave, "no keeps the island screen")
    print("WORLD LOBBY UI failures=", failures)
    scene.queue_free()
    for i in 12: await process_frame
    quit(failures)
