extends SceneTree
# Usage: -- [park]. Selects entries in the build menu as a player does and reports
# the longest frame while each preview loads. Run on a virtual display.
var scene

func _initialize():
    scene = load("res://scenes/main.tscn").instantiate()
    run.call_deferred()

func run():
    var args := OS.get_cmdline_user_args()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = args[0] if args.size() else "science"
    root.add_child(scene)
    for i in 120: await process_frame
    var dialog
    for node in root.find_children("*", "Control", true, false):
        if node.get_script() and node.get_script().resource_path.ends_with("IncAttractDialog.cs"):
            dialog = node
    var opened := Time.get_ticks_usec()
    dialog.Open("")
    print("OPEN ", (Time.get_ticks_usec() - opened) / 1000, " ms")
    for i in 60: await process_frame

    var worst_all := 0.0
    var failures := 0
    var count := 0
    for tree in dialog.find_children("*", "Tree", true, false):
        var items = tree.get_root().get_children()
        for item in items.slice(0, 8):
            var last := Time.get_ticks_usec()
            var worst := 0.0
            var frames := 0
            tree.set_selected(item, 0)
            var call_ms := (Time.get_ticks_usec() - last) / 1000.0
            while frames < 240:
                await process_frame
                var now := Time.get_ticks_usec()
                worst = max(worst, (now - last) / 1000.0)
                last = now
                frames += 1
                var shown := false
                for node in dialog.find_children("*", "Node3D", true, false):
                    if node.has_meta("dbg_catalog_id") and not node.is_queued_for_deletion(): shown = true
                var missing := false
                for label in dialog.find_children("*", "Label", true, false):
                    if label.visible and label.text.begins_with("Preview unavailable"): missing = true
                if (shown or missing) and frames >= 3:
                    if missing: failures += 1
                    break
            if frames >= 240: failures += 1
            count += 1
            worst_all = max(worst_all, worst)
            print("PREVIEW ", item.get_text(0), " select=%.0fms worst=%.0fms frames=%d" % [call_ms, worst, frames])
    print("CATALOG_PREVIEW count=", count, " worst=%.0fms" % worst_all, " unavailable=", failures)
    quit(1 if count == 0 else 0)
