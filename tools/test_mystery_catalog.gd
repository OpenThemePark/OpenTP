# Godot .NET --headless --fixed-fps 30 --script res://tools/test_mystery_catalog.gd
extends SceneTree
var failures=0
func _initialize(): start.call_deferred()
func check(ok,label):
    print("CHECK ",label," ",ok)
    if not ok: failures+=1
func frames(n):
    for i in n: await process_frame
func rides(dialog):
    return dialog.find_children("*","Tree",true,false).filter(func(n):return n.is_visible_in_tree())[0]
func rows(tree):
    return tree.get_root().get_children().map(func(i):return i.get_text(0)+" "+i.get_text(1))
func start():
    var scene=load("res://scenes/main.tscn").instantiate()
    var l=scene.get_node("LevelLoader")
    l.LevelName="jungle"
    root.add_child(scene)
    await frames(6)
    var d=scene.find_children("*","Control",true,false).filter(func(n):return n.get_script() and n.get_script().resource_path.ends_with("IncAttractDialog.cs"))[0]
    var add=scene.find_child("AddGoldenTicket",true,false)
    var buy=d.find_child("RevealRide",true,false)
    d.Open("rides")
    await frames(4)
    var tree=rides(d)
    check(rows(tree).size()==6,"four available rides and two boxes")
    tree.set_selected(tree.get_root().get_children().filter(func(row):return row.get_text(1) == "1 ticket")[0],0)
    await frames(22)
    print("BUTTON ",buy.text, " ",buy.visible)
    check(buy.visible and buy.disabled,"zero balance")
    check(d.find_child("mystery_MD2",true,false)!=null,"mystery box mesh")
    check(d.find_child("PreviewGround",true,false)==null,"no ground under the mystery box")
    add.pressed.emit()
    await frames(3)
    check(buy.visible and not buy.disabled,"credit")
    buy.pressed.emit()
    await frames(20)
    print("AFTER ",rows(rides(d))," selected ",rides(d).get_selected().get_text(0)," ",buy.visible)
    check(not buy.visible,"revealed")
    check(d.find_child("PreviewGround",true,false)!=null,"ground restored after reveal")
    d.CloseDialog()
    d.Open("rides")
    await frames(3)
    var after=rides(d)
    after.set_selected(after.get_root().get_children().filter(func(row):return "ticket" in row.get_text(1))[0],0)
    await frames(2)
    check(buy.visible and buy.disabled and "(0 " in buy.text,"spent once and next box locked")
    d.CloseDialog()
    var debug=scene.find_child("DebugPanel",true,false)
    debug.visible=true
    var m=InputEventMouseMotion.new()
    m.position=Vector2(350,400)
    m.global_position=m.position
    root.push_input(m,true)
    await frames(25)
    var camera=root.get_camera_3d()
    var before=camera.global_transform
    var ev=InputEventMouseButton.new()
    ev.button_index=MOUSE_BUTTON_WHEEL_UP
    ev.position=m.position
    ev.pressed=true
    root.push_input(ev,true)
    await frames(8)
    check(not before.is_equal_approx(camera.global_transform),"camera zoom outside debug panel")
    quit(failures)
