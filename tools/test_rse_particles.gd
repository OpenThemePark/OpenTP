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

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var intro = OS.get_cmdline_user_args().has("wIntro")
    loader.LevelName = OS.get_cmdline_user_args()[0]
    root.add_child(scene)
    await process_frame
    await process_frame
    var args = OS.get_cmdline_user_args()
    if args.has("catalog") and loader.LevelName == "science":
        for ride in ["bellows","power","spout","robot","twins","wateride","clock","bungee"]:
            var obj
            for n in range(128*128):
                obj = loader.PlaceCatalogObjectAtTileById("rides/"+ride,n%128,n/128)
                if obj: break
            print("PLACED ",ride," ",obj)
            if obj:
                var vm = obj.get_node_or_null(ride+"_rse")
                if vm: vm.RequestOpen()
    var hosts = 0
    for host in loader.find_children("RseParticles","Node3D",true,false):
        if host.has_meta("anchor_count"):
            hosts += 1
            print("HOST ",host.get_parent().get_path()," ",host.get_meta("anchor_count"),"/",host.get_meta("requested_nodes"))
    print("HOSTS ",hosts)
    if args.has("catalog"):
        var active_rides = 0
        for i in 220: await process_frame
        for host in loader.find_children("RseParticles","Node3D",true,false):
            if host.has_meta("cue_count"):
                print("LIVE ",host.get_parent().get_path()," ",host.get_meta("cue_count"))
                if "/placed_objects/rides/" in str(host.get_path()): active_rides += 1
        if loader.LevelName == "science" and active_rides < 3:
            push_error("Missing placed ride effects")
            quit(1)
            return
        quit(0 if hosts>0 else 1)
        return
    var other = args.has("obstacle")
    var cliff = other and args[0]=="arabian" and args[2]=="cliff"
    var origins = {}
    var cliff_checked = false
    var item = loader.get_node("obstacles/"+args[2] if other else ("obstacles/Camera" if intro else "obstacles/gatesobstacle"))
    var fx = item.get_node_or_null("RseParticles")
    if not fx or (not intro and not trigger(item)):
        push_error("No RSE particle host or trigger")
        quit(1)
        return
    # 00499720 + 0049a3d0. Neither table follows the exported name suffixes.
    var expected_markers = {1:43, 4:37, 61:84, 76:57} if cliff else ({3:22, 4:23, 5:28} if not other and not intro else {})
    for node in expected_markers:
        if fx.get_meta("marker_%d"%node,-1) != expected_markers[node]:
            push_error("Wrong MD2 particle marker for node %d"%node)
            quit(1)
            return
    var first_origin = null
    var travel = 0.0
    var checked_fog = false
    var transition = false
    var counts = {}
    var peak = 0
    var seen = {}
    var skip = OS.get_cmdline_user_args().has("skip")
    var captures = [10.7, 13.4, 15.2, 17.6] if intro else [2.4, 4.4, 13.7]
    if other: captures = [11.9,12.9,13.7]
    if cliff: captures = [11.1,12.1,14.7,16.3,17.1]
    var elapsed = 0.0
    while elapsed < (52 if cliff else (36 if intro else 23)):
        await process_frame
        elapsed += root.get_process_delta_time()
        var overlay = loader.get_node_or_null("CinematicTransition/Static")
        if overlay and overlay.is_visible_in_tree(): transition = true
        # The central cliff panel used to receive a second world translation.
        # Check the deformed vertices before the first explosion masks the seam.
        if cliff and not cliff_checked and elapsed >= 10.5:
            var panels = 0
            for model in item.find_children("*","MeshInstance3D",true,false):
                if not model.has_meta("SurfaceNames"): continue
                var names = str(model.get_meta("SurfaceNames")).split("|")
                for surface in names.size():
                    if not names[surface].begins_with("cliff_ob"): continue
                    panels += 1
                    for point in model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]:
                        var pos = model.global_transform * point
                        if pos.x < 560 or pos.x > 650 or pos.z < -410 or pos.z > -330:
                            push_error("Cliff vertex outside obstacle footprint: "+str(pos))
                            quit(1)
                            return
            cliff_checked = panels == 3
            print("CLIFF surfaces in bounds=",panels)
        peak = maxi(peak,fx.get_child_count())
        for emitter in fx.get_children():
            if not intro and emitter.get_meta("rse_node") == 3:
                if first_origin == null: first_origin = emitter.position
                travel = maxf(travel,first_origin.distance_to(emitter.position))
            if seen.has(emitter.name): continue
            seen[emitter.name]=true
            var id = emitter.get_meta("particle_id")
            if cliff and id==24:
                origins[emitter.global_position.snapped(Vector3.ONE*0.1)] = true
            if not checked_fog:
                var env = root.get_camera_3d().environment
                var world = scene.get_node("WorldEnvironment").environment
                if not env or env.fog_enabled == intro:
                    push_error("Unexpected cinematic fog")
                    quit(1)
                    return
                if not intro:
                    for prop in world.get_property_list():
                        if prop.name.begins_with("fog_") and prop.name != "fog_enabled" and env.get(prop.name) != world.get(prop.name):
                            push_error("Fog mismatch " + prop.name)
                            quit(1)
                            return
                checked_fog = true
                print("FOG ",env.fog_enabled)
            if emitter.get_meta("rse_node") == 11:
                if first_origin == null: first_origin = emitter.position
                travel = maxf(travel,first_origin.distance_to(emitter.position))
            counts[id]=counts.get(id,0)+1
            if counts[id] <= 4: print("CUE ",elapsed," ",emitter.name," ",emitter.global_position," visible=",root.get_camera_3d().is_position_in_frustum(emitter.global_position))
        if (other or OS.get_cmdline_user_args().has("capture")) and DisplayServer.get_name() != "headless" and not captures.is_empty() and elapsed >= captures[0]:
            await RenderingServer.frame_post_draw
            root.get_texture().get_image().save_png("user://%s-fx-%s.png" % [loader.LevelName,captures.pop_front()])
        if skip and peak > 0:
            var esc=InputEventKey.new()
            esc.keycode=KEY_ESCAPE
            esc.pressed=true
            root.push_input(esc)
            esc.pressed=false
            root.push_input(esc)
            for i in 10: await process_frame
            break
    var ok = transition != intro and peak>0 and fx.get_child_count()==0
    if not skip and not other:
        ok = ok and (counts.get(60)==120 and counts.get(89)==6 if intro else counts.get(3)==4 and counts.get(2)==2 and counts.get(16)==2)
    if not skip and not other: ok = ok and travel > (30.0 if intro else 0.05)
    if cliff and not skip:
        print("CLIFF distinct blasts=",origins.size())
        ok = ok and cliff_checked and origins.size()==36 and counts.get(24)==36 and counts.get(16)==12 and counts.get(92)==32 and counts.get(79)==2
    print("TRAVEL ",travel," STATIC ",transition)
    print("REPORT ",loader.LevelName," ",counts," peak=",peak," left=",fx.get_child_count()," pass=",ok)
    quit(0 if ok else 1)
