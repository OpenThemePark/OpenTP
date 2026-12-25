# Godot .NET --headless --fixed-fps 30 --script res://tools/test_ground_decals.gd
extends SceneTree

func _initialize():
    run.call_deferred()

func run():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "jungle"
    root.add_child(scene)
    for i in 30: await process_frame
    var failures := 0
    var objects := []
    for id in ["camera", "pelbin", "bush", "bush02", "fountain"]:
        var item = loader.PlaceCatalogObjectAtTileById("features/" + id, 26, 43 + objects.size())
        if not item:
            push_error("Could not place " + id)
            failures += 1
        else:
            objects.append(item)
    # Construction rewrites the vertices. Check the finished pose on a level patch.
    for i in 180: await process_frame
    for item in objects:
        var plate: PackedVector3Array = item.get_meta("plate_points")
        var floor_y := INF
        for point in plate: floor_y = minf(floor_y, point.y)
        var layers := 0
        for part in item.find_children("*", "MeshInstance3D", true, false):
            for index in part.mesh.get_surface_count():
                var mat = part.get_active_material(index)
                if not mat is ShaderMaterial: continue
                var texture = mat.get_shader_parameter("Color")
                if not texture or texture.get_meta("alpha_mode", 0) == 0: continue
                var low := INF
                var high := -INF
                for vertex in part.mesh.surface_get_arrays(index)[Mesh.ARRAY_VERTEX]:
                    var y: float = (part.global_transform * vertex).y
                    low = minf(low, y)
                    high = maxf(high, y)
                if high > floor_y + 0.2:
                    if mat.render_priority < 0:
                        push_error("Raised detail sorted as ground on " + str(item.name))
                        failures += 1
                    continue
                layers += 1
                if low <= floor_y + 0.001 or mat.render_priority >= 0:
                    push_error("Ground overlap or wrong transparency order on " + str(item.name))
                    failures += 1
        if not layers:
            push_error("No ground layer on " + str(item.name))
            failures += 1
        print("DECALS ", item.name, " ", layers)
    print("GROUND_DECALS failures=", failures)
    quit(failures)
