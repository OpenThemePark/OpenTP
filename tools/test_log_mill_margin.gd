# Inc Science, M05. Start from the UI save M (T21487), before placing the Mill.
# Keep the inc14x menu actions and timing so the resulting N works with test_log_mill_retry.
extends "res://tools/test_log_mill.gd"

const MILL_LAYOUT := [[71,81,1],[77,81,2],[82,75,2],[82,72,0],[79,66,0],[76,62,2],[71,62,2]]

func check_promotion() -> bool:
	var m = root.find_child("ParkMissions",true,false)
	if m.Number != 14 or m.Here or m.PromotionLevel != 4 or m.GoldenTickets != 4:
		return stop("mission 14 Science with four tickets")
	await frames(120)
	var site = loader.get_node("rides/logmill")
	var park = JSON.parse_string(loader.CapturePark())
	if park.Objects.any(func(o): return o.TypeId == 1180) or loader.TrainOf(site):
		return stop("pre-construction M")
	for ability in [14, 5]:
		if not park.Staff.any(func(a): return a.Ability == ability): return stop("logger and mechanic")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_D,18)
	await pan(KEY_Z,38)
	print("MILL CAMERA ",root.get_camera_3d().global_position," ",root.get_camera_3d().unproject_position(site.global_position))
	shot("109_mill")
	if not await start_mill(site):return false
	var builder=root.find_child("CoasterBuilder",true,false)
	if not builder or m.GoldenTickets!=4:return stop("draft before payment")
	print("MILL markers ",site.get_meta("logmill_station",[])," ",builder.StartTile," ",builder.EndTile)
	if builder.Finish():return stop("unfinished track accepted")
	await key(KEY_ESCAPE)
	await frames(12)
	if m.GoldenTickets!=4 or site.has_meta("footprint") or root.find_child("CoasterBuilder",true,false):return stop("cancel draft")
	if not await start_mill(site):return false
	builder=root.find_child("CoasterBuilder",true,false)
	if not builder:return stop("reopen draft")
	for data in MILL_LAYOUT:
		builder.ChangeLevel(-4)
		builder.ChangeLevel(data[2])
		var pt=Vector2i(data[0],data[1])
		if not builder.AddPylon(pt):
			print("MILL VALID ",pt," ",builder.ValidTiles())
			return stop("mill pylon "+str(pt))
	shot("110_draft")
	if not builder.Finish():return stop("close mill circuit")
	await frames(10)
	var train=loader.TrainOf(site)
	if not train or m.GoldenTickets!=3:return stop("mill train and ticket")
	var built=JSON.parse_string(loader.CapturePark())
	var obj=built.Objects.filter(func(o):return o.TypeId==1180)
	print("MILL BUILD ",train.get_meta("track_excitement",0)," ",obj)
	if obj.size()!=1 or not obj[0].Track.Closed:return stop("registered loop")
	var supports: Array = obj[0].Track.Pylons
	if supports.size() != 3 + MILL_LAYOUT.size(): return stop("three station and seven built pylons")
	for i in MILL_LAYOUT.size():
		var support = supports[i + 3]
		var placed := [int(obj[0].TopLeft.X + support.X), int(obj[0].TopLeft.Y + support.Y), int(support.Level)]
		if placed != MILL_LAYOUT[i]: return stop("saved pylon " + str(i) + " at " + str(placed))
	var score := int(train.get_meta("track_excitement", -1))
	var rail := preload("res://tools/coaster_clearance.gd").measure(loader,train.get_parent())
	if rail.is_empty() or rail.buried != 0 or rail.minimum <= 0:
		return stop("finished Log Mill rail strictly above terrain")
	if score <= 60: return stop("built Log Mill above 60, measured " + str(score))
	shot("111_mill")
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	await key(KEY_ESCAPE)
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	if not await stroke([71,61,72,61]):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	if not await tile(Vector2i(71,64)):return false
	for row in [62,61]:
		if cursor.get("_tool")==5 and not await tile(Vector2i(71,row)):return false
	print("MILL queue ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if cursor.get("_tool")==6 and not await tile(Vector2i(72,61)):return false
	await frames(24)
	if cursor.get("_tool")!=0:return stop("linked paths")
	var active=JSON.parse_string(loader.CapturePark())
	if not active.VisitorState.Rides.any(func(r):return r.TypeId==1180):return stop("controller")
	if m.ChallengeStage(21) != 1 or m.ChallengeValue(21) != score:
		return stop("new offer 21 matching the built rail")
	if not await save_checkpoint("N"):return false
	var disk = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/science/New saveN.otpsave"))
	if not disk or disk.Turn != 21669: return stop("inc14x timing, N at T21669")
	var saved_mill: Array = disk.Objects.filter(func(o): return o.TypeId == 1180)
	if saved_mill.size() != 1 or saved_mill[0].Track != obj[0].Track:
		return stop("unchanged Log Mill track in checkpoint N")
	print("MILL_MARGIN_OK turn ", disk.Turn, " score ", score, " clearance ", rail.minimum, " samples ", rail.samples)
	shot("112_connected")
	print("MILL_OK loop ",m.ChallengeStage(21)," ",m.ChallengeValue(21))
	return true
