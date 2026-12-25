# Original Water assets, Godot .NET --headless --fixed-fps 30 --script res://tools/test_path_texture_collision.gd
extends SceneTree

func _initialize():
    run.call_deferred()

func ground_texture(item):
    for mesh in item.find_children("*", "MeshInstance3D", true, false):
        var names := str(mesh.get_meta("SurfaceNames", "")).to_lower().split("|")
        var index := names.find("ww_cnr1")
        if index >= 0:
            return mesh.get_active_material(index).get_shader_parameter("Color")
    return null

func run():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "water"
    root.add_child(scene)
    for i in 30: await process_frame

    # Both files are called ww_cnr1.fsh. Path turns are wooden planks (128px)
    # while the shared model texture is snow and rocks (64px).
    var failures := 0
    var turns := 0
    for mesh in loader.find_children("*", "MeshInstance3D", true, false):
        if str(mesh.get_meta("dbg_path_texture_suffix", "")).to_lower() != "ww_cnr1": continue
        turns += 1
        var path = mesh.get_active_material(0).get_shader_parameter("Color")
        if not path or path.get_size() != Vector2(128, 128): failures += 1
    if not turns: failures += 1

    var reference = null
    for id in ["features/fountain", "features/lrock", "features/ltree", "rides/bounce",
            "rides/lake", "rides/slghswg", "rides/tourride", "rides/wspout", "shops/balloon",
            "shops/brolly", "shops/chipshop", "shops/costshop", "shops/hotdog", "shops/icecrm",
            "sideshow/arcade", "rides/wateride"]:
        # The water ride's catalogue uses a different model from its placed base.
        var placed: bool = id == "rides/wateride"
        var item = loader.PlaceCatalogObjectAtTileById(id, 24, 42) if placed else loader.BuildCatalogPreviewNode(id.get_slice("/", 0), id.get_slice("/", 1))
        var texture = ground_texture(item) if item else null
        if not texture or texture.get_size() != Vector2(64, 64) or (reference and texture != reference):
            push_error("Wrong ground texture for " + id)
            failures += 1
        elif not reference:
            reference = texture
        if item and not placed: item.free()
        await process_frame
    print("WATER_TEXTURES path_turns=", turns, " failures=", failures)
    quit(failures)
