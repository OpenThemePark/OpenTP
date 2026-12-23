# Godot .NET --headless --fixed-fps 30 --script res://tools/test_feature_animation.gd -- science
extends SceneTree

func _initialize():
    start.call_deferred()

func snapshot(model):
    var result = []
    for surface in range(model.mesh.get_surface_count()):
        result.append(model.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX])
    return result

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var args = OS.get_cmdline_user_args()
    loader.LevelName = args[0] if not args.is_empty() else "science"
    root.add_child(scene)
    await process_frame
    await process_frame
    var checks=[]
    for item in loader.get_node("features").get_children():
        var vm=item.get_node_or_null(str(item.name)+"_rse")
        if not item.visible or not vm: continue
        for clip in item.find_children("*_compact_anim","Node",true,false):
            if not loader.CanControlAnimation(clip): continue
            var model=clip.get_parent()
            checks.append([item.name,clip,snapshot(model),false,0,0])
    var elapsed=0.0
    while elapsed<8.0:
        await process_frame
        elapsed+=root.get_process_delta_time()
        for c in checks:
            var tick=c[1].get_meta("dbg_anim_rebuild_time_ticks",-1.0)
            if tick<c[4] and tick>=0: c[5]+=1
            c[4]=tick
            if not c[3] and tick>0: c[3]=snapshot(c[1].get_parent())!=c[2]
    var count=0
    for c in checks:
        print("FEATURE ",c[0]," ",c[1].name," changed=",c[3]," wraps=",c[5]," tick=",c[4])
        if c[0] in ["install1","instal2"] and c[3] and c[5]>0 and loader.IsAnimationPlaying(c[1]): count+=1
    print("SCIENCE_LOOPS ",count)
    quit(0 if loader.LevelName!="science" or count==2 else 1)
