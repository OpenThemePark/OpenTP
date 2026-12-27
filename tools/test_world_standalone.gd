# World only. OPENTPI_INC must point at an empty directory.
extends "res://tools/test_campaign_replay.gd"

func run():
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	shot("01_world_menu")
	if not await use(control("tile0"),"campaign"): return
	shot("02_campaign")
	var mixed := OS.get_environment("OPENTPI_TEST_MIXED") == "1"
	if not control("tile1") or control("tile1").disabled == mixed: return stop("installed campaigns")
	if not await use(control("tile0"),"World"): return
	if not await until(func(): return loader.CurrentLevel == "lobby", 360, "lobby"): return
	await frames(70)
	var lobby = loader.get_node_or_null("LobbyController")
	if not lobby or not control("WorldLobbyHud") or lobby.SelectedPark != "jungle": return stop("Jungle selected")
	shot("03_islands")
	await key(KEY_RIGHT)
	await frames(70)
	if lobby.SelectedPark != "fantasy": return stop("Fantasy selected")
	await key(KEY_ENTER)
	if lobby.Phase != "Orbit": return stop("Fantasy locked")
	await key(KEY_LEFT)
	await frames(70)
	if lobby.SelectedPark != "jungle": return stop("Jungle again")
	await key(KEY_ENTER)
	if not await until(func(): return loader.CurrentLevel == "jungle", 1500, "Jungle"): return
	await frames(130)
	shot("04_jungle")
	var visitors = loader.get_node_or_null("visitors")
	if not visitors or loader.ParkBalance <= 0: return stop("Jungle simulation")
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0], "gates"): return
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(), "admission"): return stop("price")
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_1, 49)
	await key(KEY_0, 48)
	await key(KEY_ENTER)
	if price.value != 10: return stop("admission 10")
	shot("05_entry")
	if not await use(control("OpenPark"), "open park"): return
	await key(KEY_ESCAPE)
	var opening: int = loader.ParkBalance
	if not await until(func(): return visitors.GatesOpen, 180, "open"): return
	for i in 350:
		await frames(12)
		var status: String = visitors.Describe()
		if i % 20 == 0: log_step("visitor", "admission", status)
		if loader.ParkBalance > opening and "Entering=" in status: break
	if loader.ParkBalance <= opening: return stop("first paid visit")
	log_step("World admission", "Jungle", visitors.Describe())
	shot("06_visitor")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	var origin: Vector2i = loader.ParkShadeOrigin
	var front := Vector2i(47 - origin.y, 25 - origin.x)
	var fixed := []
	for mesh in loader.find_children("*","MeshInstance3D",true,false):
		if mesh.has_meta("dbg_path_map_x"): fixed.append([mesh.get_meta("dbg_path_map_x"),mesh.get_meta("dbg_path_map_y")])
	print("WORLD_GATE ", fixed, " origin ", origin)
	if not await use(label_button(["Path","Chemin"]), "path"): return
	if not await tile(front) or not await tile(front + Vector2i(0,7)): return
	if not await use(label_button(["Select","Sélection"]), "select"): return
	shot("07_path")
	if not await hire_at("Mechanic",front + Vector2i(0,5)): return
	await frames(32)
	shot("08_mechanic")
	var state = JSON.parse_string(loader.CapturePark())
	if state.Staff.size() != 1 or state.Staff[0].Role != "Mechanic" or state.Paths.is_empty(): return stop("mechanic on path")
	log_step("World hire","mechanic",str(state.Staff[0].Name))
	if not mixed:
		if not await hire_at("Entertainer",front + Vector2i(0,3)):return
		var staff=loader.get_node("park_staff")
		if staff.get_child_count()!=2:return stop("World entertainer placed")
		var frames_by_person=[{},{}]
		for i in 180:
			await frames(1)
			for index in 2:
				var person=staff.get_child(index)
				if person.AnimationId!=1:continue
				var texture=person.get_child(0).material_override.albedo_texture
				frames_by_person[index][hash(texture.get_image().get_data())]=true
			if frames_by_person.all(func(samples):return samples.size()>=6):break
		print("WORLD_STAFF ",frames_by_person.map(func(samples):return samples.size()))
		if not frames_by_person.all(func(samples):return samples.size()>=3):return stop("World staff motion")
		shot("09_entertainer")
	print("WORLD_MIXED jungle" if mixed else "WORLD_STANDALONE jungle")
	quit()
