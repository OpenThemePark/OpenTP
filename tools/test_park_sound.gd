# Godot .NET --headless --fixed-fps 30 --script res://tools/test_park_sound.gd -- science
extends SceneTree

func _initialize():
    start.call_deferred()

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var args = OS.get_cmdline_user_args()
    loader.LevelName = args[0] if not args.is_empty() else "science"
    root.add_child(scene)
    await process_frame
    await process_frame
    var gate=loader.get_node("features/Gates")
    var vm=gate.get_node("Gates_rse")
    var cam=Camera3D.new()
    root.add_child(cam)
    cam.make_current()
    cam.global_position=gate.global_position+Vector3(-50,20,45)
    AudioServer.add_bus()
    var bus=AudioServer.bus_count-1
    AudioServer.set_bus_name(bus,"GateTest")
    var capture=AudioEffectCapture.new()
    capture.buffer_length=1.0
    AudioServer.add_bus_effect(bus,capture)
    var f
    for i in range(128*128 if loader.LevelName=="science" else 0):
        f=loader.PlaceCatalogObjectAtTileById("features/fount",i%128,i/128)
        if f: break
    var seen={}
    var errors=0
    var energy=[Vector2.ZERO,Vector2.ZERO,Vector2.ZERO]
    var phase=-1
    var mixed_frames=0
    var mix_rate=AudioServer.get_mix_rate()
    var probe
    for frame in range(400):
        await process_frame
        if frame==10: vm.SetVar(0,1)
        if frame==180: vm.SetVar(0,0)
        for obj in ([gate,f] if f else [gate]):
            for p in obj.find_children("*","AudioStreamPlayer3D",true,false):
                var id=p.get_meta("rse_sound",-1)
                if not seen.has(id) and p.playing:
                    seen[id]=true
                    print("SOUND ",id," ",p.global_position," ",p.stream.get_class()," ",p.volume_db)
                    if p.global_position.distance_to(obj.global_position)>0.01: errors+=1
                    if p.stream is AudioStreamWAV:
                        if p.stream.stereo or p.stream.data.size()==0: errors+=1
                    elif p.stream is AudioStreamGenerator:
                        if not p.has_stream_playback() or p.get_meta("rse_sample",0)<=0: errors+=1
                    else: errors+=1
                    if id==126:
                        probe=p
                        probe.bus="GateTest"
                        capture.clear_buffer()
                        phase=0
        if phase>=0 and phase<3:
            # Dummy mixes in large blocks. Discard the first 120 ms of audio,
            # even if a slow render frame receives the whole block at once.
            for v in capture.get_buffer(capture.get_frames_available()):
                mixed_frames+=1
                if mixed_frames>mix_rate*0.12: energy[phase]+=v.abs()
            if mixed_frames>mix_rate*0.36:
                phase+=1
                mixed_frames=0
                cam.global_position=gate.global_position+Vector3(50 if phase==1 else 600,20,45)
    print("PAN ",energy)
    if phase!=3 or energy[0].y<=energy[0].x or energy[1].x<=energy[1].y or energy[2].length()>0.01: errors+=1
    for id in ([224,126,127,76,158] if loader.LevelName=="science" else [126,127]):
        if not seen.has(id): errors+=1
    print("PARK_AUDIO ",seen," errors=",errors)
    scene.queue_free()
    cam.queue_free()
    await process_frame
    await process_frame
    AudioServer.remove_bus(bus)
    quit(0 if errors==0 else 1)
