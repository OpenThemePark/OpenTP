# Godot .NET --headless --fixed-fps 30 --script res://tools/test_gate_toggle.gd -- science
extends SceneTree

func _initialize():
    start.call_deferred()

func click(item,expected):
    for child in item.get_children():
        if not child.has_method("ShowContextMenu"): continue
        child.ShowContextMenu(Vector2(50,50))
        for popup in root.find_children("*","PopupMenu",true,false):
            if not popup.visible: continue
            for index in popup.item_count:
                if popup.get_item_text(index)==expected and not popup.is_item_disabled(index):
                    popup.id_pressed.emit(popup.get_item_id(index))
                    popup.hide()
                    return true
            print("UNEXPECTED ",popup.get_item_text(1)," disabled=",popup.is_item_disabled(1))
            popup.hide()
    return false

func pose(gate):
    var result=[]
    for mesh in gate.find_children("*","MeshInstance3D",true,false):
        for i in mesh.mesh.get_surface_count():
            result.append(mesh.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX])
    return result

func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var loader=scene.get_node("LevelLoader")
    loader.LevelName=OS.get_cmdline_user_args()[0]
    root.add_child(scene)
    for i in 4: await process_frame
    var item=loader.get_node_or_null("features/Gates")
    if item==null: item=loader.get_node("features/gates")
    var vm=item.get_node(str(item.name)+"_rse")
    var sounds=[]
    vm.ScriptEvent.connect(func(k,n,v):
        if k==4: sounds.append(v))
    var initial=pose(item)
    var check_pose=loader.LevelName in ["hallow","fantasy"]
    var open_sound=156 if loader.LevelName=="hallow" else 126
    var ok=vm.GetVar(0)==0 and vm.GetVar(1)==0
    if loader.LevelName=="science":
        # Entrance columns 47 and 48 straddle world X=480. The closed
        # gate sits across row 17, including its animated electricity.
        var model=item.find_children("*","MeshInstance3D",true,false)[0]
        var bounds=model.global_transform*model.get_aabb()
        ok=ok and absf(bounds.get_center().x-480.0)<0.1 and bounds.position.z>=-185 and bounds.end.z<=-165 and bounds.position.y>-0.1
        print("GATE_BOUNDS ",bounds," aligned=",ok)
    for target in [1,0,1,0]:
        var label="Open" if target==1 else "Close"
        var previous=pose(item)
        sounds.clear()
        if not click(item,label) or vm.GetVar(0)!=target:
            ok=false
            break
        var motion=0
        var elapsed=0
        for frame in 350:
            elapsed+=1
            await process_frame
            var current=pose(item)
            if previous!=current: motion+=1
            previous=current
            if vm.GetVar(1)==target: break
        print("GATE ",loader.LevelName," ",label," status=",vm.GetVar(1)," motion=",motion," sounds=",sounds," clip=",vm.get_meta("dbg_rse_last_trigger",""))
        ok=ok and vm.GetVar(1)==target and motion>1 and sounds.has(open_sound+1-target)
        if check_pose:
            # At 30 fps the 50-tick section must end before the extra Hallow
            # rotation keys. Fantasy also waits 300 ms on close.
            ok=ok and elapsed<=65 and motion>=45 and motion<=52
            if target==1:
                ok=ok and previous!=initial
                for i in 120:
                    await process_frame
                    if vm.GetVar(0)!=1 or vm.GetVar(1)!=1 or pose(item)!=previous:
                        ok=false
                        break
            elif loader.LevelName=="hallow":
                ok=ok and previous==initial
            print("GATE_POSE elapsed=",elapsed," initial=",previous==initial," checks=",ok)
        for i in 3: await process_frame
    print("GATE_TEST ",loader.LevelName," passed=",ok)
    quit(0 if ok else 1)
