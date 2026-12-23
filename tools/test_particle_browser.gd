extends SceneTree
func _initialize():
	run.call_deferred()

func run():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = "science"
	root.add_child(scene)
	for i in 8: await process_frame
	var panel = root.find_child("DebugPanel",true,false)
	panel.show()
	var tab = panel.find_child("Particules",true,false)
	tab.get_parent().current_tab = tab.get_index()
	await process_frame
	var picker = tab.find_child("ParticlePicker",true,false)
	if not picker or picker.item_count != 105:
		quit(1)
		return
	for i in 105:
		picker.select(i)
		picker.item_selected.emit(i)
		if not tab.fx or tab.fx.get_meta("particle_id",-1) != i or tab.palette.texture.gradient.get_point_count() != 16:
			quit(2)
			return
		await process_frame
	tab.filter_entries("WaterJet")
	print("TEST selection ",picker.get_selected_id())
	if picker.get_selected_id() != 37:
		quit(3)
		return
	tab.filter_entries("",37)
	await create_timer(1.2).timeout
	await RenderingServer.frame_post_draw
	if OS.get_cmdline_user_args().has("--capture"):
		root.get_texture().get_image().save_png("user://browser.png")
	panel.hide()
	if tab.fx.SpeedScale != 0:
		quit(4)
		return
	var mesh = loader.get_node("features/Gates/Gates_MD2")
	var i = str(mesh.get_meta("SurfaceNames")).split("|").find("sign1")
	var material = mesh.get_active_material(i)
	var old_texture = material.get_shader_parameter("Color")
	loader.ParkName = "Parc des Étoiles"
	# SignTextRenderer now finishes the texture on a worker thread.
	var new_texture = old_texture
	var deadline = Time.get_ticks_msec()+5000
	while new_texture == old_texture and Time.get_ticks_msec() < deadline:
		await process_frame
		new_texture = mesh.get_active_material(i).get_shader_parameter("Color")
	if old_texture == new_texture or not new_texture.get_image().get_used_rect().has_area():
		quit(5)
		return
	print("TEST PASS 105 particles + Gates rename")
	quit()
