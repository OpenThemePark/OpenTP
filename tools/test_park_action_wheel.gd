# Godot .NET --headless --fixed-fps 30 --script res://tools/test_park_action_wheel.gd
extends SceneTree

var failures := 0

func _initialize():
    start.call_deferred()

func check(ok: bool, label: String):
    if not ok: failures += 1
    print(("ok   " if ok else "FAIL "), label)

func press(key: JoyButton):
    for down in [true,false]:
        var event := InputEventJoypadButton.new()
        event.button_index = key
        event.pressed = down
        root.push_input(event,true)
        await process_frame

func stick(axis: JoyAxis, value: float):
    for amount in [value,0.0]:
        var event := InputEventJoypadMotion.new()
        event.axis = axis
        event.axis_value = amount
        Input.parse_input_event(event)
        for i in 5: await process_frame

func shot(label: String):
    var paths := OS.get_cmdline_user_args()
    if paths.is_empty() or DisplayServer.get_name()=="headless": return
    await RenderingServer.frame_post_draw
    root.get_texture().get_image().save_png(paths[0]+"/"+label+".png")

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "science"
    root.add_child(scene)
    for i in 6: await process_frame
    var ride = null
    for row in range(35,80,3):
        for col in range(35,80,3):
            ride = loader.PlaceCatalogObjectAtTileById("rides/bellows",row,col)
            if ride: break
        if ride: break
    if not ride:
        push_error("Could not place bellows")
        quit(1)
        return
    var camera = scene.get_node("Camera")
    var wheel = scene.get_node("GamepadControls/ParkActionWheel")
    var at = ride.global_position + Vector3(0,6,0)
    camera.HoldView(at+Vector3(45,65,75),at)
    for i in 100: await process_frame
    var briefing = scene.find_child("MissionDialog",true,false)
    if briefing and briefing.is_visible_in_tree():
        var page = briefing.find_child("WindowPanel",true,false)
        check(page.get_global_rect().get_center().distance_to(root.get_visible_rect().get_center())<1,"mission centred")
        await press(JOY_BUTTON_Y)
        check(not wheel.visible,"modal briefing blocks actions")
        await press(JOY_BUTTON_B)
        for i in 4: await process_frame
    var centre := root.get_visible_rect().get_center()
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = centre
        event.button_index = MOUSE_BUTTON_RIGHT
        event.pressed = down
        root.push_input(event,true)
        await process_frame
    for i in 4: await process_frame
    var menu = root.find_child("ObjectMenu",true,false)
    if OS.get_cmdline_user_args().has("radial"):
        check(wheel.visible and not menu,"right click opens the radial menu")
        var pointer := InputEventMouseButton.new()
        pointer.position = centre + Vector2.RIGHT * centre.y * 0.4
        pointer.button_index = MOUSE_BUTTON_LEFT
        pointer.pressed = true
        root.push_input(pointer,true)
        pointer.pressed = false
        root.push_input(pointer,true)
        for i in 5: await process_frame
        check(not wheel.visible and root.find_child("Ride",true,false)!=null,"mouse selects ride settings")
        await press(JOY_BUTTON_B)
    else:
        check(menu!=null and menu.visible and not wheel.visible,"right click opens the classic menu")
        if menu:
            check(menu.item_count<=8,"at most eight entries")
            for i in menu.item_count:
                check(not menu.get_item_text(i).contains("{27}"),"resolved label "+menu.get_item_text(i))
            await shot("classic")
            menu.hide()
    for i in 5: await process_frame
    await press(JOY_BUTTON_X)
    for i in 3: await process_frame
    await shot("pad_focus")
    await press(JOY_BUTTON_X)
    for i in 3: await process_frame
    await press(JOY_BUTTON_Y)
    check(wheel.visible,"Triangle opens actions on the centred ride")
    await press(JOY_BUTTON_DPAD_RIGHT)
    await press(JOY_BUTTON_B)
    check(not wheel.visible and is_instance_valid(ride) and not paused,"Circle cancels")
    await press(JOY_BUTTON_Y)
    var axis := InputEventJoypadMotion.new()
    axis.axis = JOY_AXIS_LEFT_X
    axis.axis_value = 1.0
    root.push_input(axis,true)
    for i in 4: await process_frame
    await shot("wheel")
    await press(JOY_BUTTON_A)
    for i in 5: await process_frame
    var panel = root.find_child("WindowPanel",true,false)
    check(not wheel.visible and panel!=null,"stick right and Cross open ride settings")
    if panel:
        await shot("panel")
        for size in [Vector2i(1920,1080),Vector2i(1600,1200)]:
            root.content_scale_size = size
            for i in 3: await process_frame
            check(panel.get_global_rect().get_center().distance_to(root.get_visible_rect().get_center())<1,"centred at "+str(size))
        await press(JOY_BUTTON_B)
    camera.ReleaseView()
    camera.FocusOn(ride.global_position)
    for i in 6: await process_frame
    var before: Vector3 = camera.get("_target")
    var step := InputEventJoypadButton.new()
    step.button_index = JOY_BUTTON_DPAD_RIGHT
    step.pressed = true
    Input.parse_input_event(step)
    for i in 2: await process_frame
    step.pressed = false
    Input.parse_input_event(step)
    for i in 2: await process_frame
    check(camera.get("_target").distance_to(before)>0,"d-pad steps on the grid")
    before = camera.get("_target")
    await stick(JOY_AXIS_LEFT_X,1.0)
    check(camera.get("_target").distance_to(before)>10,"left stick travels more than one tile")
    var yaw: float = camera.get("_orbitYaw")
    await stick(JOY_AXIS_RIGHT_X,1.0)
    check(abs(camera.get("_orbitYaw")-yaw)>0.01,"right stick rotates")
    await press(JOY_BUTTON_BACK)
    for i in 4: await process_frame
    var map = root.find_child("Map",true,false)
    check(map!=null and map.is_visible_in_tree(),"Share opens park map")
    yaw = camera.get("_orbitYaw")
    await stick(JOY_AXIS_RIGHT_X,1.0)
    check(is_equal_approx(camera.get("_orbitYaw"),yaw),"map blocks camera")
    await press(JOY_BUTTON_BACK)
    for i in 4: await process_frame
    check(not is_instance_valid(map) or not map.is_visible_in_tree(),"Share closes park map")
    await press(JOY_BUTTON_START)
    check(paused,"Start pauses")
    await press(JOY_BUTTON_START)
    check(not paused,"Start resumes")
    var debug = root.find_child("DebugPanel",true,false)
    if debug:
        await press(JOY_BUTTON_LEFT_STICK)
        check(not debug.visible,"L3 alone does not toggle debug")
        for down in [true,false]:
            for key in [JOY_BUTTON_LEFT_STICK,JOY_BUTTON_RIGHT_STICK]:
                var event := InputEventJoypadButton.new()
                event.button_index=key
                event.pressed=down
                root.push_input(event,true)
                await process_frame
        check(debug.visible,"L3 + R3 opens debug")
        await press(JOY_BUTTON_B)
        for i in 4: await process_frame
    scene.queue_free()
    for i in 6: await process_frame
    print("WHEEL failures=",failures)
    quit(failures)
