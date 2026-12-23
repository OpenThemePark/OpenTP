# Godot .NET --headless --fixed-fps 10 --script res://tools/test_obstacle_menu.gd -- science --skip
extends SceneTree

func _initialize():
    start.call_deferred()

func trigger(item):
    for child in item.get_children():
        if not child.has_method("ShowContextMenu"):
            continue
        child.ShowContextMenu(Vector2(50,50))
        for popup in root.find_children("*","PopupMenu",true,false):
            if not popup.visible:
                continue
            for index in range(popup.item_count):
                if popup.get_item_text(index) == "Trigger obstacle" and not popup.is_item_disabled(index):
                    popup.id_pressed.emit(popup.get_item_id(index))
                    popup.hide()
                    return true
    return false

func snapshot(model):
    var result = []
    for surface in range(model.mesh.get_surface_count()):
        result.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX])
    return result

func exercise(item, loader, skip_at = -1.0):
    var vm = item.get_node_or_null(str(item.name)+"_rse")
    if vm == null or not trigger(item):
        push_error("Missing controller or menu for "+str(item.name))
        return false
    var park = root.get_camera_3d()
    var clips = item.find_children("*_compact_anim","Node",true,false)
    var skipped = false
    var elapsed := 0.0
    var seen := false
    var returned := false
    var moved := false
    var previous := Vector3.ZERO
    var changed := false
    var model = item.find_children("*","MeshInstance3D",true,false)[0]
    var ground = loader.get_node_or_null("floor/tiles/ground_"+str(item.name))
    if loader.LevelName=="water" and item.name=="swamp":
        var box=model.global_transform*model.get_aabb()
        if ground==null or ground.visible or not model.visible or box.size.z<159 or not item.global_basis.y.is_equal_approx(Vector3.UP):
            push_error("Expected uncovered horizontal basin at deployment")
            return false
    var before = []
    for surface in range(model.mesh.get_surface_count()):
        before.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX])
    var idle := 0.0
    while elapsed < 90.0:
        await process_frame
        var dt = root.get_process_delta_time()
        elapsed += dt
        var camera = root.get_camera_3d()
        if camera != park:
            if seen and previous.distance_to(camera.global_position)>0.01:
                moved = true
            seen = true
            previous = camera.global_position
        if seen and camera == park and not returned:
            returned = true
            var noise = loader.get_node_or_null("CinematicTransition/Static")
            print("EXIT ",item.name," ack=",vm.GetVar(1)," static=",noise != null and noise.is_visible_in_tree()," t=",elapsed)
            if vm.GetVar(1)!=1 or not noise or not noise.is_visible_in_tree():
                push_error("Camera returned before obstacle completion or without static")
                return false
        if not changed and elapsed>0.3:
            for surface in range(before.size()):
                if model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX] != before[surface]:
                    changed = true
                    break
        if skip_at >= 0 and not skipped and elapsed >= skip_at:
            var esc = InputEventKey.new()
            esc.keycode = KEY_ESCAPE
            esc.pressed = true
            root.push_input(esc)
            esc.pressed = false
            root.push_input(esc)
            skipped = true
            if paused or root.get_camera_3d()!=park or vm.GetVar(1)!=1:
                push_error("Escape did not finish "+str(item.name))
                paused = false
                return false
        var playing = clips.any(func(c): return loader.IsAnimationPlaying(c))
        idle = idle+dt if not playing and vm.GetVar(1)==1 and camera==park else 0.0
        if idle>0.7:
            break
    var ok = idle>0.7 and (skipped or (changed and (moved if seen else vm.HasVar("VAR_OPN"))))
    if loader.LevelName=="water" and item.name=="swamp":
        print("BASIN restored=",ground.visible," removed=",not model.visible)
        ok = ok and ground.visible and not model.visible
    var final = snapshot(model)
    if skip_at < 0:
        item.set_meta("expected_pose",final)
        if loader.LevelName == "science" and item.name == "falltree":
            # The ground-only final movement must not restore the trunks.
            var surfaces = model.get_meta("SurfaceNames").to_lower().split("|")
            for material in ["trecut","treebark","treebrut","treebbrk"]:
                var index = surfaces.find(material)
                if index < 0:
                    return false
                var high = -INF
                for v in final[index]:
                    high = maxf(high,v.y)
                print("LOGS ",material," highest=",high)
                ok = ok and high < 0
        if loader.LevelName == "arabian" and item.name == "Rock":
            ok = ok and model.get_aabb().end.y < 2
        if loader.LevelName == "arabian" and item.name == "Bridge":
            var deck = 0
            for vertices in final:
                for v in vertices:
                    if v.x>308 and v.x<352 and v.y>3 and v.z<-207 and v.z>-233:
                        deck+=1
            print("DECK ",deck," ",model.get_aabb())
            ok = ok and deck>50
    else:
        ok = ok and skipped and final == item.get_meta("expected_pose")
    print("SKIP ",skip_at," time=",elapsed)
    print("RESULT ",loader.LevelName," ",item.name," camera=",moved," vertex_motion=",changed," restored=",root.get_camera_3d()==park," ack=",vm.GetVar(1)," passed=",ok)
    return ok

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var args = OS.get_cmdline_user_args()
    loader.LevelName = args[0] if not args.is_empty() else "science"
    root.add_child(scene)
    await process_frame
    await process_frame
    # The intro owns Escape until the park camera is restored.
    if loader.LevelName == "wIntro":
        var esc = InputEventKey.new()
        esc.keycode = KEY_ESCAPE
        esc.pressed = true
        root.push_input(esc)
        esc.pressed = false
        root.push_input(esc)
        await process_frame
        await process_frame
        if paused or root.get_camera_3d().process_mode == Node.PROCESS_MODE_DISABLED:
            push_error("Escape did not leave the introduction")
            quit(1)
            return
    var count := 0
    var passed := true
    for item in loader.get_node("obstacles").get_children():
        if not item.get_meta("dbg_is_obstacle",false):
            continue
        count += 1
        if not await exercise(item,loader):
            passed = false
        if args.has("--skip") and not await exercise(item,loader,0.5):
            passed = false
        if args.has("--skip") and not await exercise(item,loader,3.0 if item.get_node(str(item.name)+"_rse").HasVar("VAR_OPN") else 17.0):
            passed = false
        if args.has("--repeat") and not await exercise(item,loader):
            passed = false
    print("OBSTACLES ",loader.LevelName," count=",count," passed=",passed)
    quit(0 if count>0 and passed else 1)
