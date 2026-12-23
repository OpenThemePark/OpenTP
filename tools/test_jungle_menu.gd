# Godot .NET --headless --fixed-fps 30 --script res://tools/test_jungle_menu.gd
extends SceneTree
var failures=0
func _initialize(): start.call_deferred()
func check(ok,label):
    print("CHECK ",label," ",ok)
    if not ok: failures+=1
func point(pos):
    var m=InputEventMouseMotion.new()
    m.position=pos
    m.global_position=pos
    m.relative=Vector2(70,50)
    root.push_input(m,true)
func wheel():
    var w=InputEventMouseButton.new()
    w.button_index=MOUSE_BUTTON_WHEEL_UP
    w.position=root.get_mouse_position()
    w.pressed=true
    root.push_input(w,true)
func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var l=scene.get_node("LevelLoader")
    l.LevelName="jungle"
    root.add_child(scene)
    var centre=root.get_visible_rect().size/2
    point(centre)
    for i in 45: await process_frame
    var c=root.get_camera_3d()
    var f=l.get_node("features")
    print("CHECK fixed ",f.get_children().map(func(n):return n.name))
    check(not f.has_node("groundc") and not f.has_node("ground") and not f.has_node("fountain") and f.has_node("gates"),"fixed only")
    var dialog=scene.find_children("*","Control",true,false).filter(func(n):return n.get_script() and n.get_script().resource_path.ends_with("IncAttractDialog.cs"))[0]
    dialog.Open("rides")
    for i in 4: await process_frame
    var before=c.global_transform
    point(Vector2(1,1))
    wheel()
    for i in 24: await process_frame
    check(before.is_equal_approx(c.global_transform),"menu blocks edge and wheel")
    dialog.CloseDialog()
    point(centre)
    for i in 25: await process_frame
    print("CHECK hover ",root.gui_get_hovered_control())
    var closed=c.global_transform
    wheel()
    for i in 10: await process_frame
    check(not closed.is_equal_approx(c.global_transform),"wheel resumes")
    var no_origin=true
    for a in l.find_children("*","AudioStreamPlayer3D",true,false):
        if a.playing and a.global_position.length()<1: no_origin=false
    check(no_origin,"no audio playing at zero")
    var placed
    for i in range(128*128):
        placed=l.PlaceCatalogObjectAtTileById("features/fountain",i%128,i/128)
        if placed: break
    check(placed!=null,"place fountain")
    quit(failures)
