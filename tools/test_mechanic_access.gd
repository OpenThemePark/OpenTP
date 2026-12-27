# Godot .NET, virtual X11, --fixed-fps 10 --disable-render-loop
# --script res://tools/test_mechanic_access.gd -- queue Astra <empty screenshot directory>
# Fresh Inc profile, classic object menu. Only UI input changes the park.
# Reuse the starter Bellows, admission and first queue of test_campaign_replay.
# For a short retry copy just save L into an isolated Astra/science profile,
# then use -- resume Astra <empty screenshot directory>. L predates the breakdown.
extends "res://tools/test_science_promotion.gd"

# Science local (x, y). The saved tile is (y + 4, x).
const ISLAND := Vector2i(43, 27)
const ACCESS := Vector2i(54, 28)
const ZONE_MIN := Vector2i(42, 26)
const SHORT_ZONE := Vector2i(48, 28)
const FULL_ZONE := Vector2i(58, 37)
const GOING := 2
const WORKING := 3

var attraction: Node3D
var machine: Node
var mechanic_name: String
var ride_id: int

func park_data() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func local_cell(point: Dictionary) -> Vector2i:
	return Vector2i(int(point.X) >> 16, int(point.Y) >> 16)

func trace(stage: String, data: Dictionary):
	var ride = data.VisitorState.Rides[0].Ride
	var member = data.Staff[0]
	var duty = member.Duty
	print("B04 ", JSON.stringify({"stage":stage, "turn":data.Turn, "cash":loader.ParkBalance,
		"mechanic":member.Name, "zone":[member.PatrolPosition, member.PatrolSize],
		"position":str(local_cell(duty.Walker.Position)), "destination":str(local_cell(duty.Walker.Destination)),
		"state":duty.State, "reserved":duty.RideId, "timer":duty.Timer, "ride":ride.Id,
		"called":ride.get("MechanicRequested", false), "condition":ride.Condition, "life":ride.Life,
		"breakstat":machine.GetVar("VAR_BREAKSTAT", -1), "broken":machine.GetVar("VAR_BROKEN", -1),
		"status":loader.GetRideStatus(attraction), "customers":ride.Customers, "takings":ride.Takings}))

func stroke_between(x1: int, x2: int) -> bool:
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for x in [x1, x2]:
		if not await tile(Vector2i(x, 27)): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	var paths: Array = park_data().Paths
	for x in range(42, 48):
		var placed := paths.any(func(p): return p.X == 31 and p.Y == x)
		if placed != (x <= 44 or x == 47 or x2 == 47): return stop("path at x=%d for stroke %d" % [x, x2])
	return true

func assign_zone(corner: Vector2i, picture: String) -> bool:
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[1], "roster"): return false
	if not await use(control("Mechanic"), "mechanics"): return false
	await frames(8)
	var roster: Tree = control("Staff")
	if not roster or not roster.get_root(): return stop("mechanic roster")
	if not await choose_row(roster, roster.get_root().get_first_child()): return false
	if not await use(control("SetPatrol"), "edit patrol"): return false
	await frames(8)
	if not await tile(ZONE_MIN): return false
	var target: Vector3 = loader.MapTileCentre(Vector2i(corner.y, corner.x) + loader.ParkShadeOrigin)
	var point := root.get_camera_3d().unproject_position(target)
	root.warp_mouse(point)
	var move := InputEventMouseMotion.new()
	move.position = point
	move.global_position = point
	root.push_input(move, true)
	await frames(3)
	shot(picture)
	if not await tile(corner): return false
	await frames(5)
	var member = park_data().Staff[0]
	if member.Name != mechanic_name or not member.PatrolPosition or not member.PatrolSize: return stop("patrol recorded")
	if member.PatrolPosition.X != ZONE_MIN.y + 4 or member.PatrolPosition.Y != ZONE_MIN.x: return stop("first patrol corner")
	if member.PatrolSize.X != corner.y - ZONE_MIN.y + 1 or member.PatrolSize.Y != corner.x - ZONE_MIN.x + 1:
		return stop("both patrol corners included")
	return true

# 005da3d0 checks the zone (0062c6b0 -> 006256a0) before requesting a route.
# On refusal 005da537 calls 00609f70. Native +5d8 can still identify a candidate.
# Duty.RideId here is the OpenTPI reservation, not the native candidate field.
# One attraction avoids any assumptions about precedence between candidates.
func refused(stage: String, disconnected: bool) -> bool:
	var began: int = loader.ParkTurn
	var previous := -1
	var idle := 0
	var walking := false
	var initial: float = park_data().VisitorState.Rides[0].Ride.Condition
	for i in 1500:
		await frames(1)
		if previous == loader.ParkTurn: continue
		previous = loader.ParkTurn
		var data := park_data()
		var duty = data.Staff[0].Duty
		var ride = data.VisitorState.Rides[0].Ride
		if duty.State == 0: idle += 1
		if duty.State == 1: walking = true
		var pos := local_cell(duty.Walker.Position)
		if disconnected and (pos.y != 27 or pos.x < 42 or pos.x > 44):
			trace(stage, data)
			return stop("no crossing the two missing path tiles")
		if duty.RideId != 0 or duty.State >= GOING or not ride.get("MechanicRequested", false) or ride.Condition > initial:
			trace(stage, data)
			return stop(stage + " keeps the call pending without service")
		# Observe multiple returns to job selection, not just a long walk.
		if data.Turn - began >= 160 and idle >= 2 and walking:
			trace(stage, data)
			shot(stage)
			return true
	return stop(stage + " did not exercise another job search")

func wait_for_breakdown() -> bool:
	# 005e4790 / 005e25b0: Bellows wears only on loaded cycles. The script
	# acknowledges VAR_BREAKSTAT with VAR_BROKEN before the hoarding appears.
	var began: int = loader.ParkTurn
	var checkpoint := mode == "resume"
	for i in 2400:
		var data := park_data()
		var ride = data.VisitorState.Rides[0].Ride
		if i % 100 == 0: trace("wear", data)
		if not ride.get("MechanicRequested", false) or data.Staff[0].Duty.RideId != 0: return stop("outside patrol until breakdown")
		# The inherited resume harness dispatches follow_guest for a non-empty
		# queue or a guest on board. Save during a loaded cycle.
		if not checkpoint and ride.Condition < 25 and ride.Condition >= 1 and data.VisitorState.Visitors.People.any(func(p): return p.State == 20):
			trace("before_breakdown", data)
			if not await save_checkpoint("L"): return false
			checkpoint = true
		if loader.GetRideStatus(attraction) == 2:
			trace("broken", data)
			if int(ride.Condition) != 0 or int(ride.Life) <= 0 or ride.Customers < 1: return stop("wear-induced repairable breakdown")
			if machine.GetVar("VAR_BREAKSTAT", -1) != 1 or machine.GetVar("VAR_BROKEN", -1) != 1: return stop("Bellows acknowledges breakdown")
			shot("25_broken")
			return true
		if loader.ParkTurn - began >= 9000: break
		await frames(10)
	return stop("natural Bellows breakdown")

func service(broken: Dictionary) -> bool:
	var saw_trip := false
	var saw_work := false
	var previous := -1
	var timer := -1
	var last_state := -1
	var last_sample := -100
	for i in 2500:
		await frames(1)
		if previous == loader.ParkTurn: continue
		previous = loader.ParkTurn
		var data := park_data()
		var member = data.Staff[0]
		var duty = member.Duty
		var ride = data.VisitorState.Rides[0].Ride
		if member.Name != mechanic_name or data.Staff.size() != 1 or ride.Id != ride_id: return stop("same employee and ride")
		# JSON numbers are floats. Array membership tests also compare types.
		var state := int(duty.State)
		if state != last_state or previous - last_sample >= 40:
			trace("dispatch", data)
			last_sample = previous
			last_state = state
		if state == GOING or state == WORKING:
			if duty.RideId != ride_id or local_cell(duty.Walker.Destination) != ACCESS: return stop("one reservation at Bellows queue back")
			if not ride.get("MechanicRequested", false) or ride.Condition != broken.Condition: return stop("no early repair")
			if state == GOING:
				if saw_work: return stop("no second dispatch")
				if not saw_trip: trace("going", data)
				saw_trip = true
			else:
				if not saw_trip or duty.Timer <= 0 or (saw_work and duty.Timer >= timer): return stop("single decreasing repair timer")
				timer = int(duty.Timer)
				if not saw_work:
					trace("working", data)
					shot("27_working")
					saw_work = true
					if not await save_checkpoint("M"): return false
		elif saw_work:
			trace("reopened", data)
			# 005e2910 restores condition, not the lifetime lost to wear.
			if duty.RideId != 0 or ride.get("MechanicRequested", false) or ride.Condition != 100 or ride.Life != broken.Life:
				return stop("one completed repair, call released and life unchanged")
			if loader.GetRideStatus(attraction) != 0: return stop("automatic reopening")
			for flag in ["VAR_RIDECLOSED", "VAR_BROKEN", "VAR_BREAKSTAT"]:
				if machine.GetVar(flag, -1) != 0: return stop("cleared " + flag)
			shot("28_reopened")
			return true
	trace("service_timeout", park_data())
	return stop("travel and repair after patrol correction")

func follow_guest(saved: Dictionary, branch: String) -> bool:
	if saved.Objects.size() != 1 or saved.Objects[0].TypeId != 1100: return stop("one Bellows")
	var back = saved.Objects[0].Queue[-1]
	if Vector2i(back.Y, back.X - 4) != ACCESS: return stop("expected queue access")
	ride_id = int(saved.VisitorState.Rides[0].Ride.Id)
	# Same marker as LevelLoader.PlacedAttractions; the sole saved object
	# already supplies the type. Some catalogue clones lack dbg_sam_id.
	for node in loader.find_children("*", "Node3D", true, false):
		if node.has_meta("footprint") and node.find_child("*_rse", false, false):
			if attraction: return stop("one placed ride with a script")
			attraction = node
	if not attraction: return stop("placed Bellows")
	for child in attraction.get_children():
		if child.name.ends_with("_rse"): machine = child
	if not machine: return stop("Bellows script")
	if mode == "resume" and branch == "reloaded":
		if saved.Staff.size() != 1 or saved.Staff[0].Role != "Mechanic": return stop("save L roster")
		var worker = saved.Staff[0]
		if not worker.PatrolSize or worker.PatrolSize.X != 3 or worker.PatrolSize.Y != 7 or worker.Duty.RideId != 0:
			return stop("save L restricted patrol")
		mechanic_name = worker.Name
		trace("resumed_before_breakdown", park_data())
		for i in 4: await key(KEY_DOWN)
		await pan(KEY_Z, 4)
		await pan(KEY_Z, 5)
		await pan(KEY_D, 3)
	elif mode == "queue" and branch == "continuous":
		if not saved.Staff.is_empty(): return stop("no employees yet")
		# 005d7b60: mode 0 cannot walk from a normal path onto the grass gap.
		if not await stroke_between(42, 44): return false
		if not await hire_at("Mechanic", ISLAND): return false
		var roster: Array = park_data().Staff
		if roster.size() != 1 or roster[0].Role != "Mechanic": return stop("one mechanic hired on the isolated path")
		mechanic_name = roster[0].Name
		if not await assign_zone(FULL_ZONE, "20_covered"): return false
		if not await dispatch_engineer(0, 54): return false
		if not await refused("21_disconnected", true): return false
		if not await assign_zone(SHORT_ZONE, "22_restricted"): return false
		if not await stroke_between(44, 47): return false
		if not await refused("23_outside_patrol", false): return false
	else:
		return stop("run with queue and an unused profile or resume from save L")
	if not await wait_for_breakdown(): return false
	var broken: Dictionary = park_data().VisitorState.Rides[0].Ride
	if not await assign_zone(FULL_ZONE, "26_restored"): return false
	if not await service(broken): return false
	var reopened: Dictionary = park_data().VisitorState.Rides[0].Ride
	for i in 700:
		await frames(5)
		var data := park_data()
		var ride = data.VisitorState.Rides[0].Ride
		if data.Staff[0].Duty.RideId != 0 or ride.get("MechanicRequested", false): return stop("no duplicate repair")
		if ride.Customers > reopened.Customers and ride.Takings > reopened.Takings:
			trace("paid_after_reopening", data)
			shot("29_operating")
			if mode == "resume":
				print("B04_RESUME_OK restricted patrol, breakdown, repair, reopening and new paying guest")
			else:
				print("B04_OK disconnected, outside patrol, breakdown, repair, reopening and new paying guest")
			return true
	return stop("paid ride after reopening")
