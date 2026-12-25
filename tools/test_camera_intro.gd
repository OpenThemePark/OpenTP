# godot --headless --fixed-fps 60 --script res://tools/test_camera_intro.gd
# Waits for the continue arrow, checks that nothing opens by itself, then presses it.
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
var saw_portrait := false
var at_end := Vector3.ZERO
var still := true
var clicked_at := -1.0
var had_arrow := false
var shutter: MeshInstance3D
var shutter_surface := -1
var aperture := []
var previous_radius := 0.0
var opening := false
var regressions := 0
var ready_to_test := false
var table_pose := {}
var table_samples := 0
var table_ok := true

# Compare the actual tabletop surfaces across the loop boundary and after speech.
func check_table() -> void:
    var names = str(shutter.get_meta("SurfaceNames")).split("|")
    for surface in ["lake", "g-face", "rdeer", "plnprop", "woodendoors"]:
        var index = names.find(surface)
        if index < 0:
            table_ok = false
            continue
        var arrays = shutter.mesh.surface_get_arrays(index)
        var points = arrays[Mesh.ARRAY_VERTEX]
        if surface == "lake":
            var scroll = shutter.get_active_material(index).get_shader_parameter("Scroll")
            table_ok = table_ok and (scroll == null or scroll == Vector2.ZERO)
        if table_pose.has(surface):
            var previous = table_pose[surface]
            var distance := 0.0
            for i in points.size():
                distance = maxf(distance, points[i].distance_to(previous[i]))
            if surface in ["lake", "woodendoors"]:
                table_ok = table_ok and distance < 0.002
            else:
                table_ok = table_ok and distance > 0.002
        table_pose[surface] = points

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
    if shutter and aperture.size() < 3 and elapsed >= 16.0:
        var points = shutter.mesh.surface_get_arrays(shutter_surface)[Mesh.ARRAY_VERTEX]
        var radius := INF
        for pt in points:
            if absf(pt.y - 108.5) < 1:
                radius = minf(radius, Vector2(pt.x - 499.58, pt.z + 559.48).length())
        # A second pose writer used to pull the shutter backwards between ticks.
        # The blades first tighten slightly. Check reversals once they move outward.
        if previous_radius > 0 and radius > previous_radius + 0.02:
            opening = true
        if opening and radius < previous_radius - 0.02:
            regressions += 1
        previous_radius = radius
        if elapsed >= [16.0,17.4,18.7][aperture.size()]:
            aperture.append(radius)
            print("Tube01 radius=", radius)
    if shutter and table_samples < 4 and elapsed >= [34.4, 34.9, 42.8, 43.3][table_samples]:
        check_table()
        table_samples += 1
    moved = moved or camera.position.distance_to(start_position) > 1.0
    finished = finished or vm.GetVar("VAR_OBSTACLEFLAG", 0) != 0
    if is_instance_valid(intro):
        var portrait = intro.get_node_or_null("Maybury")
        if portrait and portrait.visible and portrait.find_children("*", "MeshInstance3D", true, false).size() >= 3:
            saw_portrait = true
        var voice = intro.get_meta("intro_voice", 0)
        if voice and not voices.has(voice):
            voices.append(voice)
        if elapsed < 30:
            at_end = camera.position
        elif at_end.distance_to(camera.position) > 0.01:
            still = false
        var arrow = intro.find_child("ContinueIntro", true, false)
        if arrow and arrow.visible and clicked_at < 0:
            var dialog_early = root.find_child("PersonnelFile", true, false)
            had_arrow = dialog_early == null or not dialog_early.visible
            clicked_at = elapsed
        # Leave the arrow on screen a moment: nothing may open by itself.
        elif clicked_at >= 0 and elapsed > clicked_at + 8 and arrow.visible:
            var waiting = root.find_child("PersonnelFile", true, false)
            had_arrow = had_arrow and (waiting == null or not waiting.visible)
            arrow.emit_signal("Pressed")
    if not is_instance_valid(intro) or intro.has_meta("intro_finished"):
        var held := is_instance_valid(intro) and camera.process_mode == Node.PROCESS_MODE_DISABLED
        var opened: bool = aperture.size() == 3 and aperture[0] < 8 and aperture[1] > 10 and aperture[1] < 30 and aperture[2] > 35 and aperture[2] < 41
        print("Tube01 backwards frames=", regressions)
        print("Tabletop samples=", table_samples, " passed=", table_ok)
        var dialog = root.find_child("PersonnelFile", true, false)
        var files_open: bool = dialog != null and dialog.visible and dialog.has_node("PersonnelFileCanvas/Profile3")
        print("wIntro portrait=", saw_portrait, " files=", files_open)
        var passed := saw_portrait and files_open and table_samples == 4 and table_ok and opened and regressions == 0 and held and finished and moved and events == 135 and voices == [1018,1019,1020] and still and had_arrow
        print("wIntro voices=", voices, " still=",still, " arrow=", had_arrow, " passed=",passed)
        print("wIntro time=%.2f moved=%s events=%d flag=%s held=%s" % [elapsed, moved, events, finished, held])
        ready_to_test = false
        quit(0 if passed or (held and DisplayServer.get_name() != "headless") else 1)
    return false
