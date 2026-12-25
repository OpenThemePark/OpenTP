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

func hold_triangle():
    var event := InputEventJoypadButton.new()
    event.button_index=JOY_BUTTON_Y
    event.pressed=true
    root.push_input(event,true)
    for i in 28: await process_frame

func hold_circle():
    var event := InputEventJoypadButton.new()
    event.button_index=JOY_BUTTON_B
    event.pressed=true
    root.push_input(event,true)
    for i in 28: await process_frame
    event.pressed=false
    root.push_input(event,true)
    await process_frame

func release_triangle():
    var event := InputEventJoypadButton.new()
    event.button_index=JOY_BUTTON_Y
    event.pressed=false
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
        await press(JOY_BUTTON_X)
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
    await press(JOY_BUTTON_Y)
    for i in 3: await process_frame
    var controls = scene.get_node("GamepadControls")
    check(controls.get("_buttonMode")==true,"Triangle enters the toolbar")
    check(scene.find_child("hud_Menu",true,false)==null,"no menu button, Start and Escape open the menu")
    check(scene.find_child("hud_Compass",true,false)==null,"no compass in the bar")
    var previous := 0.0
    for name in ["giz_attract","giz_staff","giz_visitors","giz_finance","giz_park","giz_maps"]:
        var tool = scene.find_child(name,true,false)
        check(tool is Button and tool.text!="" and tool.global_position.x>previous,"labelled category "+name)
        if tool: previous=tool.global_position.x
    await shot("pad_focus")
    await press(JOY_BUTTON_A)
    for i in 4: await process_frame
    var bubble = scene.find_child("ToolbarPopup",true,false)
    check(bubble!=null and bubble.is_visible_in_tree(),"Cross opens a toolbar category")
    await shot("pad_popup")
    await press(JOY_BUTTON_Y)
    for i in 3: await process_frame
    check(controls.get("_buttonMode")==false and not bubble.visible,"Triangle restores placement")
    await press(JOY_BUTTON_Y)
    await press(JOY_BUTTON_A)
    for i in 5: await process_frame
    check(controls.get("_focused") is Button,"automatic focus on first menu item")
    var first = controls.get("_focused")
    await press(JOY_BUTTON_DPAD_DOWN)
    check(controls.get("_focused")!=first,"down selects next menu item")
    await press(JOY_BUTTON_DPAD_UP)
    await press(JOY_BUTTON_A)
    for i in 5: await process_frame
    var tabs = root.find_children("*","TabContainer",true,false).filter(func(t):return t.is_visible_in_tree())
    check(not tabs.is_empty(),"Cross opens catalogue")
    if not tabs.is_empty():
        var tab = tabs[0]
        var old = tab.current_tab
        await press(JOY_BUTTON_RIGHT_SHOULDER)
        check(tab.current_tab!=old,"R1 changes category")
        await press(JOY_BUTTON_LEFT_SHOULDER)
        var tree = tab.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())[0]
        var row = tree.get_selected()
        await press(JOY_BUTTON_DPAD_DOWN)
        check(tree.get_selected()!=row,"down selects a ride")
        await shot("pad_catalogue")
        await press(JOY_BUTTON_A)
        check(not tab.is_visible_in_tree(),"Cross picks up selected object")
        await hold_circle()
    for i in 4: await process_frame
    await hold_triangle()
    check(wheel.visible,"holding Triangle opens actions on the centred ride")
    await press(JOY_BUTTON_DPAD_RIGHT)
    await press(JOY_BUTTON_B)
    check(not wheel.visible and is_instance_valid(ride) and not paused,"Circle cancels")
    await release_triangle()
    await hold_triangle()
    await release_triangle()
    check(not wheel.visible and root.find_child("Ride",true,false)==null,"release without aim only closes")
    await hold_triangle()
    var axis := InputEventJoypadMotion.new()
    axis.axis = JOY_AXIS_LEFT_X
    axis.axis_value = 1.0
    root.push_input(axis,true)
    for i in 4: await process_frame
    check(wheel.get("_selected")>=0,"stick aims an action")
    axis.axis_value = 0.0
    root.push_input(axis,true)
    check(wheel.get("_selected")==-1,"letting go of the stick goes back to the middle")
    await shot("wheel_rest")
    axis.axis_value = 1.0
    root.push_input(axis,true)
    for i in 4: await process_frame
    await shot("wheel")
    await release_triangle()
    for i in 5: await process_frame
    var panel = root.find_child("WindowPanel",true,false)
    check(not wheel.visible and panel!=null,"releasing Triangle opens the aimed ride settings")
    if panel:
        await shot("panel")
        for size in [Vector2i(1920,1080),Vector2i(1600,1200)]:
            root.content_scale_size = size
            for i in 3: await process_frame
            check(panel.get_global_rect().get_center().distance_to(root.get_visible_rect().get_center())<1,"centred at "+str(size))
        await press(JOY_BUTTON_B)
    for i in 4: await process_frame
    check(root.find_child("Ride",true,false)==null,"Circle dismisses settings")
    await press(JOY_BUTTON_START)
    for i in 4: await process_frame
    await shot("newpause")
    var resume = controls.get("_focused")
    await press(JOY_BUTTON_DPAD_DOWN)
    check(resume!=null and controls.get("_focused")!=resume,"pause navigation")
    await press(JOY_BUTTON_DPAD_UP)
    check(paused,"menu button opens pause")
    await press(JOY_BUTTON_A)
    check(not paused,"Cross resumes from pause menu")
    for i in 4: await process_frame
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
    var snapped: Vector3 = camera.get("_target")
    check(snapped.distance_to(before)>10,"left stick travels more than one tile")
    check(is_equal_approx(fposmod(snapped.x,10),5.0) and is_equal_approx(fposmod(snapped.z,10),5.0),"stick returns to tile centre")
    var yaw: float = camera.get("_orbitYaw")
    await stick(JOY_AXIS_RIGHT_X,1.0)
    check(abs(camera.get("_orbitYaw")-yaw)>0.01,"right stick rotates")
    var zoom = camera.get("_zoom")
    await stick(JOY_AXIS_RIGHT_Y,1.0)
    check(is_equal_approx(zoom,camera.get("_zoom")),"right stick tilt is independent of zoom")
    await stick(JOY_AXIS_TRIGGER_RIGHT,1.0)
    check(camera.get("_zoom")<zoom,"R2 zooms in")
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
    for i in 4: await process_frame
    for i in 3: await press(JOY_BUTTON_DPAD_DOWN)
    await press(JOY_BUTTON_A)
    for i in 4: await process_frame
    var options = root.find_children("*","Control",true,false).filter(func(n):return n.has_method("PadApply") and n.is_visible_in_tree())
    check(not options.is_empty(),"pause to settings with d-pad and Cross")
    if not options.is_empty():
        var page = options[0].get("_page")
        await press(JOY_BUTTON_RIGHT_SHOULDER)
        check(options[0].get("_page")!=page,"settings tab changes")
        await press(JOY_BUTTON_DPAD_DOWN)
        await shot("pad_options")
        await press(JOY_BUTTON_B)
        check(not options[0].visible and paused,"Circle returns to pause")
    await press(JOY_BUTTON_START)
    check(not paused,"Start resumes")
    var cursor
    for node in scene.find_children("*","Node",true,false):
        if node.has_method("BeginPlacementById"):
            cursor=node
            break
    if cursor:
        var target := Vector3(525,0,-325)
        camera.HoldView(target+Vector3(0,100,1),target)
        camera.HoldView(at+Vector3(45,65,75),at)
        for i in 4: await process_frame
        await press(JOY_BUTTON_X)
        await press(JOY_BUTTON_X)
        check(cursor.get("_repeatPlacement")==true,"Square duplicates then enables repeat")
        var orientation = cursor.get("PendingTurns")
        await press(JOY_BUTTON_B)
        check(cursor.get("PendingTurns")==posmod(orientation+1,4),"Circle turns object")
        var view_yaw: float = camera.get("_orbitYaw")
        await press(JOY_BUTTON_RIGHT_SHOULDER)
        check(abs(camera.get("_orbitYaw")-view_yaw)>0.5 and cursor.get("PendingTurns")==posmod(orientation+1,4),"R1 turns the view, not the object")
        await press(JOY_BUTTON_LEFT_SHOULDER)
        await shot("pad_series")
        camera.HoldView(target+Vector3(0,100,1),target)
        await press(JOY_BUTTON_Y)
        await press(JOY_BUTTON_Y)
        for i in 5: await process_frame
        await press(JOY_BUTTON_A)
        for i in 6: await process_frame
        check(cursor.get("_tool")==5,"Cross places the ride and starts its queue")
        await press(JOY_BUTTON_DPAD_DOWN)
        check(not controls.get("_buttonMode") and controls.get("_focused")==null,"queue stays on terrain")
        await press(JOY_BUTTON_B)
        check(cursor.BeginPlacementById("features/flobed"),"pick up flower bed")
        await press(JOY_BUTTON_X)
        var count_beds = func(): return loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("footprint") and n.get_meta("dbg_catalog_id","")=="features/flobed").size()
        var beds_before: int = count_beds.call()
        for point in [Vector2(585,-365),Vector2(555,-365),Vector2(455,-325),Vector2(485,-365),Vector2(405,-315)]:
            if count_beds.call() >= beds_before+2: break
            var tile := Vector3(point.x,0,point.y)
            camera.HoldView(tile+Vector3(0,100,1),tile)
            for i in 4: await process_frame
            await press(JOY_BUTTON_A)
            for i in 3: await process_frame
        var beds_after: int = count_beds.call()
        check(cursor.get("_repeatPlacement") and beds_after==beds_before+2,"two successive placements")
        await hold_circle()
        check(not cursor.get("_repeatPlacement"),"held Circle cancels repeat placement")
        camera.ReleaseView()
        var path_tile := Vector3(445,0,-225)
        camera.HoldView(path_tile+Vector3(0,100,1),path_tile)
        for i in 4: await process_frame
        await hold_triangle()
        check(wheel.visible,"tool wheel over empty ground")
        await shot("pad_tools")
        await press(JOY_BUTTON_DPAD_RIGHT)
        await press(JOY_BUTTON_DPAD_RIGHT)
        await release_triangle()
        check(cursor.get("_tool")==1,"wheel selects path")
        check(not loader.IsVisitorPath(26,44),"first path tile starts empty")
        await press(JOY_BUTTON_A)
        check(loader.IsVisitorPath(26,44),"A lays the first path tile immediately")
        await hold_triangle()
        check(wheel.visible,"wheel also opens in path mode")
        await press(JOY_BUTTON_B)
        await release_triangle()
        path_tile.z=-255
        camera.HoldView(path_tile+Vector3(0,100,1),path_tile)
        for i in 4: await process_frame
        await press(JOY_BUTTON_A)
        check(loader.IsVisitorPath(27,44) and loader.IsVisitorPath(28,44) and loader.IsVisitorPath(29,44),"A extends the path")
        await shot("pad_path")
        await press(JOY_BUTTON_B)
        check(cursor.get("_pathAnchor")==null and cursor.get("_tool")==1,"Circle finishes stroke")
        await press(JOY_BUTTON_B)
        camera.ReleaseView()
    else: check(false,"park cursor available")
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
