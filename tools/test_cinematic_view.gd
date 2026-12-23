# Godot .NET --headless --fixed-fps 30 --script res://tools/test_cinematic_view.gd -- science
extends SceneTree
func _initialize():
    start.call_deferred()

func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var loader=scene.get_node("LevelLoader")
    var level=OS.get_cmdline_user_args()[0]
    loader.LevelName=level
    var park=scene.get_node("Camera")
    var far_before=park.far
    var original=park.environment
    root.add_child(scene)
    await process_frame
    await process_frame
    var ground=scene.get_node("CamcorderCamera")
    var world=scene.get_node("WorldEnvironment").environment
    var ok=scene.get_node("SkyBox").LevelName==level
    if level!="wIntro":
        # Allow the independent startup showcase to restore its saved view.
        await create_timer(5.2).timeout
        var bridge=loader.get_node("obstacles/Bridge")
        loader.TriggerObstacleAnimation(bridge)
        for i in 90:
            await process_frame
            if root.get_camera_3d()!=park: break
        ok=ok and root.get_camera_3d()!=park
    var cam=root.get_camera_3d()
    var env=cam.environment
    ok=ok and env!=null and env.fog_enabled and env.fog_light_color==world.fog_light_color and env.fog_depth_end==world.fog_depth_end and cam.far==ground.far and cam.near==ground.near and cam.cull_mask==ground.cull_mask
    print("ATMOSPHERE ",level," ",ok," ",cam.name," ",cam.far," ",env)
    if DisplayServer.get_name()!="headless":
        await RenderingServer.frame_post_draw
        root.get_texture().get_image().save_png("res://view"+level+".png")
    var e=InputEventKey.new()
    e.keycode=KEY_ESCAPE
    e.pressed=true
    root.push_input(e)
    e.pressed=false
    root.push_input(e)
    for i in 6: await process_frame
    print("RETURN ",park.current," ",park.environment," ",park.far," ",world.fog_enabled)
    ok=ok and park.current and park.environment==original and park.far==far_before and not world.fog_enabled
    if level!="wIntro":
        var picker=scene.find_child("MissionPreview",true,false)
        ok=ok and picker.get_parent().get_child(2).text.ends_with("1/4")
        if DisplayServer.get_name()!="headless":
            e.keycode=KEY_F1
            e.pressed=true
            root.push_input(e)
            for i in 3: await process_frame
            await RenderingServer.frame_post_draw
            root.get_texture().get_image().save_png("res://menu"+level+".png")
    print("RESTORE ",level," passed=",ok)
    quit(0 if ok else 1)
