# Science, fresh profile. --script res://tools/test_mechanic_advisor.gd -- queue Astra <empty capture dir>
# UI construction and recruitment. The only fixture edit replaces the elapsed
# cross-park counter in memory. Never writes a modified checkpoint to disk.
extends "res://tools/test_park_advisor.gd"

func use(node: Control, name: String) -> bool:
	if name != "park": return await super.use(node, name)
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for point in [Vector2i(42,27), Vector2i(47,27)]:
		if not await tile(point): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	if not await another_ride(cursor, 1, Vector2i(48,35)): return false
	# Cover at least one full scan after the 30-day staff buffer has elapsed.
	var end_turn := maxi(692, loader.ParkTurn) + 291
	while loader.ParkTurn < end_turn:
		if frame > 9000: return stop("park advances behind closed gates")
		if active(20) or active(21) or active(22): return stop("premature warning")
		await frames(1)
	var raw: String = loader.CapturePark()
	var early: Dictionary = JSON.parse_string(raw)
	if early.Objects.size() != 2 or not early.Staff.is_empty() or early.LastStaffHireTicks != 0:
		return stop("two rides and no hires")
	if int(early.FirstHourTime) != (int(early.Turn) >> 2) or early.FirstHourTime >= 7200:
		return stop("fresh cross-park clock")
	if not mechanic_history(early).is_empty(): return stop("no warning before FirstHour.Minutes")
	var field := '"FirstHourTime": %d' % int(early.FirstHourTime)
	if raw.count(field) != 1: return stop("one global timestamp")
	loader.LoadPark(raw.replace(field, '"FirstHourTime": 7200'))
	var restored: Dictionary = JSON.parse_string(loader.CapturePark())
	if restored.Turn != early.Turn or restored.FirstHourTime != 7200:
		return stop("load restored both clocks")
	if not await check_advice(20, "09_understaffed"): return false
	var spoken := mechanic_history(JSON.parse_string(loader.CapturePark()))
	if spoken.size() != 1 or spoken[0].History.PresentationCount10 != 1:
		return stop("one automatic reminder")
	if not await hire_at("Mechanic", Vector2i(47,25)): return false
	var hired: Dictionary = JSON.parse_string(loader.CapturePark())
	if hired.Staff.size() != 1 or hired.Staff[0].Role != "Mechanic" or hired.LastStaffHireTicks <= 0:
		return stop("real hire records park date")
	end_turn = loader.ParkTurn + 1500
	while loader.ParkTurn < end_turn:
		if frame > 21000: return stop("cooldown advances")
		if active(20) or active(21) or active(22): return stop("staffing restored")
		await frames(1)
	var after: Dictionary = JSON.parse_string(loader.CapturePark())
	if mechanic_history(after) != spoken or after.LastStaffHireTicks != hired.LastStaffHireTicks:
		return stop("no repeat, no change to hire date")
	shot("10_staffed")
	print("TEST PASS Inc two rides, SP_0020, one mechanic and no repeat")
	quit(1 if failed else 0)
	return false

func mechanic_history(data: Dictionary) -> Array:
	var advisor = data.VisitorState.get("Advisor", {})
	return advisor.get("Presented", []).filter(func(p): return p.ResponseId == 7)
