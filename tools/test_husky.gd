# Water, mission 17. Start from an isolated copy of O (inc17at) and both travel parks.
# W = two tunnel specialists, U = connected ride, V = paying riders. Each can resume.
# No challenge is accepted. OPENTPI_HUSKY_INSTALL_ONLY=1 stops at U.
extends "res://tools/test_sleigh_swing.gd"

const HUSKY := 2102
const PHOTOS := 26
const TUNNELLING := 5
const HUSKY_PRICE := 30
const HUSKY_PATH := [
	[60,26,60,24], [60,24,72,24], [72,24,72,18], [72,18,72,12], [72,12,79,12], [79,12,79,16]
]

func play_expanded(m, park):
	var dir := "user://saves/Astra/water"
	var files := DirAccess.get_files_at(dir)
	if files.size() != 1: return stop("one named Water checkpoint")
	var saved = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(files[0])))
	for field in ["Turn", "Account", "Campaign", "Paths", "Objects", "Staff", "GateOpenRequested", "VisitorState"]:
		if park[field] != saved[field]: return stop("T0 Husky " + field)
	await frames(120)
	if m.Number != 17 or m.Here or m.ChallengeStage(FEAR) != 4 or m.ChallengeStage(23) != 4 or m.ChallengeStage(30) != 4:
		return stop("Water after Sleigh Swing")
	if loader.ObstacleState(2702) != "solved": return stop("Building 2702 cleared")
	var installed: bool = park.Objects.any(func(o): return o.TypeId == HUSKY)
	if m.SharesOwned != 12550 or m.GoldenTickets != (1 if installed else 2) or m.ChallengeStage(PHOTOS) >= 2:
		return stop("Husky starting tickets, shares and unopened challenge")
	var site = loader.get_node("rides/husky")
	var cells = site.get_meta("special_footprint", [])
	if cells.size() != 25 or cells.any(func(t): return loader.ParkShadeAt(t) < 1):
		return stop("open Husky land")
	print("HUSKY resume ", park.Turn, " installed ", installed, " skills ", mechanic_skills(park), " offer ", m.ChallengeStage(PHOTOS))
	if not installed and not trained_for_husky(park):
		if not await train_husky_team(): return
		if not await save_checkpoint("W"): return
	for i in 4: await key(KEY_DOWN)
	if not installed:
		if not await open_husky(site): return
		if not husky_connected(JSON.parse_string(loader.CapturePark()), m): return
		shot("154_husky_open")
		if not await save_checkpoint("U"): return
		print("HUSKY installed ", loader.ParkTurn, " tickets ", m.GoldenTickets)
		if OS.get_environment("OPENTPI_HUSKY_INSTALL_ONLY") == "1":
			quit(0)
			return
	else:
		if not husky_connected(park, m): return
		await frame_site(Vector2(78,18))
		var ride = husky_entry(park).Ride
		if ride.Customers > 0:
			if ride.Takings != HUSKY_PRICE * ride.Customers: return stop("restored Husky takings")
			print("HUSKY restored ", ride.Customers, " ", ride.Takings)
			quit(0)
			return
	await first_husky_customer(m)

func mechanic_skills(data) -> Array:
	return data.Staff.filter(func(a): return a.Role == "Mechanic").map(func(a): return int(a.Ability))

func trained_for_husky(data) -> bool:
	# husky.sam SkillSet[1].Num = 1, SkillSet[4].Num = 2.
	var skills := mechanic_skills(data)
	return skills.count(2) >= 1 and skills.count(TUNNELLING) >= 2

func train_husky_team() -> bool:
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "training"): return false
	await frames(8)
	var choices = root.find_children("*", "OptionButton", true, false).filter(func(o):
		return o.is_visible_in_tree() and o.item_count > 0 and o.get_item_id(0) == 1 and o.get_selected_id() == 3)
	if choices.size() != 2: return stop("two rock blasters, preserve construction specialist")
	for choice in choices:
		var view = choice.get_parent()
		while view and not view is ScrollContainer: view = view.get_parent()
		if not view or choice.disabled: return stop("eligible mechanic")
		for i in 12:
			if view.get_global_rect().encloses(choice.get_global_rect()): break
			var center: Vector2 = view.get_global_rect().get_center()
			var move := InputEventMouseMotion.new()
			move.position = center
			root.push_input(move, true)
			for down in [true, false]:
				var wheel := InputEventMouseButton.new()
				wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
				wheel.position = center
				wheel.pressed = down
				root.push_input(wheel, true)
				await frames(3)
		if not view.get_global_rect().encloses(choice.get_global_rect()): return stop("mechanic in view")
		if not await use(choice, "tunnelling course"): return false
		var popup: PopupMenu = choice.get_popup()
		var item := popup.get_item_index(TUNNELLING)
		if not popup.visible or item < 0: return stop("Tunnelling")
		await click(Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y * (0.5 + item) / popup.item_count))
		await frames(8)
		if choice.get_selected_id() != TUNNELLING: return stop("assigned Tunnelling")
	shot("150_husky_courses")
	await key(KEY_ESCAPE)
	for i in 240:
		await frames(24)
		var data = JSON.parse_string(loader.CapturePark())
		if i % 15 == 0: print("HUSKY courses ", data.Turn, " ", mechanic_skills(data))
		if trained_for_husky(data):
			print("HUSKY trained ", data.Turn, " ", mechanic_skills(data))
			return true
	return stop("two tunnel specialists trained")

func open_husky(site) -> bool:
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	# Building.sam AfterShape leaves a two-cell opening through the wall at
	# x=64,65 and y=23,24. The saved map stores (row=y+4,column=x).
	for leg in HUSKY_PATH:
		var a := Vector2i(leg[0],leg[1])
		var b := Vector2i(leg[2],leg[3])
		await frame_site((Vector2(a) + Vector2(b)) / 2)
		if a == Vector2i(60,24):
			for x in [64,65]:
				for y in [23,24]:
					var cell: Vector2i = Vector2i(y,x) + loader.ParkShadeOrigin
					print("HUSKY passage ", cell, " light ", loader.ParkShadeAt(cell), " walk ", loader.CanWalkAt(loader.MapTileCentre(cell)))
			shot("151_husky_building")
		if a == Vector2i(72,24): await pan(KEY_Z,2)
		if not await tile(a) or not await tile(b): return false
		var paths := paved(JSON.parse_string(loader.CapturePark()))
		for i in range(1 + maxi(abs(b.x - a.x), abs(b.y - a.y))):
			var at := a + i * (b - a).sign()
			if at not in paths:
				shot("152_husky_blocked")
				return stop("Husky path " + str(leg) + " missing " + str(at))
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	await frame_site(Vector2(78,18))
	shot("153_husky_site")
	if not await open_site(site, HUSKY): return false
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if cursor.get("_tool") != 5: return stop("Husky queue tool")
	if not await tile(Vector2i(77,12)): return false
	print("HUSKY queue ", cursor.get("_tool"), " ", cursor.ExitPathEnd())
	if cursor.get("_tool") != 0: return stop("Husky exit connected")
	await frames(60)
	return true

func husky_entry(data):
	var entries = data.VisitorState.Rides.filter(func(r): return r.TypeId == HUSKY)
	return entries[0] if entries.size() == 1 else null

func husky_connected(data, m) -> bool:
	var objects = data.Objects.filter(func(o): return o.TypeId == HUSKY)
	if objects.size() != 1 or objects[0].Queue.size() != 5 or objects[0].QueueOpen:
		return stop("single five-tile Husky queue")
	var paths := paved(data)
	for x in range(60,73):
		if Vector2i(x,24) not in paths: return stop("saved Building crossing " + str(x))
	for y in range(12,18):
		if Vector2i(79,y) not in paths: return stop("saved Husky exit " + str(y))
	if not husky_entry(data) or not trained_for_husky(data): return stop("Husky controller and crew")
	if m.GoldenTickets != 1 or m.SharesOwned != 12550 or m.ChallengeStage(PHOTOS) >= 2:
		return stop("single ticket for Husky, photos untouched")
	return true

func first_husky_customer(m):
	var boarded := false
	for i in 220:
		await frames(24)
		var park = JSON.parse_string(loader.CapturePark())
		var entry = husky_entry(park)
		if not entry: return stop("lost Husky controller")
		var ride = entry.Ride
		var aboard = park.VisitorState.Visitors.People.filter(func(p): return p.RideId == ride.Id and p.State == 20)
		if not boarded and not aboard.is_empty():
			boarded = true
			shot("155_husky_boarded")
			print("HUSKY aboard ", park.Turn, " ", aboard.map(func(p): return [p.Id, p.Owed]))
		if i % 6 == 0:
			print("HUSKY wait ", park.Turn, " guests ", park.VisitorState.Visitors.People.size(), " queue ", ride.Queue.size(), " aboard ", aboard.size(), " customers ", ride.Customers, " revenue ", ride.Takings, " IP ", entry.Script.Machine.InstructionPointer, " stage ", m.ChallengeStage(PHOTOS))
		if ride.Customers <= 0: continue
		if ride.Takings != HUSKY_PRICE * ride.Customers: return stop("Husky revenue per exit")
		if not husky_connected(park, m): return
		shot("156_husky_paid")
		if not await save_checkpoint("V"): return
		print("HUSKY paid ", park.Turn, " ", ride.Customers, " ", ride.Takings, " stage ", m.ChallengeStage(PHOTOS))
		quit(0)
		return
	return stop("first paying Husky customer")
