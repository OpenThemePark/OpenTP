extends SceneTree
# Usage: -- [park]. Selects entries in the build menu as a player does and reports
# the longest frame while each preview loads. Run on a virtual display.
var scene

func _initialize():
    scene = load("res://scenes/main.tscn").instantiate()
    run.call_deferred()

# Sample local vertices so rotation of the preview pivot alone cannot pass.
func check_scripted_preview(model):
    var id = model.get_meta("dbg_catalog_id")
    var poses := {}
    var bubbles := false
    for tick in 90:
        await process_frame
        if tick % 5 != 0: continue
        if id == "sideshow/squark":
            var vertices := []
            for part in model.find_children("*", "MeshInstance3D", true, false):
                if part.name == "PreviewGround": continue
                for index in part.mesh.get_surface_count():
                    vertices.append(part.mesh.surface_get_arrays(index)[Mesh.ARRAY_VERTEX])
            poses[hash(vertices)] = true
        for draw in model.find_children("*", "MultiMeshInstance3D", true, false):
            if draw.get_parent().get_meta("particle_id", -1) == 58 and draw.multimesh.visible_instance_count > 0:
                bubbles = true
    print("SCRIPTED ", id, " poses=", poses.size(), " bubbles=", bubbles)
    return not model.has_node("ParkSounds") and (bubbles if id == "shops/coconut" else poses.size() > 1)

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
    var scripted := {}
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
                    if node.has_meta("dbg_catalog_id") and not node.is_queued_for_deletion():
                        shown = true
                        var ground = node.get_node_or_null("PreviewGround")
                        if "ticket" in item.get_text(1):
                            if ground: failures += 1
                        elif not ground or not ground.material_override.get_shader_parameter("Color"):
                            push_error("Missing preview ground for " + str(node.get_meta("dbg_catalog_id")))
                            failures += 1
                            break
                var missing := false
                for label in dialog.find_children("*", "Label", true, false):
                    if label.visible and label.text.begins_with("Preview unavailable"): missing = true
                if (shown or missing) and frames >= 3:
                    if missing: failures += 1
                    break
            if frames >= 240: failures += 1
            if loader.LevelName == "jungle":
                for preview in dialog.find_children("*", "Node3D", true, false):
                    if preview.is_queued_for_deletion(): continue
                    if preview.get_meta("dbg_catalog_id", "") in ["sideshow/squark", "shops/coconut"]:
                        scripted[preview.get_meta("dbg_catalog_id")] = true
                        if not await check_scripted_preview(preview):
                            push_error("Missing preview animation or particles for " + str(preview.name))
                            failures += 1
            count += 1
            worst_all = max(worst_all, worst)
            print("PREVIEW ", item.get_text(0), " select=%.0fms worst=%.0fms frames=%d" % [call_ms, worst, frames])
    if loader.LevelName == "jungle":
        if scripted.size() != 2:
            push_error("Expected both scripted Jungle preview fixtures")
            failures += 1
        # A 32-bit WCT with byte 1 clear. Its opening must reveal the counter behind it.
        var shop = loader.BuildCatalogPreviewNode("shops", "coconut")
        var window_ok := false
        for mesh in shop.find_children("*", "MeshInstance3D", true, false):
            var names := str(mesh.get_meta("SurfaceNames", "")).split("|")
            var frame := names.find("cn_win")
            if frame < 0 or not names.has("bu_win"): continue
            var material = mesh.get_active_material(frame)
            var image = material.get_shader_parameter("Color").get_image()
            window_ok = image.get_pixel(32, 32).a == 0 and image.get_pixel(3, 32).a > 0.9 and material.get_shader_parameter("AlphaRef") != null
        shop.free()
        if not window_ok:
            push_error("Shop window mask missing")
            failures += 1
    print("CATALOG_PREVIEW count=", count, " worst=%.0fms" % worst_all, " unavailable=", failures)
    quit(1 if count == 0 or failures > 0 else 0)
