extends SceneTree
func _initialize(): run.call_deferred()
func run():
 var scene=load("res://scenes/main.tscn").instantiate()
 var loader=scene.get_node("LevelLoader")
 loader.LevelName="science"
 root.add_child(scene)
 for i in 12: await process_frame
 var panel=root.find_child("DebugPanel",true,false)
 panel.show()
 var tab=panel.find_child("Advisor",true,false)
 tab.get_parent().current_tab=tab.get_index()
 for i in 10: await process_frame
 if tab.item_count!=1132:quit(11);return
 for id in [107,101,637,7,127,204,2]:
  var row=id-1
  if tab.get_item_text(row)!="SP_%04d"%id:quit(12);return
  tab.item_clicked.emit(row,Vector2.ZERO,MOUSE_BUTTON_LEFT)
  var status=tab.get_item_tooltip(row)
  print("REPORT ",status)
  if not status.ends_with(" s"):quit(1);return
  panel.hide()
  var d=loader.get_node("AdvisorDialogue")
  var overlay=d.get_child(1)
  if not overlay.get_global_rect().end.is_equal_approx(root.get_visible_rect().end):
   push_error("Advisor viewport inset from bottom-right corner")
   quit(7);return
  var mesh=d.find_child("advisor_MD2",true,false)
  var voice=d.get_node("Voice")
  var names=Array(mesh.get_meta("SurfaceNames").split("|"))
  if voice.playing:quit(10);return
  var shapes={}
  var captured=false
  var silence_samples=0
  var start=Time.get_ticks_msec()
  while d.visible and Time.get_ticks_msec()-start<20000:
   await process_frame
   var t=voice.get_playback_position()
   var mouth=[]
   var hidden=mesh.get_surface_override_material(names.find("Gold_Ticket#-1"))
   # The MD2 tracks swap eye and lid geometry. Costume masks must leave both available.
   for side in ["left","right"]:
    var eye=names.find("Eye2_"+side)
    var lid=names.find("Eye2_lid_"+side)
    if eye<0 or lid<0 or mesh.get_surface_override_material(lid)==hidden:
     push_error("Missing or masked eyelid: "+side)
     quit(8);return
    if (mesh.mesh.surface_get_array_index_len(eye)>3)==(mesh.mesh.surface_get_array_index_len(lid)>3):
     push_error("Eye and lid should alternate: "+side)
     quit(9);return
   for j in range(2,7):
    if mesh.get_surface_override_material(j)!=hidden:mouth.append(j)
   if mouth.size()!=1:quit(2);return
   if voice.playing:shapes[mouth[0]]=true
   # SP_0002 has a silent span at 1046..1591 ms relative to voice start.
   if id==2 and t>1.16 and t<1.45:
    silence_samples+=1
    if mouth[0]!=2:quit(5);return
   if t>1.5 and not captured:
    captured=true
    await RenderingServer.frame_post_draw
    d.get_child(1).get_child(0).get_texture().get_image().save_png("user://advisor%d.png"%id)
    var expected={107:10,101:6,637:24,7:13,127:5,204:5,2:9}
    for key in [5,6,7,8,9,10,11,12,13,14,24]:
     for j in names.size():
      if not names[j].ends_with("#%d"%key):continue
      var enabled=mesh.get_surface_override_material(j)!=hidden
      if enabled!=(key==expected[id] or (id==7 and key==14)):quit(6);return
    if id==107:root.get_texture().get_image().save_png("user://advisor-full.png")
    if id!=2:break
  print("REPORT ",id," shapes ",shapes.keys()," visible ",d.visible)
  if not captured or shapes.size()<2 or (id==2 and (d.visible or silence_samples==0)):quit(3);return
  if id==101:
   loader.StopAdvisor()
   if d.visible or voice.playing:quit(4);return
 print("TEST PASS")
 quit()
