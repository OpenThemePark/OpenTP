# Godot .NET --headless --script res://tools/test_park_floor.gd -- science
# Count and sum of 1-based row-major indices independently read from base.MD2
# at [file+0x6c]+0x2c. Last value is the covered subset before activation.
extends SceneTree

const EXPECTED = {
    "science": [6698,29692447,293],
    "arabian": [6755,28883618,221],
    "water": [6677,28844446,366],
}

func _initialize():
    start.call_deferred()

func start():
    var level=OS.get_cmdline_user_args()[0]
    var scene=load("res://scenes/main.tscn").instantiate()
    var loader=scene.get_node("LevelLoader")
    loader.LevelName=level
    root.add_child(scene)
    await process_frame
    await process_frame
    var cells={}
    var total=0
    var covered=0
    var errors=0
    for part in loader.get_node("floor/tiles").find_children("*","MeshInstance3D",true,false):
        var vs=part.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
        for j in range(4,vs.size(),5):
            var p=part.global_transform*vs[j]
            var x=floori(p.x/10)
            var y=floori(-p.z/10)
            var index=1+y*96+x
            if x<0 or x>=96 or y<0 or y>=85 or cells.has(index): errors+=1
            cells[index]=part.is_visible_in_tree()
            total+=index
            if not cells[index]: covered+=1
    for index in [1,96,8065,8160]:
        if not cells.get(index,false): errors+=1
    var observed=[cells.size(),total,covered]
    print("FLOOR ",level," ",observed," errors=",errors)
    quit(0 if errors==0 and observed==EXPECTED[level] else 1)
