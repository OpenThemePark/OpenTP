extends SceneTree
func _initialize(): run.call_deferred()
func run():
 var scene=load("res://scenes/main.tscn").instantiate()
 var loader=scene.get_node("LevelLoader")
 loader.LevelName="science"
 root.add_child(scene)
 var nodes={"Gates":loader.get_node("features/Gates")}
 for item in ["bellows","bungee"]:
  var obj
  for i in range(16384):
   obj=loader.PlaceCatalogObjectAtTileById("rides/"+item,i%128,i/128)
   if obj: break
  print("PLACED ",item," ",obj)
  if obj: nodes[item]=obj
 for i in 12: await process_frame
 await RenderingServer.frame_post_draw
 var verified = 0
 for key in nodes:
  for mesh in nodes[key].find_children("*","MeshInstance3D",true,false):
   if not mesh.has_meta("SurfaceNames"): continue
   var names=str(mesh.get_meta("SurfaceNames")).split("|")
   if names.find("sign1")<0 or names.find("sign2")<0: continue
   var left=mesh.get_active_material(names.find("sign1")).get_shader_parameter("Color").get_image()
   var right=mesh.get_active_material(names.find("sign2")).get_shader_parameter("Color").get_image()
   if not left.has_mipmaps() or not right.has_mipmaps(): continue
   left.clear_mipmaps()
   right.clear_mipmaps()
   var img=Image.create_empty(left.get_width()*2,left.get_height(),false,left.get_format())
   img.blit_rect(left,Rect2i(Vector2i.ZERO,left.get_size()),Vector2i.ZERO)
   img.blit_rect(right,Rect2i(Vector2i.ZERO,right.get_size()),Vector2i(left.get_width(),0))
   if img.get_width() < 2048 or img.get_used_rect().size.x < 32: continue
   verified += 1
   if OS.get_cmdline_user_args().has("--capture"): img.save_png("user://"+key+".png")
   print("SAVED ",key," ",img.get_used_rect())
   break
 quit(0 if verified == 3 else 1)
