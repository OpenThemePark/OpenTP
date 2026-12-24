# Run with Godot --script res://tools/preview_park_particles.gd
# Palette preview only. Motion parameters are illustrative, independent of gameplay.
extends SceneTree

func _initialize():
	start.call_deferred()

func start():
	var data = FileAccess.get_file_as_bytes(load("res://tools/game_data.gd").new().inc().path_join("Particle/Tp2.plb"))
	if data.size() < 8 or data.decode_u32(4) != 320 or data.size() < 8 + data.decode_u32(0)*320:
		push_error("Missing or invalid particle library")
		quit(1)
		return
	var camera = Camera3D.new()
	camera.position = Vector3(0, 2, 14)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 9
	root.add_child(camera)
	var names = ["Smoke", "WaterJet", "Sparks", "Explode"]
	var count = 0
	for i in data.decode_u32(0):
		var base = 8 + i*320
		var title = data.slice(base+280,base+312).get_string_from_ascii()
		var index = names.find(title)
		if index < 0: continue
		var ramp = Gradient.new()
		var colors = PackedColorArray()
		var offsets = PackedFloat32Array()
		for k in 16:
			var p = base+216+4*(15-k)
			colors.append(Color8(data[p+2],data[p+1],data[p],data[p+3]))
			offsets.append(k/15.0)
		ramp.offsets = offsets
		ramp.colors = colors
		var fx = CPUParticles3D.new()
		fx.position.x = (index-1.5)*3.5
		fx.color_ramp = ramp
		if index == 0: fx.color.a = 0.24
		fx.amount = [65,180,90,120][index]
		fx.lifetime = [3.0,1.0,1.1,1.6][index]
		fx.direction = Vector3.UP
		fx.spread = [12,7,36,180][index]
		fx.gravity = Vector3.DOWN * [0.0,12.0,8.0,1.0][index]
		fx.initial_velocity_max = [1.5,9.0,6.0,2.1][index]
		fx.initial_velocity_min = fx.initial_velocity_max * 0.65
		fx.explosiveness = 0.97 if index == 3 else 0.0
		fx.position.y = 1.8 if index == 3 else 0.0
		var mesh = QuadMesh.new()
		mesh.size = Vector2.ONE * [0.64,0.12,0.08,0.38][index]
		var mat = StandardMaterial3D.new()
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.vertex_color_use_as_albedo = true
		mat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
		var texture = GradientTexture2D.new()
		texture.fill = GradientTexture2D.FILL_RADIAL
		texture.fill_from = Vector2(0.5,0.5)
		texture.fill_to = Vector2(1,0.5)
		texture.gradient = Gradient.new()
		texture.gradient.colors = PackedColorArray([Color.WHITE,Color(1,1,1,0)])
		mat.albedo_texture = texture
		mesh.material = mat
		fx.mesh = mesh
		root.add_child(fx)
		var label = Label3D.new()
		label.text = title
		label.position = Vector3(fx.position.x,-1,0)
		label.pixel_size = 0.012
		root.add_child(label)
		print("PLB ",i," ",title)
		count += 1
	if OS.get_cmdline_user_args().has("--capture") and DisplayServer.get_name() != "headless":
		await create_timer(2.2).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://particles.png")
		quit(0 if count == 4 else 1)
		return
	if count != 4 or DisplayServer.get_name() == "headless":
		quit(0 if count == 4 else 1)

func _process(_delta):
	return Input.is_key_pressed(KEY_ESCAPE)
