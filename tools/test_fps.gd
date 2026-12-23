extends SceneTree
# Usage: -- [park] [seconds]. Without a park, measures the normal start (lobby intro).
# Needs rendering: run it on a virtual display, for example gamescope --backend headless.
var scene

func _initialize():
    scene = load("res://scenes/main.tscn").instantiate()
    run.call_deferred()

func run():
    var args := OS.get_cmdline_user_args()
    var park: String = args[0] if args.size() and args[0] != "intro" else ""
    var seconds := int(args[1]) if args.size() > 1 else 20
    if park: scene.get_node("LevelLoader").LevelName = park
    root.add_child(scene)
    var viewport := root.get_viewport_rid()
    RenderingServer.viewport_set_measure_render_time(viewport, true)
    var frames := 0
    var worst := 0.0
    var cpu := 0.0
    var gpu := 0.0
    var process := 0.0
    var last := Time.get_ticks_usec()
    var mark := last
    var start := last
    while Time.get_ticks_usec() - start < seconds * 1000000:
        await process_frame
        var now := Time.get_ticks_usec()
        worst = max(worst, (now - last) / 1000.0)
        if now - last > 50000 and now - start > 8000000:
            print("HITCH t=%.1fs %.0fms" % [(now - start) / 1e6, (now - last) / 1000.0])
        last = now
        frames += 1
        cpu += RenderingServer.viewport_get_measured_render_time_cpu(viewport)
        gpu += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
        process += Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0
        if now - mark >= 2000000:
            print("FPS %.0f worst=%.0fms process=%.1fms render_cpu=%.1fms gpu=%.1fms draws=%d objects=%d prims=%d nodes=%d" % [
                frames * 1e6 / (now - mark), worst, process / frames, cpu / frames, gpu / frames,
                Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
                Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME),
                Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME),
                Performance.get_monitor(Performance.OBJECT_NODE_COUNT)])
            mark = now
            frames = 0
            worst = 0.0
            cpu = 0.0
            gpu = 0.0
            process = 0.0
    quit()
