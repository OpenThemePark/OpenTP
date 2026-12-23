# Run with Godot .NET and the original park data mounted by main.tscn.
extends SceneTree

func _initialize():
    run.call_deferred()

func run():
    if DisplayServer.get_name() == "headless":
        push_error("Use a rendering device. The dummy backend cannot read MultiMesh instance buffers.")
        quit(2)
        return
    var scene = load("res://scenes/main.tscn").instantiate()
    scene.get_node("LevelLoader").LevelName = "arabian"
    root.add_child(scene)
    for i in 8: await process_frame
    await RenderingServer.frame_post_draw
    var traces = JSON.parse_string(FileAccess.get_file_as_string(get_script().resource_path.get_base_dir()+"/rea/particle-render-cliff.json"))
    var total = 0
    var errors = 0
    for id in traces:
        var effect = load("res://scripts/Runtime/Rendering/ParticleSprite.cs").new()
        root.add_child(effect)
        effect.PreviewDirectional(int(id))
        effect.set_process(false)
        var mesh = effect.get_child(0).multimesh
        var atlas = mesh.mesh.material.get_shader_parameter("sprites")
        var data = FileAccess.get_file_as_bytes("res://extracted/Data/esprites/Generic/Particles/Spr_pa.tpc")
        var pos = 1032
        var sizes = []
        var cell = 3
        for index in data.decode_u32(4):
            var size = Vector2i(data.decode_u16(pos+4),data.decode_u16(pos+6))
            sizes.append(size)
            cell = maxi(cell,maxi(size.x,size.y)+2)
            pos += 20+data.decode_u32(pos)
        var side = atlas.get_width()
        for row in traces[id]:
            effect.call("_process",0.033)
            var rank = mesh.visible_instance_count-1
            if rank < 0:
                push_error("Empty packet list for "+id)
                quit(1)
                return
            var transform = mesh.get_instance_transform(rank)
            var c = mesh.get_instance_color(rank)
            var uv = mesh.get_instance_custom_data(rank)
            var frame = int(uv.r*side/cell)+int(uv.g*side/cell)*int(side/cell)
            var argb = "%02X%02X%02X%02X"%[c.a8,c.r8,c.g8,c.b8]
            var angle = roundi(atan2(transform.basis.x.y,transform.basis.x.x)*65536/TAU)&65535
            var xyz = (transform.origin*Vector3(1024,1024,-1024)).round()
            var size = roundi(transform.basis.y.length()*1024)
            var width = transform.basis.x.length()*1024
            var actual = [argb,frame,size,angle,rank+1,int(xyz.x),int(xyz.y),int(xyz.z)]
            var expected = [row[3],int(row[5]),int(row[6]),int(row[8]),int(row[9]),int(row[10]),int(row[11]),int(row[12])]
            var additive = "blend_add" in mesh.mesh.material.shader.code
            if actual != expected or additive != (row[7]=="0x6004") or absf(width-size*float(sizes[frame].x)/sizes[frame].y) > 0.01:
                if errors < 4: print("MISMATCH ",id," ",row[0]," ",actual," vs ",expected)
                errors += 1
            total += 1
        effect.free()
        print("PACKETS ",id," total=",total," mismatches=",errors)
    await RenderingServer.frame_post_draw
    quit(0 if total==229 and errors==0 else 1)
