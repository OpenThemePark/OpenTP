# Godot .NET --headless --fixed-fps 30 --script res://tools/test_arabian_snake.gd
extends SceneTree

func _initialize():
    run.call_deferred()

func fail(reason):
    push_error(reason)
    quit(1)

func run():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "arabian"
    root.add_child(scene)
    await process_frame
    await process_frame
    var item = loader.get_node_or_null("features/instal2")
    if item == null or not item.is_visible_in_tree() or item.get_meta("dbg_sam_id", -1) != 3708:
        return fail("Arabian feature 3708 missing")
    var clips = item.find_children("*_compact_anim", "Node", true, false)
    if clips.size() != 1 or not loader.CanControlAnimation(clips[0]):
        return fail("Expected the instal2m clip")
    var clip = clips[0]
    var model = clip.get_parent() as MeshInstance3D
    if model == null or model.mesh == null or not model.is_visible_in_tree():
        return fail("Invisible Arabian jar and snake")

    # Independent reference from MD2 source vertices, packed 0x1000 frames,
    # helper 4 and its 0x199 keys, then jar. Z is reversed in Godot.
    # After the snake drops into the jar the jar alone defines the AABB.
    var jar = [Vector3(678.553, 2.220, -117.538), Vector3(699.956, 41.779, -98.066)]
    var poses = [
        [0, jar],
        [109, [Vector3(678.553, 2.220, -117.538), Vector3(699.956, 65.026, -97.565)]],
        [230, [Vector3(674.298, 2.220, -117.538), Vector3(699.956, 68.680, -98.066)]],
        [256, [Vector3(669.227, 2.220, -130.018), Vector3(699.956, 53.399, -98.066)]],
        [325, jar],
        [0, jar],
    ]
    for pose in poses:
        loader.SeekAnimation(clip, float(pose[0]) / 325.0)
        var tick = clip.get_meta("dbg_anim_rebuild_time_ticks", -1.0)
        var box: AABB = (loader.global_transform.affine_inverse() * model.global_transform) * model.get_aabb()
        print("ARABIAN_SNAKE tick=", tick, " min=", box.position, " max=", box.end)
        if absf(tick - pose[0]) > 0.01 or box.position.distance_to(pose[1][0]) > 0.1 or box.end.distance_to(pose[1][1]) > 0.1:
            return fail("Arabian snake outside authored pose at tick " + str(pose[0]))
    quit(0)
