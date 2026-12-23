# Run with Godot .NET and a graphics device. The dummy renderer has no viewport pixels.
extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	for i in 8: await process_frame
	await RenderingServer.frame_post_draw
	var mesh = loader.get_node("features/Gates/Gates_MD2")
	var names = str(mesh.get_meta("SurfaceNames")).split("|")
	var ok = true
	for slot in ["sign1","sign2"]:
		var index = names.find(slot)
		if index < 0:
			ok = false
			continue
		var texture = mesh.get_active_material(index).get_shader_parameter("Color")
		var image = texture.get_image() if texture else null
		if not image or image.get_size() != Vector2i(1024,1024) or not image.get_used_rect().has_area():
			ok = false
			continue
		print("GATES ",slot," ",image.get_used_rect())
		if OS.get_cmdline_user_args().has("--capture"):
			image.save_png("user://"+slot+".png")
	quit(0 if ok else 1)
