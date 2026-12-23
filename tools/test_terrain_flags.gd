# godot --headless --fixed-fps 30 --script res://tools/test_terrain_flags.gd -- jungle
extends SceneTree

func _initialize() -> void:
    run.call_deferred()

func run() -> void:
    var park := OS.get_cmdline_user_args()[0]
    var scene := preload("res://scenes/main.tscn").instantiate()
    var loader := scene.get_node("LevelLoader")
    loader.LevelName = park
    root.add_child(scene)
    current_scene = scene
    for frame in 5:
        await process_frame

    # Native anchor table at 0x9d6c84, with Godot Z conversion.
    var expected := []
    for x in [411.25, 451.25, 511.25, 551.25]:
        for z in [-38.75, -50.75]:
            expected.append(Vector3(x, 22, z))
    var flags := loader.find_children("Cloth_flag_pole*", "MeshInstance3D", true, false)
    var ok := flags.size() == 8
    for flag in flags:
        var anchor: Vector3 = flag.position
        var index := expected.find_custom(func(p): return anchor.distance_to(p) < 0.001)
        if index < 0:
            push_error("Unexpected flag at %s" % anchor)
            ok = false
        else:
            expected.remove_at(index)
        var material: ShaderMaterial = flag.mesh.material
        ok = ok and material.get_shader_parameter("logo_atlas") is Texture2D
        ok = ok and flag.get_instance_shader_parameter("logo_row") == (1.0 if anchor.z < -45 else 0.0)
        ok = ok and material.get_shader_parameter("wind_time") > 0.0
    loader.EnableAnimations = false
    if not flags.is_empty():
        var cloth: ShaderMaterial = flags[0].mesh.material
        var paused: float = cloth.get_shader_parameter("wind_time")
        for frame in 3:
            await process_frame
        ok = ok and cloth.get_shader_parameter("wind_time") == paused
    print("FLAGS ", park, " count=", flags.size(), " missing=", expected, " ok=", ok)
    quit(0 if ok and expected.is_empty() else 1)
