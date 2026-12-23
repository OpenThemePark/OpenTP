# Start the normal scene with a different park for this run only.
extends SceneTree

const PARKS := ["science", "water", "arabian", "fantasy", "hallow", "jungle", "space", "wIntro", "lobby", "menu"]

func _initialize() -> void:
    _launch.call_deferred()

# Accept both the positional Godot CLI and the local launcher's --level form.
# With no explicit park, keep the default configured in main.tscn.
static func parse_args(args: PackedStringArray) -> Dictionary:
    var park := ""
    var intro := false
    var i := 0
    while i < args.size():
        var token := args[i].strip_edges()
        i += 1
        if token.is_empty() or token == "--" or token == "--level":
            continue
        if token.begins_with("--level="):
            token = token.trim_prefix("--level=").strip_edges()
            if token.is_empty():
                continue
        elif token == "--cameraIntro" or token.begins_with("--cameraIntro="):
            var value := "true"
            if token.contains("="):
                value = token.get_slice("=", 1)
            elif i < args.size() and args[i].to_lower() in ["true", "false", "1", "0"]:
                value = args[i]
                i += 1
            if value.to_lower() not in ["true", "false", "1", "0"]:
                return {}
            intro = value.to_lower() in ["true", "1"]
            continue
        if not park.is_empty():
            return {}
        for candidate: String in PARKS:
            if candidate.nocasecmp_to(token) == 0:
                park = candidate
                break
        if park.is_empty():
            return {}
    return {"park": park, "intro": intro}

func _launch() -> void:
    var args := OS.get_cmdline_user_args()
    var options := parse_args(args)
    if options.is_empty():
        push_error("Invalid park arguments %s. Use --level <park> [--cameraIntro true|false]. Parks: %s" % [args, ", ".join(PARKS)])
        quit(2)
        return
    var scene := preload("res://scenes/main.tscn").instantiate()
    var loader := scene.get_node("LevelLoader")
    if not options.park.is_empty():
        loader.LevelName = options.park
    # wIntro, the menu and the lobby have their own camera handling.
    scene.ArrivalCamera = options.intro and loader.LevelName not in ["wIntro", "lobby", "menu"]
    print("[Launch] Park=%s, cameraIntro=%s" % [loader.LevelName, scene.ArrivalCamera])
    root.add_child(scene)
    current_scene = scene
