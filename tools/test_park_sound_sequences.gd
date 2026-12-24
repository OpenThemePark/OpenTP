# Godot .NET --headless --audio-driver Dummy --max-fps 30 --script res://tools/test_park_sound_sequences.gd
# Use real time. Audio playback and the RSE must advance together.
extends SceneTree

var failures := 0

func check(ok: bool, message: String):
    if not ok: failures += 1
    print(("ok   " if ok else "FAIL "), message)

func _initialize():
    start.call_deferred()

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "water"
    root.add_child(scene)
    await process_frame
    var engine = loader.get_node("features/bus/ParkSounds")
    var seal = loader.get_node("features/sealout/ParkSounds")
    var start_ms := Time.get_ticks_msec()
    var cries := []
    var engine_samples := []
    var engine_ids := {}
    var last_cry := 0
    var ride_peak := 0
    var motor_loop := false
    var squeak_loop := false
    # Water spins.RSE uses two different sounds on slot 69.
    for i in 4:
        engine.call("ObjectCue", 8, 3, -1, 206, 69)
        engine.call("ObjectCue", 8, 3, -1, 207, 69)
    while Time.get_ticks_msec() - start_ms < 19000:
        await process_frame
        var now := Time.get_ticks_msec() - start_ms
        var layers := 0
        for p in engine.get_children():
            if not p is AudioStreamPlayer3D or not p.playing: continue
            match p.get_meta("rse_sound"):
                6:
                    engine_ids[p.get_instance_id()] = true
                    var sample = p.get_meta("rse_sample")
                    if engine_samples.is_empty() or engine_samples.back() != sample:
                        engine_samples.append(sample)
                206:
                    layers += 1
                    motor_loop = p.stream.loop_mode == AudioStreamWAV.LOOP_FORWARD
                207:
                    layers += 1
                    squeak_loop = p.stream.loop_mode != AudioStreamWAV.LOOP_DISABLED
        ride_peak = maxi(ride_peak, layers)
        for p in seal.get_children():
            if p is AudioStreamPlayer3D and p.playing and p.get_instance_id() != last_cry:
                last_cry = p.get_instance_id()
                cries.append(now)
        if 49 in engine_samples and cries.size() >= 5: break
    print("BUS ", engine_samples, " SEAL ms ", cries)
    check(engine_ids.size() == 1 and engine_samples.size() >= 4, "one continuous bus player with changing samples")
    check(50 in engine_samples and engine_samples.find(49) > engine_samples.find(50), "braking before idle")
    check(cries.size() >= 5 and cries[4]-cries[3] > 2000, "pause after fourth seal call")
    for i in range(1, mini(4, cries.size())):
        check(cries[i]-cries[i-1] >= 800, "scripted seal spacing")
    check(ride_peak == 2 and motor_loop and not squeak_loop, "distinct ride layers, no duplicate or looping one-shot")
    engine.call("ObjectCue", 10, 0, 0, 0, 69)
    for i in 4: await process_frame
    check(engine.get_children().all(func(p): return p.get_meta("rse_sound") == 6), "kill only affects its own slot")
    scene.queue_free()
    for i in 6: await process_frame
    quit(failures)
