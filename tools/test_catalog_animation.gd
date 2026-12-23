# Godot .NET --headless --fixed-fps 30 --script res://tools/test_catalog_animation.gd -- science
# Godot .NET --headless --fixed-fps 30 --script res://tools/test_catalog_animation.gd -- arabian facilities
extends SceneTree

func _initialize():
    start.call_deferred()

func snapshot(model):
    var result = []
    for surface in range(model.mesh.get_surface_count()):
        result.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX])
        # Visibility clips only change which triangles are drawn.
        result.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_INDEX])
        # Water and screen clips only move texture coordinates.
        result.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_TEX_UV])
    return result

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var args = OS.get_cmdline_user_args()
    loader.LevelName = args[0] if not args.is_empty() else "science"
    var facilities = args.size() > 1 and args[1] == "facilities"
    var categories = ["facilities"] if facilities else ["features", "sideshow"]
    var expected_objects = 8 if facilities else 37
    var expected_clips = (13 if loader.LevelName == "arabian" else 15) if facilities else 123
    loader.PreloadCatalog = true
    root.add_child(scene)
    await process_frame
    await process_frame
    var checks=[]
    var placed=0
    var objects=0
    var clips=0
    var failed=0
    var previews=0
    for template in loader.get_node("_catalog_preview_templates").get_children():
        var id=str(template.get_meta("dbg_catalog_id",""))
        if id.get_slice("/",0) not in categories: continue
        for clip in template.find_children("*_compact_anim","Node",true,false):
            previews+=1
            if not loader.CanControlAnimation(clip) or clip.get_meta("dbg_anim_status","")!="bound": failed+=1
    for template in loader.get_node("_placement_templates").get_children():
        var id=str(template.get_meta("dbg_catalog_id",""))
        if id.get_slice("/",0) not in categories: continue
        objects+=1
        for clip in template.find_children("*_compact_anim","Node",true,false):
            clips+=1
            if not loader.CanControlAnimation(clip) or clip.get_meta("dbg_anim_status","")!="bound":
                print("FAILED ",id," ",clip.name)
                failed+=1
                continue
        var item
        for n in range(128*128):
            item=loader.PlaceCatalogObjectAtTileById(id,n%128,n/128)
            if item: break
        if not item:
            print("NO_PLACEMENT ",id)
            continue
        placed+=1
        print("PLACED ",id)
        for clip in item.find_children("*_compact_anim","Node",true,false):
            checks.append([clip,snapshot(clip.get_parent()),false,false,false,0.0,id])
    if facilities:
        for id in ["facilities/ftoilet", "facilities/mtoilet"]:
            if not checks.any(func(c): return c[6] == id and str(c[0].name).ends_with("c_compact_anim")):
                failed+=1
    for frame in range(260):
        await process_frame
        for c in checks:
            if not loader.IsAnimationPlaying(c[0]): continue
            if c[0].name=="fountm_compact_anim" and loader.IsAnimationPlaying(c[0].get_parent().get_node("fountc_compact_anim")):
                failed+=1
            c[2]=true
            var t=c[0].get_meta("dbg_anim_rebuild_time_ticks",0.0)
            if not c[3] and snapshot(c[0].get_parent())!=c[1]: c[3]=true
            if t<c[5]: c[4]=true
            c[5]=t
    for c in checks:
        if c[2] or str(c[0].name).to_lower().ends_with("c_compact_anim"): print("TRACK ",c[6]," ",c[0].name," ",c.slice(2,6))
        if str(c[0].name).to_lower().ends_with("c_compact_anim") and (not c[3] or loader.IsAnimationPlaying(c[0])): failed+=1
        if c[0].name=="fountm_compact_anim" and not c[4]: failed+=1
        loader.SeekAnimation(c[0],0.0)
        var initial=snapshot(c[0].get_parent())
        var moved=false
        for frac in [0.01,0.025,0.2,0.5,0.8,1.0]:
            loader.SeekAnimation(c[0],frac)
            var current=snapshot(c[0].get_parent())
            if current.size()!=initial.size() or current.is_empty(): failed+=1
            if current!=initial: moved=true
        # Hold clips only carry a duration.
        if not moved and not c[0].get_meta("dbg_anim_hold",false):
            print("STATIC ",c[6]," ",c[0].name)
            failed+=1
    print("REPORT objects=",objects," placed=",placed," clips=",clips," preview=",previews," failures=",failed)
    quit(0 if objects==expected_objects and placed==expected_objects and clips==expected_clips and previews==expected_clips and checks.size()==expected_clips and failed==0 else 1)
