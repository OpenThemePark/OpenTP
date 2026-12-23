extends SceneTree
# Usage: -- <park>. Terrain clips, scape.omp particles and river sounds.
var scene

func _initialize():
    scene = load("res://scenes/main.tscn").instantiate()
    run.call_deferred()

func run():
    var park: String = OS.get_cmdline_user_args()[0]
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = park
    root.add_child(scene)
    var heard := {}
    for i in 240:
        await process_frame
        for player in loader.find_children("*", "AudioStreamPlayer3D", true, false):
            if player.playing and player.get_parent().name.begins_with("Sound_"):
                heard[String(player.get_parent().name)] = true

    var failures := 0
    var terrain = loader.get_node("terrain")
    var clips := 0
    for node in terrain.find_children("*", "Node", true, false):
        if node.has_meta("dbg_anim_file"):
            clips += 1
            if not loader.IsAnimationPlaying(node):
                print("STOPPED clip ", node.name)
                failures += 1
    var scape = terrain.get_node_or_null("Scape")
    var sounds := 0
    var playing := 0
    var particles := 0
    var emitting := 0
    if scape:
        for child in scape.get_children():
            if child.name.begins_with("Particle_"):
                particles += 1
                var draw = child.find_children("*", "MultiMeshInstance3D", true, false)
                if draw.size() and draw[0].multimesh.visible_instance_count > 0: emitting += 1
            else:
                sounds += 1
                var ok: bool = heard.has(String(child.name))
                if ok: playing += 1
                print(child.name, " at ", Vector3i(child.global_position), " distance=",
                    int(root.get_camera_3d().global_position.distance_to(child.global_position)),
                    " heard=", ok)
    if playing != sounds or emitting != particles: failures += 1
    print("SCAPE ", park, " clips=", clips, " sounds=", playing, "/", sounds,
        " particles=", emitting, "/", particles, " passed=", failures == 0)
    quit(1 if failures else 0)
