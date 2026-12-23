# Run with Godot .NET --script res://tools/test_science_bridge.gd
extends SceneTree

func _initialize():
    start.call_deferred()

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    scene.get_node("LevelLoader").LevelName = "science"
    root.add_child(scene)
    await process_frame
    await process_frame
    var bridge = scene.get_node("LevelLoader/obstacles/Bridge")
    var model = bridge.get_node("bridge_MD2")
    var bounds: AABB = model.global_transform * model.get_aabb()
    var center := bounds.get_center()
    # ShapeOffset 59,17 and 14x8 cells. The decorative edges extend past the footprint.
    var aligned := absf(center.x - 660.0) < 3 and absf(center.z + 210.0) < 1
    print("BRIDGE bounds=",bounds," center=",center," aligned=",aligned)
    if not aligned or not scene.has_node("LevelLoader/floor"):
        quit(1)
        return
    var loader = scene.get_node("LevelLoader")
    var park = root.get_camera_3d()
    var mode = park.process_mode
    var vm = bridge.get_node("Bridge_rse")
    var deployment = model.get_node("bridgem2_compact_anim")
    var settled = model.get_node("bridgem3_compact_anim")
    var start_ms = Time.get_ticks_msec()
    var first := false
    var crossed := false
    var restored := false
    var shown := false
    var elapsed := 0.0
    loader.TriggerObstacleAnimation(bridge)
    while elapsed < 50.0:
        await process_frame
        elapsed += root.get_process_delta_time()
        var camera = root.get_camera_3d()
        var tick = deployment.get_meta("dbg_anim_rebuild_time_ticks", -1.0)
        if camera != park and tick >= 0:
            var pos = camera.global_position
            if not first:
                first = pos.distance_to(Vector3(564.61,28.21,-173.93)) < 3.0
                start_ms = Time.get_ticks_msec()
            crossed = crossed or (pos.x > 690 and pos.y < 12)
            if not shown and tick > 0 and tick < 50:
                # The child cutouts start below ground and move onto the west bank.
                var count := 0
                for surface in range(model.mesh.get_surface_count()):
                    for v in model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]:
                        if v.x < 601 and v.y > 4 and v.z < -180 and v.z > -240:
                            count += 1
                shown = count >= 30
                print("BRIDGE child vertices=",count)
            if model.get_aabb().size.z > 81:
                push_error("Stretched deck outside the footprint")
                quit(1)
                return
        elif first and not restored:
            restored = camera == park and park.process_mode == mode
            print("BRIDGE camera wall_seconds=", (Time.get_ticks_msec()-start_ms)/1000.0," game_seconds=",elapsed)
        if restored and settled.get_meta("dbg_anim_rebuild_time_ticks", -1.0) > 48.9:
            break
    var passed = first and shown and crossed and restored and vm.GetVar(1)==1 and deployment.get_meta("dbg_anim_rebuild_time_ticks",-1.0)>699.9 and settled.get_meta("dbg_anim_rebuild_time_ticks",-1.0)>48.9
    print("BRIDGE children=",shown," crossed=",crossed," restored=",restored," passed=",passed)
    quit(0 if passed else 1)
