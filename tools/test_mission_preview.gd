# Godot .NET --headless --fixed-fps 30 --script res://tools/test_mission_preview.gd -- science
extends SceneTree

const PROBES = {
    "science": [[0,67,25],[1,25,9],[8,64,71],[9,22,80]],
    "water": [[3,30,17],[11,68,20],[12,65,67],[13,25,79]],
    "arabian": [[5,62,16],[6,24,15],[15,29,75],[16,66,80]]
}

const OBSTACLES = {
    0:"gatesobstacle", 1:"lake", 8:"falltree", 9:"Bridge",
    3:"swamp", 11:"Bridge", 12:"tunnel", 13:"Building",
    5:"Rock", 6:"Bridge", 15:"cliff", 16:"Tunnel"
}

# The light of the first tile of a floor batch.
func shade(loader, part: MeshInstance3D) -> float:
    var point: Vector3 = part.global_transform * part.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX][4]
    return loader.ParkShadeAt(Vector2i(floori(-point.z / 10.0), floori(point.x / 10.0)) + loader.ParkShadeOrigin)

func _initialize():
    start.call_deferred()

func start():
    var scene = load("res://scenes/main.tscn").instantiate()
    var loader = scene.get_node("LevelLoader")
    var level = OS.get_cmdline_user_args()[0]
    loader.LevelName = level
    root.add_child(scene)
    await process_frame
    await process_frame
    var picker = scene.find_child("MissionPreview",true,false)
    var id = "features/rock_sm" if level=="science" else "features/srock"
    var ok = true
    for m in [17,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,0]:
        picker.item_selected.emit(m)
        ok = ok and picker.selected==m and loader.PreviewMission==m
        var seen = {}
        for part in loader.get_node("floor/tiles").find_children("*","MeshInstance3D",true,false):
            # At full expansion every authored floor tile, including the
            # strips between the SAM contour and fence, must be illuminated.
            if m==17 and shade(loader,part)<0.99:
                push_error("Still dark at full expansion: "+str(part.name))
                ok=false
            if not "_m" in part.name: continue
            var number=int(part.name.get_slice("_m",1))
            var light=shade(loader,part)
            if absf(light-(1.0 if number<m else 0.53))>0.01: ok=false
            seen[number]=true
        if seen.size()!=4: ok=false
    # Valid build cells outside the old polygon on the north and east strips.
    for pos in [Vector2i(5,94),Vector2i(86,1),Vector2i(86,94)]:
        picker.item_selected.emit(0)
        if loader.PlaceCatalogObjectAtTileById(id,pos.x,pos.y)!=null: ok=false
        picker.item_selected.emit(17)
        if loader.PlaceCatalogObjectAtTileById(id,pos.x,pos.y)==null: ok=false
    for probe in PROBES[level]:
        var m=probe[0]
        picker.item_selected.emit(m)
        var blocked=loader.PlaceCatalogObjectAtTileById(id,probe[1],probe[2])==null
        loader.TriggerObstacleAnimation(loader.get_node("obstacles/"+OBSTACLES[m]))
        for frame in 4: await process_frame
        ok = ok and picker.selected==m
        var escape=InputEventKey.new()
        escape.keycode=KEY_ESCAPE
        escape.pressed=true
        root.push_input(escape)
        escape.pressed=false
        root.push_input(escape)
        for frame in 4: await process_frame
        ok = ok and picker.selected==m+1
        var placed=loader.PlaceCatalogObjectAtTileById(id,probe[1],probe[2])!=null
        print("PROBE ",level," ",m," blocked=",blocked," placed=",placed)
        ok = ok and blocked and placed
    print("PERIMETER ",level," passed=",ok)
    quit(0 if ok else 1)
