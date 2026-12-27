# Inc 17, Water. Run against an isolated copy of Y or B and the two travel saves.
# L = logging, M = installed, N = before accepting, O = won. Resume M to race.
extends "res://tools/test_water_whale.gd"

const SWING := 2194
const FEAR := 25
const LOGGING := 14

func play_expanded(m, park):
	var dir := "user://saves/Astra/water"
	var files := DirAccess.get_files_at(dir)
	if files.size() != 1: return stop("one named Water checkpoint")
	var saved = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(files[0])))
	for field in ["Turn", "Account", "Campaign", "Paths", "Objects", "Staff", "GateOpenRequested", "VisitorState"]:
		if park[field] != saved[field]: return stop("T0 Water " + field)
	await frames(120)
	if m.Number != 17 or m.Here or m.ChallengeStage(30) != 4: return stop("Water after Scorpions")
	if loader.ObstacleState(2703) != "solved": return stop("open polar tunnel")
	var site = loader.get_node("rides/slghswg")
	var footprint = site.get_meta("special_footprint", [])
	if footprint.size() != 36 or footprint.any(func(t): return loader.ParkShadeAt(t) < 1):
		return stop("Sleigh Swing land")
	var installed: bool = park.Objects.any(func(o): return o.TypeId == SWING)
	var base_shares := 11900 if m.ChallengeStage(23) == 4 else 11500
	var tickets := 1 if m.ChallengeStage(23) == 4 or not park.Objects.any(func(o): return o.TypeId == 2103) else 0
	if m.ChallengeStage(FEAR) == 4:
		if not installed or m.GoldenTickets != tickets + 1 or m.SharesOwned != base_shares + 650:
			return stop("unique Sleigh Swing reward")
		print("SLEIGH restored ", m.SharesOwned, " ", m.GoldenTickets)
		quit(0)
		return
	if m.SharesOwned != base_shares or m.GoldenTickets != tickets + (0 if installed else 1):
		return stop("tickets and shares before Fear of Rides")
	for i in 4: await key(KEY_DOWN)
	if not installed:
		if not park.Staff.any(func(a): return a.Role == "Gardener" and a.Ability == LOGGING):
			if not await teach_logging(): return
			if not await save_checkpoint("L"): return
		if not await connect_sleigh(site, m, tickets): return
		if not await save_checkpoint("M"): return
		print("SLEIGH installed ", m.ChallengeStage(FEAR), " ", m.GoldenTickets)
		quit(0)
		return
	if not check_layout(park): return
	await frame_site(Vector2(75,70))
	await run_fear(m, site, tickets, base_shares)

func teach_logging() -> bool:
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "training"): return false
	await frames(8)
	var options = root.find_children("*", "OptionButton", true, false).filter(func(o):
		return o.is_visible_in_tree() and not o.disabled and o.item_count > 0 and o.get_item_id(0) == 10)
	if options.is_empty() or not await use(options[0], "gardener"): return stop("eligible gardener")
	var menu: PopupMenu = options[0].get_popup()
	var item := menu.get_item_index(LOGGING)
	if not menu.visible or item < 0: return stop("Logging")
	shot("140_logging")
	await click(Vector2(menu.position) + Vector2(menu.size.x / 2.0, menu.size.y * (0.5 + item) / menu.item_count))
	await frames(8)
	await key(KEY_ESCAPE)
	for i in 160:
		await frames(24)
		var data = JSON.parse_string(loader.CapturePark())
		if data.Staff.any(func(a): return a.Role == "Gardener" and a.Ability == LOGGING):
			print("SLEIGH logging ", data.Turn, " ", data.Account.Balance)
			return true
	return stop("trained for Logging")

func frame_site(mid: Vector2):
	var cam := root.get_camera_3d()
	var dx := mid.x - cam.global_position.x / 10
	var dy := mid.y + cam.global_position.z / 10 - 6
	if abs(dx) > 2: await pan(KEY_D if dx > 0 else KEY_Q, roundi(abs(dx) * 3 / 3.8667))
	if abs(dy) > 2: await pan(KEY_Z if dy > 0 else KEY_S, roundi(abs(dy) * 3 / 3.8667))

func paved(data) -> Array:
	return data.Paths.map(func(t): return Vector2i(t.Y, t.X - 4))

func connect_sleigh(site, m, tickets: int) -> bool:
	if Vector2i(75,67) not in paved(JSON.parse_string(loader.CapturePark())):
		if not await lay_sleigh_path(): return false
	await frame_site(Vector2(75,66))
	shot("141_north")
	if not await open_site(site, SWING): return false
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if cursor.get("_tool") != 5: return stop("draw sleigh queue")
	if not await tile(Vector2i(74,60)): return false
	print("SLEIGH queue ", cursor.get("_tool"), " ", cursor.ExitPathEnd())
	if cursor.get("_tool") != 0: return stop("connected sleigh exit")
	await frames(60)
	if m.GoldenTickets != tickets: return stop("one ticket for Sleigh Swing")
	shot("142_installed")
	return check_layout(JSON.parse_string(loader.CapturePark()))

func check_layout(data) -> bool:
	var sites = data.Objects.filter(func(o): return o.TypeId == SWING)
	if sites.size() != 1 or sites[0].Queue.size() != 8 or sites[0].QueueOpen:
		return stop("one connected eight-tile sleigh queue")
	var paths := paved(data)
	for y in range(36,50):
		if Vector2i(49,y) in paths: return stop("tunnel billed as player path")
	for y in range(60,69):
		if Vector2i(75,y) not in paths: return stop("sleigh exit " + str(y))
	if data.VisitorState.Rides.filter(func(r): return r.TypeId == SWING).size() != 1:
		return stop("Sleigh Swing passenger controller")
	return true

func run_fear(m, site, tickets: int, shares: int):
	var at := root.get_camera_3d().unproject_position(site.global_position)
	await click(at)
	await frames(9)
	shot("143_sleigh_settings")
	if not control("Capacity") or not control("Duration") or not control("Speed"): return stop("sleigh controls")
	for i in range(8 - int(control("Capacity").value)):
		if not await use(control("CapacityMore"), "seat"): return
	for i in range(int(control("Duration").value) - 1):
		if not await use(control("DurationLess"), "one cycle"): return
	for i in range(80 - int(control("Speed").value)):
		if not await use(control("SpeedMore"), "speed"): return
	shot("144_sleigh_short")
	await key(KEY_ESCAPE)
	await frames(6)
	var paid := false
	for i in 130:
		await frames(30)
		var data = JSON.parse_string(loader.CapturePark())
		var ride = data.VisitorState.Rides.filter(func(r): return r.TypeId == SWING)[0].Ride
		var people: int = data.VisitorState.Visitors.People.size()
		if i % 5 == 0: print("SLEIGH wait ", data.Turn, " ", people, " ", ride.Queue.size(), " ", ride.Customers, " ", ride.Takings, " ", ride.Condition, " ", m.ChallengeStage(FEAR))
		paid = ride.Customers > 0 and ride.Takings == 25 * ride.Customers
		if paid and OS.get_environment("OPENTPI_VERIFY_INSTALL") == "1":
			shot("145_paid")
			print("SLEIGH paying guests ", ride.Customers, " ", ride.Takings)
			quit(0)
			return
		if OS.get_environment("OPENTPI_VERIFY_INSTALL") != "1" and ride.Queue.size() >= 25 and ride.Condition < 100 and m.ChallengeStage(FEAR) == 1: break
	if m.ChallengeStage(FEAR) != 1 or OS.get_environment("OPENTPI_VERIFY_INSTALL") == "1": return stop("sleigh loading and offer")
	if not await save_checkpoint("N"): return
	if not await take_offer(m, FEAR, "fear of rides"): return
	for i in 110:
		await frames(24)
		if i % 5 == 0 or m.ChallengeStage(FEAR) in [1,4]:
			var data = JSON.parse_string(loader.CapturePark())
			var ride = data.VisitorState.Rides.filter(func(r): return r.TypeId == SWING)[0].Ride
			print("SLEIGH race ", data.Turn, " ", m.ChallengeStage(FEAR), " ", m.ChallengeValue(FEAR), " / ", data.VisitorState.Visitors.People.size(), " ", ride.Customers, " ", ride.Queue.size(), " ", ride.Condition, " ", m.SharesOwned, " ", m.GoldenTickets)
		if m.ChallengeStage(FEAR) in [1,4]: break
	if m.ChallengeStage(FEAR) != 4 or m.GoldenTickets != tickets + 1 or m.SharesOwned != shares + 650:
		return stop("Fear Of Rides reward")
	shot("146_fear_won")
	if not await save_checkpoint("O"): return
	print("SLEIGH won ", m.SharesOwned, " ", m.GoldenTickets)
	quit(0)

func lay_sleigh_path() -> bool:
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	# tunnel.sam AfterShape supplies x=48,49 y=36..49. Approach from
	# the east of the shooting gallery. Pave the return before opening.
	for leg in [[50,26,50,34], [50,34,49,34], [49,34,49,35],
			[49,50,49,60], [49,60,62,60], [62,60,75,60], [75,60,75,67]]:
		var start := Vector2i(leg[0],leg[1])
		var end := Vector2i(leg[2],leg[3])
		await frame_site((Vector2(start) + Vector2(end)) / 2)
		if not await tile(start) or not await tile(end): return false
		var paths := paved(JSON.parse_string(loader.CapturePark()))
		for i in range(1 + maxi(abs(end.x - start.x), abs(end.y - start.y))):
			var point := start + i * (end - start).sign()
			if point not in paths: return stop("missing polar path " + str(point) + " on " + str(leg))
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	return true
