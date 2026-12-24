# Godot .NET --headless --audio-driver Dummy --max-fps 30 --script res://tools/test_ride_mix.gd
# Measure only placed rides. All buses and script overrides are confined to this test.
extends SceneTree

var rides := []
var sources := {}
var captures := {}
var failures := 0
var first_bus: int
var camera: Camera3D

func _initialize():
    start.call_deferred()

func bus(label: String, send: String, capture: bool) -> int:
    AudioServer.add_bus()
    var i := AudioServer.bus_count - 1
    AudioServer.set_bus_name(i,label)
    AudioServer.set_bus_send(i,send)
    if capture:
        var effect := AudioEffectCapture.new()
        effect.buffer_length = 2.0
        AudioServer.add_bus_effect(i,effect)
        captures[label] = effect
    return i

func route(p: Node):
    if not p is AudioStreamPlayer3D or not p.has_meta("rse_sound"): return
    var ride = p.get_parent().get_parent()
    if not rides.has(ride):
        p.bus = "Master"
        return
    check(p.bus == &"ParkSpatialEffects","ride routed through spatial limiter")
    var label = "voice_" + str(p.get_instance_id())
    var i := bus(label,ride.name,false)
    p.bus = label
    sources[i] = p

func check(ok: bool, message: String):
    if not ok:
        print("FAIL ",message)
        failures += 1

func measure(label: String, seconds: float):
    await create_timer(0.45).timeout
    var stats := {}
    for key in captures:
        captures[key].clear_buffer()
        stats[key] = [0,0.0,0.0,0,captures[key].get_discarded_frames()]
    var active := 0
    var audible := 0
    var duplicate := 0
    var ids := {}
    var until := Time.get_ticks_msec()+int(seconds*1000)
    while Time.get_ticks_msec()<until:
        await process_frame
        var live := 0
        var heard := 0
        var seen := {}
        for i in sources:
            var p = sources[i]
            if not is_instance_valid(p) or not p.playing: continue
            live += 1
            var id = p.get_meta("rse_sound")
            ids[id] = true
            var k = [p.get_parent().get_instance_id(),p.get_meta("rse_bank"),p.get_meta("rse_node"),id]
            seen[k] = seen.get(k,0)+1
            duplicate = maxi(duplicate,seen[k])
            if maxf(AudioServer.get_bus_peak_volume_left_db(i,0),AudioServer.get_bus_peak_volume_right_db(i,0)) > -60:
                heard += 1
        active = maxi(active,live)
        audible = maxi(audible,heard)
        for key in captures:
            var fx = captures[key]
            var frames = fx.get_buffer(fx.get_frames_available())
            var s = stats[key]
            s[0] += frames.size()
            for v in frames:
                var peak := maxf(absf(v.x),absf(v.y))
                s[1] = maxf(s[1],peak)
                s[2] += v.length_squared()
                if peak >= 1.0: s[3] += 1
    print("MIX ",label," live=",active," above_-60dB=",audible," identical=",duplicate," IDs=",ids.keys())
    for key in stats:
        var s = stats[key]
        check(s[0]>0 and captures[key].get_discarded_frames()==s[4],"capture "+key)
        if key=="RideMix" or s[1]>0:
            print("LEVEL %s %s peak=%.2f dBFS rms=%.2f dBFS overload=%d/%d" % [label,key,linear_to_db(s[1]),linear_to_db(sqrt(s[2]/maxi(1,2*s[0]))),s[3],s[0]])
    if label=="near":
        check(audible>0 and duplicate<=1 and stats.RideMix[3]==0,"near ride playback")
        check(ids.size()>=5,"multiple rides running")
        check(absf(linear_to_db(stats.RideMix[1]/stats.Output[1]))<0.1,"normal peaks unchanged")
    if label=="far": check(active>0 and stats.RideMix[1]==0 and stats.Output[1]==0,"distance attenuation")
    if label=="dense":
        check(active==30 and audible>=20,"30 staggered voices in range")
        check(stats.Output[3]==0 and stats.Output[1]>0,"dense mix has headroom")
    if label=="stress":
        check(active==30 and stats.RideMix[3]>0,"synchronous overload exercised")
        check(stats.Output[3]==0 and stats.Output[1]>0 and linear_to_db(stats.Output[1])<=-2.95,"limited spatial output")
    if label=="repeat": check(duplicate==1,"repeated requests on a single handle")
    return stats

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    loader.LevelName = "water"
    root.add_child(scene)
    for i in 5: await process_frame
    first_bus = AudioServer.bus_count
    var spatial := AudioServer.get_bus_index("ParkSpatialEffects")
    if spatial<0:
        push_error("No spatial effects bus")
        quit(1)
        return
    for p in loader.find_children("*","AudioStreamPlayer3D",true,false):
        p.bus = "Master"
    var output := AudioEffectCapture.new()
    output.buffer_length = 2.0
    AudioServer.add_bus_effect(spatial,output)
    captures.Output = output
    bus("RideMix","ParkSpatialEffects",true)
    node_added.connect(route)
    for id in ["spins","octopus","jacks","bounce"]:
        var ride = null
        for row in range(35,80,3):
            for col in range(35,80,3):
                ride = loader.PlaceCatalogObjectAtTileById("rides/"+id,row,col)
                if ride: break
            if ride: break
        if not ride:
            push_error("Could not place "+id)
            quit(1)
            return
        rides.append(ride)
        bus(ride.name,"RideMix",true)
        loader.SetRideStatus(ride,0)
    camera = Camera3D.new()
    root.add_child(camera)
    camera.make_current()
    camera.global_position = rides[1].global_position + Vector3(0,30,30)
    for ride in rides:
        var vm = ride.find_child("*_rse",true,false)
        vm.SetVar(12,1) # VAR_FPBYPASS in all four Water scripts
    await create_timer(6).timeout
    await measure("near",8)
    camera.global_position += Vector3(700,0,0)
    await measure("far",1.5)
    for ride in rides:
        ride.find_child("*_rse",true,false).set_process(false)
        ride.get_node("ParkSounds").call("StopAll")
    camera.global_position = rides[0].global_position + Vector3(0,20,20)
    var emitter = rides[0].get_node("ParkSounds")
    for n in 30: emitter.call("ObjectCue",8,3,-1,206,69)
    await measure("repeat",2)
    emitter.call("StopAll")
    await process_frame
    # Ten instances of each ride's sustained effect, staggered across three
    # positions. This models concurrent voices, not thirty placed rides.
    camera.global_position = rides[1].global_position + Vector3(0,30,30)
    for n in 30:
        var index := n%3
        rides[index].get_node("ParkSounds").call("ObjectCue",8,3,-1,[206,202,204][index],1000+n)
        await process_frame
    await measure("dense",3)
    for ride in rides: ride.get_node("ParkSounds").call("StopAll")
    await process_frame
    camera.global_position = rides[0].global_position + Vector3(0,20,20)
    # Deliberately extreme reference, not a normal script scenario.
    for n in 30: emitter.call("ObjectCue",8,3,-1,206,1000+n)
    await measure("stress",2)
    node_added.disconnect(route)
    scene.queue_free()
    camera.queue_free()
    for i in 6: await process_frame
    AudioServer.remove_bus_effect(spatial,AudioServer.get_bus_effect_count(spatial)-1)
    while AudioServer.bus_count>first_bus: AudioServer.remove_bus(AudioServer.bus_count-1)
    print("RIDE_MIX failures=",failures)
    quit(failures)
