# Godot .NET --headless --fixed-fps 30 --script res://tools/test_obstacle_sound.gd -- science
extends SceneTree

func _initialize():
    start.call_deferred()

func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var loader=scene.get_node("LevelLoader")
    loader.LevelName=OS.get_cmdline_user_args()[0]
    root.add_child(scene)
    await process_frame
    await process_frame
    AudioServer.add_bus()
    var bus=AudioServer.bus_count-1
    AudioServer.set_bus_name(bus,"ObstacleCapture")
    var capture=AudioEffectCapture.new()
    capture.buffer_length=1.0
    AudioServer.add_bus_effect(bus,capture)
    var park=root.get_camera_3d()
    var bridge=loader.get_node("obstacles/Bridge")
    var ok=true
    for attempt in 2:
        loader.TriggerObstacleAnimation(bridge)
        var transition=false
        var heard={}
        var peak=0.0
        capture.clear_buffer()
        for frame in 340:
            await process_frame
            var noise=loader.get_node_or_null("CinematicTransition/Static")
            if noise and noise.is_visible_in_tree(): transition=true
            if not bridge.find_children("*","AudioStreamPlayer3D",true,false).is_empty(): ok=false
            for player in bridge.find_children("*","AudioStreamPlayer",true,false):
                if not player.playing or player.bus=="ObstacleCapture": continue
                var camera=root.get_camera_3d()
                if camera==park: continue
                player.bus="ObstacleCapture"
                heard[player.get_meta("rse_sound")]=true
            for sample in capture.get_buffer(capture.get_frames_available()):
                peak=maxf(peak,sample.length())
            if peak>0.001 and heard.has(261) and heard.has(258): break
        print("OBSTACLE_AUDIO ",loader.LevelName," attempt=",attempt," peak=",peak," sounds=",heard)
        ok=ok and transition and peak>0.001 and heard.has(261) and heard.has(258)
        var escape=InputEventKey.new()
        escape.keycode=KEY_ESCAPE
        escape.pressed=true
        root.push_input(escape)
        escape.pressed=false
        root.push_input(escape)
        for i in 5: await process_frame
        if not park.current or not bridge.find_children("*","AudioStreamPlayer",true,false).is_empty(): ok=false
    print("AUDIO_CHECK ",loader.LevelName," passed=",ok)
    quit(0 if ok else 1)
