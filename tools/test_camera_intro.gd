# godot --headless --fixed-fps 60 --script res://tools/test_camera_intro.gd
# Run without --headless for a one-shot preview. Space/Enter skips the preview.
extends SceneTree

var camera: Camera3D
var vm: Node
var intro: Node
var start_position: Vector3
var elapsed := 0.0
var events := 0
var moved := false
var finished := false
var original_mode: int
var original_fov: float
var original_aspect: int
var voices := []
var at_end := Vector3.ZERO
var orbiting := false
var shutter: MeshInstance3D
var shutter_surface := -1
var aperture := []
var ready_to_test := false

func _initialize():
    start.call_deferred()

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    scene.get_node("LevelLoader").LevelName = "wIntro"
    camera = scene.get_node("Camera")
    original_mode = camera.process_mode
    original_fov = camera.fov
    original_aspect = camera.keep_aspect
    root.add_child(scene)
    if scene.has_node("LevelLoader/terrain") or scene.has_node("LevelLoader/floor"):
        push_error("wIntro should not load park terrain")
        quit(1)
        return
    vm = scene.get_node_or_null("LevelLoader/obstacles/Camera/Camera_rse")
    for child in scene.get_children():
        if child.get_script() and child.get_script().resource_path == "res://scripts/App/CameraIntro.cs":
            intro = child
    if not vm or not intro or camera.process_mode != Node.PROCESS_MODE_DISABLED:
        push_error("wIntro did not start CameraIntro with Camera_rse")
        quit(1)
        return
    var width_fov = rad_to_deg(2 * atan(4.0 / 3.0 * tan(deg_to_rad(original_fov / 2.0))))
    if camera.keep_aspect != Camera3D.KEEP_WIDTH or not is_equal_approx(camera.fov, width_fov):
        push_error("Incorrect intro field of view")
        quit(1)
        return
    var aspect = camera.get_viewport().get_visible_rect().size.aspect()
    print("wIntro horizontal=", camera.fov, " vertical=", rad_to_deg(2 * atan(tan(deg_to_rad(camera.fov / 2.0)) / aspect)))
    if "--loop" in OS.get_cmdline_user_args():
        intro.set_meta("keep_orbiting", true)
    for part in vm.get_parent().find_children("*", "MeshInstance3D", true, false):
        var names = str(part.get_meta("SurfaceNames", "")).split("|")
        if names.has("woodendoors"):
            shutter = part
            shutter_surface = names.find("woodendoors")
            break
    vm.ScriptEvent.connect(on_event)
    start_position = camera.position
    ready_to_test = true

func on_event(_kind, _node, _sound):
    events += 1

func _process(delta):
    if not ready_to_test:
        return false
    elapsed += delta
    # Measure the actual inner edge of Tube01 before, during and after opening.
    if shutter and aperture.size() < 3 and elapsed >= [16.0,17.4,18.7][aperture.size()]:
        var points = shutter.mesh.surface_get_arrays(shutter_surface)[Mesh.ARRAY_VERTEX]
        var radius := INF
        for pt in points:
            if absf(pt.y - 108.5) < 1:
                radius = minf(radius, Vector2(pt.x - 499.58, pt.z + 559.48).length())
        aperture.append(radius)
        print("Tube01 radius=", radius)
    moved = moved or camera.position.distance_to(start_position) > 1.0
    finished = finished or vm.GetVar("VAR_OBSTACLEFLAG", 0) != 0
    if is_instance_valid(intro):
        var voice = intro.get_meta("intro_voice", 0)
        if voice and not voices.has(voice):
            voices.append(voice)
        if elapsed < 27:
            at_end = camera.position
        elif elapsed > 30 and at_end.distance_to(camera.position) > 5:
            orbiting = true
    if not is_instance_valid(intro) or (elapsed > 55.0 and DisplayServer.get_name() == "headless"):
        var restored := camera.process_mode == original_mode and not is_instance_valid(intro)
        restored = restored and camera.keep_aspect == original_aspect and is_equal_approx(camera.fov, original_fov)
        var opened: bool = aperture.size() == 3 and aperture[0] < 8 and aperture[1] > 10 and aperture[1] < 30 and aperture[2] > 35 and aperture[2] < 41
        var passed := opened and restored and finished and moved and events == 135 and voices == [1018,1019,1020] and orbiting
        print("wIntro voices=", voices, " orbit=",orbiting, " passed=",passed)
        print("wIntro time=%.2f moved=%s events=%d flag=%s restored=%s" % [elapsed, moved, events, finished, restored])
        ready_to_test = false
        quit(0 if passed or (restored and DisplayServer.get_name() != "headless") else 1)
    return false
