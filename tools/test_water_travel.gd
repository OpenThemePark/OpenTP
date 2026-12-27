# Run like test_campaign_replay.gd -- resume Astra <shots> with a copy of
# Science after the Safety Review and the ensuing manager promotion.
extends "res://tools/test_campaign_replay.gd"

func check_promotion() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if m.Number != 3 or m.PromotionLevel != 2 or m.GoldenTickets != 2 or m.SharesOwned != 2900:
		return stop("Manager, two tickets and 2900 shares after reload")
	if m.ChallengeStage(14) != 4: return stop("review remains won")
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"), "dismiss"): return false
	if not await travel("water", "AtlasNext", 3): return false
	# Only mission 00 opens the letter automatically.
	await frames(250)
	if not await until(func(): return root.get_camera_3d() == loader.get_parent().get_node("Camera"), 1800, "Polar Zone arrival"): return false
	shot("38_polar")
	var fixed := []
	for mesh in loader.find_children("*","MeshInstance3D",true,false):
		if mesh.has_meta("dbg_path_map_x"): fixed.append([mesh.get_meta("dbg_path_map_x"),mesh.get_meta("dbg_path_map_y")])
	print("WATER_GATE ",fixed)
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "swamp briefing"): return false
	shot("39_swamp")
	if not await use(control("mission_dismiss"), "dismiss briefing"): return false
	await frames(15)
	if not m.Here or m.Number != 3 or m.GoldenTickets != 2: return stop("mission 03 in water")
	var water = JSON.parse_string(loader.CapturePark())
	if not water.Objects.is_empty() or not water.Staff.is_empty(): return stop("independent new park")
	shot("40_water")
	return await visit_water()

func visit_water() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if not await travel("science", "AtlasPrevious", 4): return false
	await frames(35)
	var restored = JSON.parse_string(loader.CapturePark())
	if m.Number != 3 or m.PromotionLevel != 2 or m.GoldenTickets != 2 or m.SharesOwned != 2900 or m.ChallengeStage(14) != 4:
		return stop("no second award on return")
	if restored.Objects.size() != 5 or restored.Staff.size() != 3 or gardener().Ability != 10: return stop("Science staff and attractions")
	if not loader.get_node("visitors").ResearchDone(1703): return stop("Science research")
	shot("41_return")
	print("WATER_REPLAY round trip")
	return true

func travel(destination: String, arrow: String, zone: int) -> bool:
	if not await use(control("giz_maps"), "maps"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1], "park map"): return false
	await frames(10)
	if not await use(control(arrow), destination): return false
	await frames(15)
	if not await use(control("AtlasZoneChoice" + str(zone)), "entrance"): return false
	shot("37_" + destination)
	if not await use(control("AtlasEnter"), "enter zone"): return false
	return await until(func(): return loader.CurrentLevel == destination, 600, destination)
