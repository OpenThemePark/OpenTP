# Use the same Science save and inputs as test_water_travel.
extends "res://tools/test_water_travel.gd"

func polar_point(column: int, row: int) -> Vector2i:
	var origin: Vector2i = loader.ParkShadeOrigin
	return Vector2i(column - origin.y, row - origin.x)

func room_front(training: bool) -> Vector2i:
	return polar_point(44 if training else 51,30)

func visit_water() -> bool:
	log_step("origin", str(loader.ParkShadeOrigin))
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for point in [polar_point(47,24), polar_point(47,30), polar_point(44,30), polar_point(51,30)]:
		if not await tile(point): return false
	shot("42_polar_path")
	log_step("paths","13",str(JSON.parse_string(loader.CapturePark()).Paths))
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	if not await room_and_hire(false): return false
	if not await start_first_project(): return false
	var visitors = loader.get_node("visitors")
	if not await until(func(): return visitors.ResearchDone(2700), 3500, "landfill research"): return false
	if not await room_and_hire(true): return false
	await frames(24)
	if not await hire_at("Gardener", polar_point(46,30)): return false
	await frames(24)
	log_step("gardeners", "2", str(JSON.parse_string(loader.CapturePark()).Staff))
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2], "training"): return false
	await frames(8)
	shot("43_polar_training")
	for index in 2:
		var options = root.find_children("*","OptionButton",true,false).filter(func(o):
			return o.is_visible_in_tree() and o.item_count > 0 and o.get_item_id(0) == 10)
		if options.size() != 2 or not await use(options[index], "gardener"): return stop("two gardeners")
		var popup: PopupMenu = options[index].get_popup()
		var item := popup.get_item_index(11+index)
		if not popup.visible or item < 0: return stop("course")
		var at := Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (0.5 + item) / popup.item_count)
		log_step("ability menu", popup.get_item_text(item), str(at))
		await click(at)
		await frames(7)
	shot("44_polar_courses")
	await key(KEY_ESCAPE)
	var m = root.find_child("ParkMissions",true,false)
	if not await until(func(): return m.AwaitingStart, 4000, "swamp staffed"): return false
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return false
	shot("45_swamp_ready")
	if not await use(control("mission_activate"), "clear swamp"): return false
	if not await until(func(): return m.Number == 4, 2400, "mission 04"): return false
	if m.GoldenTickets != 1 or loader.ObstacleState(2700) != "solved": return stop("swamp and one ticket")
	await frames(70)
	shot("46_swamp_clear")
	if not await save_checkpoint("G"): return false
	print("WATER_REPLAY swamp cleared")
	return true
