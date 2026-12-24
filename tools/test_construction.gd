# Placing a ride, shop or sideshow as a normal game does (no catalog preload) must
# play its construction to the end; the object's script must not cut it.
# Usage: -- <park>
extends SceneTree

var scene: Node

func _initialize() -> void:
    scene = load("res://scenes/main.tscn").instantiate()
    _run.call_deferred()

func _run() -> void:
    var loader = scene.get_node("LevelLoader")
    var args := OS.get_cmdline_user_args()
    loader.LevelName = args[0] if not args.is_empty() else "science"
    root.add_child(scene)
    await process_frame
    await process_frame
    var ids := []
    for category in ["rides", "shops", "sideshow"]:
        var games = load("res://tools/game_data.gd").new()
        var data: String = games.world() if loader.LevelName in ["jungle", "hallow", "fantasy", "space"] else games.inc()
        var dir := "%s/levels/%s/%s" % [data, loader.LevelName, category]
        for file in DirAccess.get_files_at(dir):
            if file.to_lower().ends_with(".wad"):
                ids.append("%s/%s" % [category, file.get_basename()])
    var checks := []
    for id in ids:
        var item = null
        for n in range(128 * 128):
            item = loader.PlaceCatalogObjectAtTileById(id, n % 128, n / 128)
            if item:
                break
        if not item:
            continue
        # The object's own clip. Secondary pieces (walrus2-c, st-entr-c) are not
        # started by placement; how the game starts them is not known.
        var own := "%sc_compact_anim" % id.get_slice("/", 1)
        for clip in item.find_children("*c_compact_anim", "Node", true, false):
            if str(clip.name).nocasecmp_to(own) == 0:
                checks.append([id, clip])
    var failed := 0
    for frame in 20:
        await process_frame
    for check in checks:
        if not loader.IsAnimationPlaying(check[1]):
            print("CUT ", check[0], " ", check[1].name)
            failed += 1
    print("CONSTRUCTION ", loader.LevelName, " clips=", checks.size(), " cut=", failed, " passed=", failed == 0 and not checks.is_empty())
    quit(0 if failed == 0 and not checks.is_empty() else 1)
