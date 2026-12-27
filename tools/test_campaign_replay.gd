# Godot .NET, virtual X11 display, --fixed-fps 30 --disable-render-loop
# --script res://tools/test_campaign_replay.gd -- queue|aboard|new|resume|other|mission|expanded|lab|train|omit <player> <empty capture dir>
# OPENTPI_REPLAY_LONG=1 samples T, T+1, T+100 and T+1000 for both passenger branches.
# Use an isolated XDG_DATA_HOME and a disposable installation. Only UI input changes the game.
extends SceneTree

var loader: Node
var out: String
var player: String
var mode: String
var frame := 0
var failed := false
var checkpoint_turn := -1
var next_sample := 0
const SAMPLES := [0, 1, 100, 1000]

func observe(turn: int):
	if OS.get_environment("OPENTPI_REPLAY_LONG") != "1": return
	checkpoint_turn = turn
	sample()
	process_frame.connect(sample)

func sample():
	if checkpoint_turn < 0 or next_sample == SAMPLES.size(): return
	var elapsed: int = loader.ParkTurn - checkpoint_turn
	if elapsed < SAMPLES[next_sample]: return
	if elapsed != SAMPLES[next_sample]:
		stop("missed sample " + str(SAMPLES[next_sample]))
		return
	var now = JSON.parse_string(loader.CapturePark())
	var state = now.VisitorState
	var people := []
	for p in state.Visitors.People:
		people.append([p.Id, p.State, p.RideId, p.Cash, p.Spent, p.Owed, p.Paid, p.Walker.Position])
	var rides := []
	for attraction in state.Rides:
		var machine = attraction.Script.Machine
		rides.append([attraction.Ride.Id, attraction.Ride.Queue, attraction.Ride.Customers, attraction.Ride.Takings, machine.Bouncing, machine.ElapsedMilliseconds])
	print("SAMPLE ", JSON.stringify({"elapsed": elapsed, "turn": now.Turn, "cash": loader.ParkBalance, "rng": state.Visitors.Random, "people": people, "rides": rides, "clock": state.Clock.Milliseconds, "live": loader.get_node("visitors").Describe()}))
	next_sample += 1


func _initialize():
	run.call_deferred()

func frames(count: int):
	for i in count:
		await process_frame
		frame += 1

func control(id: String) -> Control:
	for node in root.find_children(id, "Control", true, false):
		if node.is_visible_in_tree() and not node.is_queued_for_deletion():
			return node
	return null

func label_button(labels: Array) -> Button:
	for node in root.find_children("*", "Button", true, false):
		if node.is_visible_in_tree() and node.text in labels:
			return node
	return null

func log_step(action: String, expected := "", observed := ""):
	var missions = root.find_child("ParkMissions", true, false)
	print("REPLAY ", JSON.stringify({"ms": Time.get_ticks_msec(), "frame": frame, "park": loader.CurrentLevel,
		"turn": loader.ParkTurn, "cash": loader.ParkBalance, "mission": missions.Number if missions else -1,
		"tickets": missions.GoldenTickets if missions else -1, "action": action, "expected": expected, "observed": observed}))

func shot(name: String):
	RenderingServer.force_draw(false)
	var result := root.get_texture().get_image().save_png(out.path_join(name + ".png"))
	log_step(name, "png", error_string(result))
	if result != OK:
		failed = true

func stop(what: String):
	failed = true
	log_step("FAIL", what, str(root.gui_get_focus_owner()))
	for node in root.find_children("*", "Button", true, false):
		if node.is_visible_in_tree(): print("VISIBLE ", node.name, " ", node.text, " ", node.get_global_rect())
	shot("divergence")
	quit(1)
	return false

func until(test: Callable, limit: int, expected: String) -> bool:
	var start := frame
	while not test.call():
		if frame - start >= limit: return stop(expected)
		await frames(1)
	log_step("wait", expected, "ok after %d frames" % (frame-start))
	return true

func click(at: Vector2):
	log_step("click", str(at))
	root.warp_mouse(at)
	var move := InputEventMouseMotion.new()
	move.position = at
	move.global_position = at
	root.push_input(move, true)
	await frames(2)
	for down in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = down
		button.position = at
		button.global_position = at
		root.push_input(button, true)
		await frames(1)
	await frames(4)

func use(node: Control, name: String) -> bool:
	if not node or not node.is_visible_in_tree(): return stop(name)
	log_step("use", name, str(node.name))
	await click(node.get_global_rect().get_center())
	return true

func key(code: int, unicode := 0):
	log_step("key", OS.get_keycode_string(code))
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.unicode = unicode
		event.pressed = down
		root.push_input(event, true)
		await frames(1)
	await frames(2)

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 3 or args[0] not in ["new", "queue", "aboard", "resume", "other", "mission", "expanded", "lab", "train", "omit"] or args[1].is_empty() or not args[1].is_valid_identifier():
		quit(2)
		return
	mode = args[0]
	var lab_run := mode == "lab"
	var train_run := mode == "train"
	if lab_run or train_run: mode = "resume"
	player = args[1]
	out = args[2]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	if mode != "resume" and DirAccess.dir_exists_absolute("user://saves/" + player):
		return stop("unused profile name")
	root.add_child(scene)
	log_step("start", mode, FileAccess.get_file_as_string("res://OGData/Data/Ver.txt").strip_edges())
	await frames(12)
	shot("01_menu")
	if not await use(control("tile0"), "campaign"): return
	if mode != "omit" and not await use(control("tile1"), "Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 90, "wIntro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "personnel file"): return
	await frames(8)
	var selected := false
	for i in 4:
		var tab = control("Profile%d" % i)
		if mode == "resume" and tab.text != player: continue
		if not await use(tab, "profile"): return
		if mode == "resume" or control("PlayerName"):
			selected = true
			break
	if not selected:
		stop("available profile")
		return
	if mode == "resume":
		if not await use(control("EnterGame"), "resume"): return
	else:
		for letter in player:
			await key(letter.to_upper().unicode_at(0), letter.unicode_at(0))
		if control("PlayerName").text != player:
			stop("typed name " + player)
			return
		await key(KEY_ENTER)
	if not await until(func(): return loader.CurrentLevel == "science", 300, "Science"): return
	if mode == "resume":
		var path := "user://saves/%s/science" % player
		var named := DirAccess.get_files_at(path)
		if named.size() != 1: return stop("one named park")
		var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path.path_join(named[0])))
		var live: Dictionary = JSON.parse_string(loader.CapturePark())
		# Older v2 parks predate the duty and patrol fields.
		for worker in saved.Staff:
			if not worker.has("Duty"):
				worker["Duty"] = null
				worker["Ability"] = 0.0
				worker["PatrolPosition"] = null
				worker["PatrolSize"] = null
		if saved.VisitorState.has("Research") and saved.VisitorState.Research != live.VisitorState.Research:
			return stop("T0 research work and spending")
		for field in ["Level", "Account", "Campaign", "Paths", "Objects", "Staff", "GateOpenRequested"]:
			if saved[field] != live[field]:
				print("DIFFERENCE ", field, " saved=", saved[field], " actual=", live[field])
				return stop("same " + field)
		if live.Turn != saved.Turn: return stop("T0 same turn")
		if saved.get("VisitorState"):
			for field in ["Visitors", "Arrival", "Vehicle", "NextRide", "Sales"]:
				if live.VisitorState[field] != saved.VisitorState[field]:
					print("T0 DIFFERENCE ", field, " ", live.Turn, " ", saved.Turn)
					return stop("T0 " + field)
			if saved.VisitorState.has("Bumpers") and saved.VisitorState.Bumpers != live.VisitorState.get("Bumpers"):
				return stop("T0 bumper arenas, vehicles and passengers")
			for i in saved.VisitorState.Rides.size():
				var ride = saved.VisitorState.Rides[i]
				var actual = live.VisitorState.Rides[i]
				if ride.get("Train") != actual.get("Train"): return stop("T0 train and passengers")
				if (ride.Script == null) != (actual.Script == null): return stop("T0 ride script")
				if ride.Ride != actual.Ride or (ride.Script and ride.Script.Machine.Bouncing != actual.Script.Machine.Bouncing):
					return stop("T0 ride and seat")
			if mode == "resume" and saved.VisitorState.Rides.size() == 1: observe(int(saved.Turn))
			log_step("T0", "same visitors and seats", str(live.VisitorState.Visitors.People.size()))
	await frames(22)
	shot("02_science")
	if mode != "resume":
		if not await until(func(): return control("mission_close") != null, 4500, "first briefing"): return
		shot("03_briefing")
		if mode == "other":
			var blank: Dictionary = JSON.parse_string(loader.CapturePark())
			var current = root.find_child("ParkMissions",true,false)
			if not blank.Objects.is_empty() or not blank.Paths.is_empty() or blank.GateOpenRequested or current.Number != 0 or current.GoldenTickets != 0 or current.Completed:
				return stop("second player starts fresh")
			log_step("second player", "empty park", str(blank.Campaign))
		if not await use(control("mission_dismiss"), "dismiss briefing"): return
		await frames(10)
		if control("MissionDialog"): return stop("briefing closed")
	shot("04_park")
	if mode in ["new", "mission", "expanded", "queue", "aboard"]:
		for i in 4: await key(KEY_DOWN)
		await pan(KEY_Z, 4)
		await frames(32)
		if not await use(label_button(["Path", "Chemin"]), "path"): return
		for point in [Vector2i(47,19), Vector2i(47,27), Vector2i(47,27), Vector2i(56,27)]:
			if not await tile(point): return
		shot("05_path")
		if JSON.parse_string(loader.CapturePark()).Paths.size() != 15: return stop("15 path tiles")
		if not await use(label_button(["Select", "Sélection"]), "select"): return
		if not await use(control("giz_attract"), "attractions"): return
		var popup := control("ToolbarPopup")
		if not popup: return stop("attractions popup")
		var items := popup.find_children("*", "Button", true, false)
		if items.is_empty() or not await use(items[0], "catalogue"): return
		await frames(10)
		shot("06_catalogue")
		var buy = root.find_children("*","Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
		if buy.size() != 1 or not await use(buy[0], "Bellows"): return stop("confirm Bellows")
		await pan(KEY_Z, 5)
		await pan(KEY_D, 3)
		if not await tile(Vector2i(54,35)): return
		await frames(10)
		shot("07_bellows")
		var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
		var objects: Array = JSON.parse_string(loader.CapturePark()).Objects
		if objects.size() != 1 or objects[0].TypeId != 1100: return stop("Bellows placed")
		if cursor.get("_tool") != 5: return stop("queue tool")
		for pt in [Vector2i(54,28),Vector2i(54,27)]:
			if not await tile(pt): return
		if cursor.get("_tool") != 6: return stop("exit tool")
		var exit_tile: Vector2i = cursor.ExitPathEnd()
		for pt in [Vector2i(58,exit_tile.x-4),Vector2i(58,27),Vector2i(56,27)]:
			if cursor.get("_tool") == 6 and not await tile(pt): return
		if cursor.get("_tool") != 0: return stop("exit connected")
		shot("08_exit")
		if mode == "expanded":
			if not await grow_park(cursor): return
			mode = "mission"
		if not await use(control("giz_park"), "park"): return
		items = control("ToolbarPopup").find_children("*", "Button", true, false)
		if not await use(items[0], "gates"): return
		var price: SpinBox = control("Price")
		if not price or not await use(price.get_line_edit(), "admission"): return stop("price")
		await key(KEY_HOME)
		for i in 3: await key(KEY_DELETE)
		await key(KEY_1, 49)
		await key(KEY_0, 48)
		await key(KEY_ENTER)
		if price.value != 10: return stop("admission 10")
		if not await use(control("OpenPark"), "open park"): return
		shot("09_gates")
		await key(KEY_ESCAPE)
		var visitors = loader.get_node("visitors")
		var missions = root.find_child("ParkMissions",true,false)
		var opening_balance: int = loader.ParkBalance
		var client := false
		var rider := false
		var left := false
		var start_turn: int = loader.ParkTurn
		var limit := 8500 if mode == "mission" else 1100
		for i in 3000:
			if loader.ParkTurn - start_turn >= limit: break
			await frames(2 if mode == "queue" else (10 if mode == "mission" else 30))
			var status: String = visitors.Describe()
			if i % 45 == 0: log_step("visitors", "40", status)
			if not client and loader.ParkBalance > opening_balance and "Entering=" in status:
				client = true
				log_step("admission", "first customer", status)
				shot("10_visitors")
			if mode == "queue" and "queue 1/" in status:
				shot("11_queue")
				break
			if not rider and "Riding=" in status:
				rider = true
				log_step("ride", "on board", status)
				shot("11_rider")
				if mode == "aboard": break
			if rider and "LeavingRide=" in status:
				left = true
				if mode == "new": break
			if missions.AwaitingStart: break
		log_step("objective", "ready" if mode == "mission" else "ride completed", visitors.Describe())
		if missions.AwaitingStart:
			if not await use(control("giz_park"), "park"): return
			items = control("ToolbarPopup").find_children("*", "Button", true, false)
			if not await use(items[3], "objectives"): return
			shot("12_proceed")
			if not await use(control("mission_activate"), "proceed"): return
			if not await until(func(): return missions.Number == 1 and loader.OpenExpansions() == 1, 1500, "mission 01"): return
			shot("13_unlocked")
		await key(KEY_ESCAPE)
		if not await use(label_button(["Save", "Sauvegarder"]), "save"): return
		await frames(8)
		shot("14_save")
		var before: Dictionary = JSON.parse_string(loader.CapturePark())
		if mode in ["queue", "aboard"]: observe(int(before.Turn))
		if not await use(control("Okay"), "confirm save"): return
		if paused: return stop("saved")
		var path := "user://saves/%s/science" % player
		var files := DirAccess.get_files_at(path)
		if files.size() != 1: return stop("one save")
		var after: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path.path_join(files[0])))
		if before != after: return stop("saved park matches paused park")
		print("SAVED ",before.Turn, " ", before.Account.Balance, " ", before.Campaign)
		if mode in ["queue", "aboard"]:
			var v = before.VisitorState
			if not client or v.Visitors.People.is_empty(): return stop("paying guest present")
			if mode == "queue" and v.Rides[0].Ride.Queue.is_empty(): return stop("still queued")
			if mode == "aboard" and not v.Visitors.People.any(func(p): return p.State == 20): return stop("still aboard")
			if not await follow_guest(before, "continuous"): return
		elif not client or not rider or not left: return stop("first ride through exit")
		if mode == "mission" and missions.Number != 1: return stop("mission 01")
		print("CAMPAIGN_REPLAY saved")
	elif mode == "resume":
		var path := "user://saves/%s/science" % player
		var files := DirAccess.get_files_at(path)
		if files.size() != 1: return stop("one named park")
		var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path.path_join(files[0])))
		var state: Dictionary = JSON.parse_string(loader.CapturePark())
		if state.Turn < saved.Turn or state.Turn > saved.Turn + 12: return stop("resumed turn")
		var visitors = loader.get_node("visitors")
		if not await until(func(): return visitors.GatesOpen, 180, "open gate restored"): return
		log_step("cold load", str(saved.Turn), visitors.Describe())
		shot("15_resumed")
		if saved.get("VisitorState"):
			var v = saved.VisitorState
			if v.Visitors.People.is_empty(): return stop("non-empty witness")
			if v.get("Research") and v.Research.Teams[0] != null:
				if not await finish_lake(visitors): return
			elif saved.Staff.any(func(p): return p.Duty != null and p.Duty.Learning == 10):
				if not await finish_training(): return
			elif v.Rides.any(func(r): return r.TypeId == 1110):
				if not await check_promotion(): return
			elif v.Rides.size() == 3 and gardener() != null and gardener().Ability == 10:
				if not await check_promotion(): return
			elif v.Rides.size() == 3:
				var missions = root.find_child("ParkMissions",true,false)
				if missions.Number != 1 or loader.OpenExpansions() != 1: return stop("mission 01 on reload")
				if not await until(func(): return "ride 2 " in visitors.Describe() and JSON.parse_string(loader.CapturePark()).VisitorState.Rides[1].Ride.Customers > v.Rides[1].Ride.Customers, 1300, "Robot passenger leaves"): return
				log_step("Robot exit", "one more customer", visitors.Describe())
				shot("16_robot_exit")
			if v.Rides.size() == 1 and (v.Visitors.People.any(func(p): return p.State == 20) or not v.Rides[0].Ride.Queue.is_empty()):
				if not await follow_guest(saved, "reloaded"): return
		print("CAMPAIGN_REPLAY resumed")
		if lab_run and not await research_lake(): return
		if train_run and not await train_gardener(): return
	else:
		print("CAMPAIGN_REPLAY fresh")
	if checkpoint_turn >= 0:
		if not await until(func(): return next_sample == SAMPLES.size(), 12000, "four samples"): return
		shot("17_thousand")
	quit(1 if failed else 0)

func pan(code: int, count: int):
	# Scale the held key to the fixed frame duration.
	count = maxi(1, roundi(count / (30.0 * root.get_process_delta_time())))
	log_step("pan", OS.get_keycode_string(code), str(count))
	root.warp_mouse(root.get_visible_rect().get_center())
	await frames(2)
	for down in [true,false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		Input.parse_input_event(event)
		await frames(count if down else 25)

func tile(point: Vector2i) -> bool:
	var target:Vector3 = loader.MapTileCentre(Vector2i(point.y,point.x)+loader.ParkShadeOrigin)
	var at := root.get_camera_3d().unproject_position(target)
	log_step("tile", str(point), str(at))
	if not Rect2(40,40,1840,910).has_point(at): return stop("tile visible " + str(point))
	await click(at)
	return true

# Compare the same named guest, not just the number of people on the ride.
func follow_guest(saved: Dictionary, branch: String) -> bool:
	var start = saved.VisitorState
	var queue = start.Rides[0].Ride.Queue
	var targets = start.Visitors.People.filter(func(p): return p.State == 20 if queue.is_empty() else p.Id == queue[0])
	if targets.is_empty(): return stop("named passenger")
	var first = targets[0]
	var last := -1
	var debt: int = first.Owed
	var aboard: bool = first.State == 20
	var t: int = saved.Turn
	for i in 5500:
		if loader.ParkTurn > t + 600: break
		if loader.ParkTurn == last:
			await frames(1)
			continue
		last = loader.ParkTurn
		var state = JSON.parse_string(loader.CapturePark()).VisitorState
		var ride = state.Rides[0].Ride
		var matching = state.Visitors.People.filter(func(p): return p.Id == first.Id)
		if matching.size() != 1: return stop("one named guest")
		var guest = matching[0]
		if guest.Id != first.Id or not guest.Paid: return stop("guest identity")
		if guest.State == 20:
			aboard = true
			debt = guest.Owed
		print("GUEST ", JSON.stringify([branch, last-t, guest.Id, guest.State, guest.Cash, guest.Spent, guest.Owed, ride.Queue, ride.Customers, ride.Takings, state.Visitors.Random, state.Rides[0].Script.Machine.ElapsedMilliseconds]))
		if guest.State == 19:
			if not aboard or debt <= 0 or guest.Owed != 0 or guest.Cash != first.Cash - debt or guest.Spent != first.Spent + debt or ride.Takings != start.Rides[0].Ride.Takings + debt or ride.Customers != start.Rides[0].Ride.Customers + 1:
				return stop("one exit and one charge")
			log_step(branch, "one charge and exit", str(debt))
			shot("16_" + branch)
			return true
		await frames(1)
	return stop("exit before deadline")

# Only the campaign run expands the starter park. Select in the live list,
# find the real queue stub in the saved layout and connect it with path clicks.
func choose_row(tree: Tree, row: TreeItem) -> bool:
	if not row: return stop("catalogue row")
	var at := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(row, 0).get_center()
	if not tree.get_global_rect().has_point(at): return stop("visible catalogue row")
	# A live hiring list can rebuild its TreeItems during the click.
	var label := row.get_text(0)
	var index := row.get_index()
	await click(at)
	if not is_instance_valid(tree): return stop("closed list for " + label)
	var selected := tree.get_selected()
	if is_instance_valid(row): return selected == row or stop("selection " + label)
	return (selected != null and selected.get_index() == index and selected.get_text(0) == label) or stop("refreshed selection " + label)

func another_ride(cursor, which: int, centre: Vector2i, path_y := 27) -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	var popup = control("ToolbarPopup").find_children("*", "Button", true, false)
	if not await use(popup[0], "catalogue"): return false
	await frames(8)
	var trees = root.find_children("*","Tree",true,false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("catalogue tree")
	var row = trees[0].get_root().get_child(which)
	log_step("catalogue row", str(which), row.get_text(0))
	if not await choose_row(trees[0], row): return false
	var buy = root.find_children("*","Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], "confirm ride"): return stop("purchase")
	var count: int = JSON.parse_string(loader.CapturePark()).Objects.size()
	if not await tile(centre): return false
	await frames(8)
	var objects = JSON.parse_string(loader.CapturePark()).Objects
	if objects.size() != count + 1: return stop("placed " + str(which))
	var placed = objects.back()
	log_step("new ride", str(centre), str(placed))
	if placed.Queue.is_empty(): return stop("queue stub")
	var x := int(placed.Queue[0].Y)
	for point in [Vector2i(x,path_y+1),Vector2i(x,path_y)]:
		if cursor.get("_tool")==5 and not await tile(point): return false
	if cursor.get("_tool")==6:
		var exit_tile: Vector2i = cursor.ExitPathEnd()
		var via := x + 3
		if exit_tile.x-4 < 35: via = exit_tile.y
		for point in [Vector2i(via,exit_tile.x-4), Vector2i(via,path_y)]:
			if cursor.get("_tool")==6 and not await tile(point): return false
	shot("ride_" + str(which))
	return cursor.get("_tool")==0 or stop("connect ride " + str(which))

func grow_park(cursor) -> bool:
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for point in [Vector2i(42,27),Vector2i(47,27)]:
		if not await tile(point): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	if not await another_ride(cursor, 1, Vector2i(48,35)): return false
	if not await another_ride(cursor, 3, Vector2i(42,35)): return false
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "hire"): return false
	if not await use(control("Mechanic"), "mechanic"): return false
	var candidates = control("Candidates")
	if not await choose_row(candidates, candidates.get_root().get_first_child()): return false
	if not await use(control("Hire"), "hire mechanic"): return false
	if not await tile(Vector2i(50,27)): return false
	if JSON.parse_string(loader.CapturePark()).Staff.is_empty(): return stop("mechanic placed")
	shot("mechanic")
	return true

func room_front(training: bool) -> Vector2i:
	return Vector2i(54 if training else 51,27)

func room_and_hire(training: bool, trainee := "Gardener") -> bool:
	var front := room_front(training)
	var room := "training" if training else "research"
	var job := trainee if training else "Researcher"
	await frames(220)
	shot("18_lake")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0], "catalogue"): return false
	await frames(10)
	var tabs = root.find_children("Facilities","Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == "Facilities")
	if tabs.is_empty() or not await use(tabs[0], "facilities"): return stop("facilities tab")
	await frames(6)
	shot("19_facilities")
	var trees = root.find_children("*","Tree",true,false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("facilities tree")
	var rows = trees[0].get_root().get_children()
	for row in rows: print("FACILITY ",row.get_text(0))
	var rooms = rows.filter(func(r): return room in r.get_text(0).to_lower())
	if rooms.size() != 1: return stop(room + " room listed")
	if not await choose_row(trees[0], rooms[0]): return false
	var buy = root.find_children("*","Control",true,false).filter(func(b): return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], room): return stop("confirm " + room)
	if not await tile(front - Vector2i(0,2)): return false
	await frames(30)
	shot("20_" + room)
	var visitors = loader.get_node("visitors")
	log_step(room, "access", visitors.Describe())
	if training and not loader.HasTrainingRoom(): return stop("training room")
	if not training and (not loader.HasResearchRoom() or "labs 0 " in visitors.Describe()): return stop("lab on path")
	return await hire_at(job,front)

func hire_at(job: String, front: Vector2i) -> bool:
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "hire"): return false
	if not await use(control(job), job): return false
	var candidates = control("Candidates")
	if not await until(func(): return candidates.get_root() != null and candidates.get_root().get_first_child() != null, 4600, "candidate for "+job): return false
	if not await choose_row(candidates, candidates.get_root().get_first_child()): return false
	if not await use(control("Hire"), "hire " + job): return false
	return await tile(front)

func research_lake() -> bool:
	if not await room_and_hire(false): return false
	if not await start_first_project(): return false
	var visitors = loader.get_node("visitors")
	if not await save_checkpoint("B"): return false
	return await finish_lake(visitors)

func start_first_project() -> bool:
	var visitors = loader.get_node("visitors")
	if not await until(func(): return "Researcher:Working" in visitors.Describe(), 1800, "staff at bench"): return false
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "laboratory"): return false
	if not await use(control("ResearchStart"), "start"): return false
	var projects: Tree = control("ResearchProjects")
	if not projects: return stop("project list")
	var lake = projects.get_root().get_first_child()
	log_step("lake", "research 100", lake.get_text(0) + " " + lake.get_text(4))
	shot("21_project")
	if not await choose_row(projects, lake): return false
	if not await use(control("ResearchConfirm"), "confirm project"): return false
	shot("22_research")
	if not await use(control("ResearchDone"), "leave lab"): return false
	return await until(func(): return visitors.ProjectPercent(0) >= 20, 2000, "research in progress")

func save_checkpoint(suffix: String) -> bool:
	await key(KEY_ESCAPE)
	# A focused World tool can consume the first Escape before the pause menu.
	if not paused and not label_button(["Save", "Sauvegarder"]): await key(KEY_ESCAPE)
	if not await use(label_button(["Save", "Sauvegarder"]), "save"): return false
	await frames(8)
	var field: LineEdit = control("SaveName")
	if not await use(field, "save name"): return false
	await key(KEY_END)
	await key(suffix.unicode_at(0), suffix.unicode_at(0))
	var path := "user://saves/%s/%s/%s.otpsave" % [player, loader.CurrentLevel, field.text]
	if FileAccess.file_exists(path): return stop("unused save slot")
	var before = JSON.parse_string(loader.CapturePark())
	if not await use(control("Okay"), "save checkpoint"): return false
	if paused or not FileAccess.file_exists(path): return stop("park checkpoint")
	var on_disk = JSON.parse_string(FileAccess.get_file_as_string(path))
	if on_disk != before:
		for k in before:
			if before[k] != on_disk.get(k):
				print("CHECKPOINT DIFFERENCE ",k)
				var f := FileAccess.open(out.path_join("before.json"),FileAccess.WRITE)
				f.store_string(JSON.stringify(before))
				f.close()
				break
		return stop("checkpoint changed")
	log_step("checkpoint", suffix, path)
	return true

func finish_lake(visitors: Node) -> bool:
	log_step("lake progress", "partial", "%s%% paid %s" % [visitors.ProjectPercent(0),visitors.ResearchPaid])
	if not await until(func(): return visitors.ResearchDone(1703), 6000, "drainage research complete"): return false
	var research = JSON.parse_string(loader.CapturePark()).VisitorState.Research
	log_step("research cost", "100 including unpaid fraction", str(research))
	if absf(research.Paid + research.Owed - 100.0) > 0.001: return stop("research charged once")
	shot("23_researched")
	print("CAMPAIGN_REPLAY research complete")
	return true

func gardener():
	for employee in JSON.parse_string(loader.CapturePark()).Staff:
		if employee.Role == "Gardener": return employee
	return null

func choose_drainage() -> bool:
	var options = root.find_children("*", "OptionButton", true, false).filter(func(o):
		return o.is_visible_in_tree() and o.item_count > 0 and o.get_item_id(0) == 10 and not o.disabled)
	if options.size() != 1: return stop("one eligible gardener")
	if not await use(options[0], "ability"): return false
	var popup: PopupMenu = options[0].get_popup()
	if not popup.visible: return stop("ability menu")
	shot("25_ability")
	var at := Vector2(popup.position) + Vector2(popup.size.x / 2.0, popup.size.y / (2.0 * popup.item_count))
	log_step("ability menu", popup.get_item_text(0), str(at))
	await click(at)
	await frames(5)
	return gardener().Duty.Learning == 10 or stop("learning drainage")

func train_gardener() -> bool:
	if not loader.get_node("visitors").ResearchDone(1703): return stop("drainage project")
	if not await room_and_hire(true): return false
	await frames(15)
	var worker = gardener()
	log_step("gardener", "experience >= 10000", str(worker))
	if not worker or worker.Duty.Experience < 10000: return stop("qualified gardener")
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[2], "training"): return false
	await frames(10)
	shot("24_training")
	if not await choose_drainage(): return false
	if not await until(func(): return gardener().Duty.TrainingProgress >= 100, 1600, "started training"): return false
	var cancel = root.find_children("CancelTraining", "BaseButton", true, false).filter(func(b): return b.is_visible_in_tree() and not b.disabled)
	if cancel.size() != 1 or not await use(cancel[0], "cancel course"): return stop("cancel training")
	if gardener().Duty.Learning != 0 or gardener().Duty.TrainingProgress != 0 or gardener().Ability != 0: return stop("training cleared")
	await frames(10)
	if not await choose_drainage(): return false
	await key(KEY_ESCAPE)
	if not await until(func(): return gardener().Duty.TrainingProgress >= 600, 1600, "training in progress"): return false
	if not await save_checkpoint("C"): return false
	return await finish_training()

func finish_training() -> bool:
	var worker = gardener()
	var duty = worker.Duty
	log_step("training", "partial", str(duty.TrainingProgress))
	if duty.Learning != 10 or duty.TrainingProgress <= 0 or worker.Ability != 0: return stop("partial drainage")
	if not await until(func(): return gardener().Ability == 10, 1600, "drainage acquired"): return false
	var after = gardener()
	var xp := mini(100000, int((duty.Experience + 5000) * (100 + duty.TrainingBonus) / 100))
	if after.Duty.Experience != xp or after.Duty.Learning != 0 or after.Duty.TrainingProgress != 0: return stop("training awarded once")
	log_step("drainage", "ability 10", str(after))
	print("CAMPAIGN_REPLAY training complete")
	var missions = root.find_child("ParkMissions",true,false)
	if not await until(func(): return missions.AwaitingStart, 800, "ready to drain"): return false
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return false
	shot("26_drain")
	if not await use(control("mission_activate"), "drain lake"): return false
	if not await until(func(): return missions.Number == 2, 1800, "mission 02"): return false
	await frames(60)
	shot("27_promote")
	if loader.OpenExpansions() != 2 or loader.ObstacleState(1703) != "solved": return stop("lake and second expansion")
	log_step("mission 02", "expansion", str(loader.OpenExpansions()))
	print("CAMPAIGN_REPLAY lake cleared")
	if not await save_checkpoint("D"): return false
	return await check_promotion()

func check_promotion() -> bool:
	var missions = root.find_child("ParkMissions",true,false)
	if not await until(func(): return missions.Number == 2 and loader.OpenExpansions() == 2, 300, "second expansion restored"): return false
	if not loader.get_node("visitors").ResearchDone(1703) or gardener().Ability != 10: return stop("qualification and project")
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "promotion"): return false
	await frames(8)
	shot("28_promotion")
	if control("mission_activate") or missions.PromotionLevel != 0: return stop("promotion still required")
	print("CAMPAIGN_REPLAY promotion required")
	return true

func scroll_to_challenge(tree: Tree, selected: TreeItem):
	for i in 48:
		var rect := tree.get_item_area_rect(selected, 0)
		if rect.end.y < tree.size.y - 5: break
		var point := tree.get_global_rect().get_center()
		var move := InputEventMouseMotion.new()
		move.position = point
		root.push_input(move,true)
		for down in [true,false]:
			var wheel := InputEventMouseButton.new()
			wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
			wheel.position = point
			wheel.pressed = down
			root.push_input(wheel,true)
			await frames(2)

func take_offer(m,id:int,title:String) -> bool:
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return false
	if not await use(control("mission_challenges"), "challenges"): return false
	var tree: Tree = control("mission_offers")
	if tree == null: return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		print("OFFER ",row.get_text(0)," / ",row.get_text(1))
		if row.get_text(1) in ["Offered","Proposé"] and title in row.get_text(0).to_lower(): selected = row
	shot("31_offers")
	if not selected: return stop("challenge row")
	await scroll_to_challenge(tree, selected)
	shot("31_scrolled")
	var position := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,0).get_center()
	if not tree.get_global_rect().has_point(position): return stop("visible challenge")
	await click(position)
	shot("32_review")
	if not await use(control("mission_accept"), "accept challenge"): return false
	if m.ChallengeStage(id) not in [2,3]: return stop("challenge accepted")
	if not await use(control("mission_dismiss"),"dismiss"): return false
	return true
