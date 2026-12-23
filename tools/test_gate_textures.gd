# Godot .NET --headless --fixed-fps 60 --script res://tools/test_gate_textures.gd -- water
extends SceneTree
func _initialize():
    start.call_deferred()

func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var loader=scene.get_node("LevelLoader")
    var level=OS.get_cmdline_user_args()[0]
    loader.LevelName=level
    root.add_child(scene)
    var gate=loader.get_node("features/Gates")
    var vm=gate.get_node("Gates_rse")
    var model=gate.find_children("*","MeshInstance3D",true,false)[0]
    var names=model.get_meta("SurfaceNames").to_lower().split("|")
    var index=names.find("walface01" if level=="water" else "lightning01")
    print("SLOTS ",names," index=",index)
    if index<0:
        quit(1)
        return
    var required=8 if level=="water" else 3
    var ok=true
    for target in [0,1,0]:
        var seen={}
        var order=[]
        vm.SetVar(0,target)
        for frame in 520:
            await process_frame
            var material=model.get_surface_override_material(index)
            var texture=material.get_shader_parameter("Color")
            if not seen.has(texture): seen[texture]=seen.size()
            if order.is_empty() or order.back()!=seen[texture]: order.append(seen[texture])
            if frame>10 and vm.GetVar(1)==target and seen.size()==required:break
        print("TEXTURES ",level," ",target," count=",seen.size()," order=",order.slice(0,26)," frames=",order.size()," status=",vm.GetVar(1))
        ok=ok and seen.size()==required and vm.GetVar(1)==target
    print("TEXTURE_TEST ",level," passed=",ok)
    quit(0 if ok else 1)
