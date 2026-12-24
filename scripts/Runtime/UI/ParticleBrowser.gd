extends VBoxContainer

var data: PackedByteArray
var titles: Array[String] = []
var picker := OptionButton.new()
var view := SubViewport.new()
var description := Label.new()
var palette := TextureRect.new()
var fx
var paused := false
var camera := Camera3D.new()

func _ready():
	data = FileAccess.get_file_as_bytes(load("res://tools/game_data.gd").new().inc().path_join("Particle/Tp2.plb"))
	add_child(description)
	if data.size() < 8 or data.decode_u32(4) != 320 or data.decode_u32(0) == 0 or data.size() < 8+320*data.decode_u32(0):
		description.text = "Bibliothèque Tp2.plb absente ou invalide"
		return
	var search := LineEdit.new()
	search.placeholder_text = "Rechercher par nom ou numéro"
	add_child(search)
	search.text_changed.connect(filter_entries)
	picker.name = "ParticlePicker"
	picker.fit_to_longest_item = false
	add_child(picker)
	picker.item_selected.connect(select_effect)
	for i in data.decode_u32(0):
		var raw = data.slice(288+i*320,320+i*320)
		var end = raw.find(0)
		titles.append(raw.slice(0,end if end >= 0 else 32).get_string_from_ascii())
	var actions := HBoxContainer.new()
	add_child(actions)
	for title in ["Smoke","WaterJet","Sparks","Explode"]:
		var button := Button.new()
		button.text = title
		actions.add_child(button)
		button.pressed.connect(func():
			search.text = ""
			filter_entries("",titles.find(button.text)))
	var container := SubViewportContainer.new()
	container.size_flags_vertical = SIZE_EXPAND_FILL
	container.stretch = true
	add_child(container)
	view.name = "ParticleViewport"
	view.own_world_3d = true
	container.add_child(view)
	camera.position = Vector3(0,1.8,14)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 7
	camera.environment = Environment.new()
	camera.environment.background_mode = Environment.BG_COLOR
	camera.environment.background_color = Color("#101b2b")
	view.add_child(camera)
	palette.custom_minimum_size.y = 14
	palette.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	add_child(palette)
	var controls := HBoxContainer.new()
	add_child(controls)
	var toggle := Button.new()
	toggle.text = "Pause"
	toggle.pressed.connect(func():
		paused = not paused
		toggle.text = "Reprendre" if paused else "Pause"
		refresh())
	controls.add_child(toggle)
	var replay := Button.new()
	replay.text = "Rejouer"
	replay.pressed.connect(func():
		if fx:
			if paused: toggle.pressed.emit()
			fx.Restart())
	controls.add_child(replay)
	visibility_changed.connect(refresh)
	filter_entries("", titles.find("Smoke"))

func filter_entries(query: String, preferred := -1):
	picker.clear()
	for i in titles.size():
		var caption = "%03d   %s" % [i,titles[i]]
		if query.is_empty() or caption.containsn(query):
			picker.add_item(caption,i)
	if not picker.item_count:
		description.text = "Aucun effet trouvé"
		if fx: fx.queue_free()
		fx = null
		palette.texture = null
		return
	var slot = maxi(0,picker.get_item_index(preferred)) if preferred >= 0 else 0
	picker.select(slot)
	select_effect(slot)

func refresh():
	if fx: fx.SpeedScale = 1.0 if is_visible_in_tree() and not paused else 0.0

func select_effect(slot: int):
	if fx: fx.queue_free()
	var i = picker.get_item_id(slot)
	description.text = "%d effets · Sprites et couleurs du jeu" % titles.size()
	var base = 8 + i*320
	var ramp = Gradient.new()
	var colors = PackedColorArray()
	var offsets = PackedFloat32Array()
	for k in 16:
		var p = base+216+4*(15-k)
		colors.append(Color8(data[p+2],data[p+1],data[p],data[p+3]))
		offsets.append(k/15.0)
	ramp.offsets = offsets
	ramp.colors = colors
	fx = load("res://scripts/Runtime/Rendering/ParticleSprite.cs").new()
	var strip := GradientTexture1D.new()
	strip.gradient = ramp
	palette.texture = strip
	view.add_child(fx)
	fx.Preview(i)
	# Frame the preview independently of the size and velocity of the park effect.
	var life = data.decode_s32(base+0x78)
	var vy = data.decode_s32(base+0x3c)
	var gravity = data.decode_s32(base+0x80)
	var peak = clampi(int(float(vy)/gravity),0,life) if gravity > 0 else life
	var rise = maxf(0.0,(vy*peak-gravity*peak*(peak+1)*0.5)/64.0)
	var height = maxf(data.decode_s16(base+0x74),data.decode_s16(base+0xa6))/512.0
	camera.size = maxf(7.0,rise+height*1.25)
	camera.position = Vector3(0,rise*0.5,maxf(14,camera.size))
	refresh()
