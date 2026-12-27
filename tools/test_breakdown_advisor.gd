# Same UI route as test_campaign_replay. Keep the first Bellows running with no
# mechanics. No changes to wear, speed, script variables, save or staff state.
# --script res://tools/test_breakdown_advisor.gd -- queue Astra <empty capture dir>
extends "res://tools/test_campaign_replay.gd"

func use(node: Control, name: String) -> bool:
	if not await super.use(node, name): return false
	if name != "open park": return true
	await key(KEY_ESCAPE)
	var visitors = loader.get_node("visitors")
	var start: int = loader.ParkTurn
	var last_sample := -1
	var previous := 0
	var warned := false
	var announced := false
	for i in 65000:
		await frames(1)
		if loader.ParkTurn - start > 24000: break
		var advisor := loader.get_node_or_null("AdvisorDialogue") as CanvasLayer
		var voice: AudioStreamPlayer = advisor.get_node("Voice") if advisor else null
		var current: int = voice.get_meta("speech", 0) if advisor and advisor.visible else 0
		if current != previous and current in [191,196]:
			var data = JSON.parse_string(loader.CapturePark())
			var entry = data.VisitorState.Rides[0]
			var ride = entry.Ride
			log_step("breakdown", "SP_%04d" % current, str([ride.Condition, ride.Life, entry.Status, ride.Customers]))
			if not data.Staff.is_empty() or entry.TypeId != 1100 or ride.Customers <= 0:
				return stop("one working Bellows and no staff")
			if current == 191:
				if warned or int(ride.Condition) >= 10: return stop("single imminent warning")
				warned = true
			else:
				if announced or int(ride.Life) == 0 or entry.Status != 2:
					return stop("first breakdown after VAR_BROKEN with nonzero life")
				announced = true
			if not await until(func(): return voice.playing and advisor.visible, 120, "repair advice voice"): return false
			await frames(3)
			shot("wear_%04d" % current)
		if announced and not advisor.visible and not voice.playing:
			if failed: return stop("capture")
			print("TEST PASS first breakdown with no mechanic, imminent crossing observed=", warned)
			quit(0)
			return false
		if announced and not advisor.visible: OS.delay_msec(10)
		previous = current
		if loader.ParkTurn >> 9 != last_sample:
			last_sample = loader.ParkTurn >> 9
			var s = JSON.parse_string(loader.CapturePark()).VisitorState.Rides[0]
			log_step("wear", "natural deterioration", str([s.Ride.Condition, s.Status, s.Ride.Customers]))
	return stop("no spoken breakdown within 24000 turns, " + visitors.Describe())
