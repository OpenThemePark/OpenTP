# Science, fresh campaign. --script res://tools/test_staffing_advisor.gd -- queue Astra <empty capture dir>
# The first guard outnumbers the rides until the player builds Bellows.
extends "res://tools/test_park_advisor.gd"

var guard_stamp := -1

func use(node: Control, name: String) -> bool:
	if name == "attractions" and guard_stamp < 0:
		if not await hire_at("Guard", Vector2i(47,25)): return false
		var data = JSON.parse_string(loader.CapturePark())
		if data.GateOpenRequested or not data.Objects.is_empty() or data.Staff.size() != 1 or data.Staff[0].Role != "Guard":
			return stop("one guard, no rides, closed gates")
		if not await check_advice(308, "05_guard"): return false
		var messages := staffing_history()
		if messages.size() != 1 or messages[0].History.PresentationCount10 != 1:
			return stop("one automatic staffing warning")
		guard_stamp = int(messages[0].Turn)
		if guard_stamp % 290 != 127: return stop("guard descriptor in slot 127")
	if name != "park": return await super.use(node, name)

	# The inherited player just connected the first ride. The closed
	# gate can trigger SP_0001. Only a repeat for the guard is forbidden.
	var built = JSON.parse_string(loader.CapturePark())
	if guard_stamp < 0 or built.Objects.size() != 1 or built.Objects[0].TypeId != 1100:
		return stop("Bellows built after hiring")
	var limit := frame + 5500
	while loader.ParkTurn < guard_stamp + 1500:
		if frame > limit: return stop("park advances during cooldown")
		if active(308) or active(309): return stop("guard no longer outnumbers rides")
		await frames(1)
	var after := staffing_history()
	if after.size() != 1 or int(after[0].Turn) != guard_stamp or after[0].History.PresentationCount10 != 1:
		return stop("no repeat after building a ride")
	shot("09_staff_balanced")
	print("TEST PASS Inc SP_0308 at ", guard_stamp, " no repeat after Bellows at ", loader.ParkTurn)
	quit(1 if failed else 0)
	return false

func staffing_history() -> Array:
	var advisor = JSON.parse_string(loader.CapturePark()).VisitorState.get("Advisor", {})
	return advisor.get("Presented", []).filter(func(p): return p.ResponseId == 107)
