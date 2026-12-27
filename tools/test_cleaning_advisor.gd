# Water, Inc-Q, challenge 9 already rewarded. Use an isolated profile containing
# this named save and its Science travel companion. All actions use player input.
# --script res://tools/test_cleaning_advisor.gd -- <empty capture dir>
extends "res://tools/test_polar_resume.gd"

func play_expanded(m, park):
	var visitors := loader.get_node("visitors")
	if park.Turn != 6472 or not park.GateOpenRequested or park.Paths.size() != 50:
		return stop("Water Inc-Q, open with 50 path cells")
	if park.VisitorState.Visitors.Litter.size() != 5 or park.Staff.any(func(s): return s.Role == "Handyman"):
		return stop("five littered cells and no handyman before the first automatic scan")
	if not await until(func(): return m.Number == 4, 120, "mission 04 restored"): return
	if m.ChallengeStage(9) != 4 or m.GoldenTickets != 3: return stop("drink sales already rewarded")
	var seen := false
	var voice_started := false
	var deadline := Time.get_ticks_msec() + 45000
	while Time.get_ticks_msec() < deadline:
		await frames(1)
		if control("mission_dismiss"):
			if not await use(control("mission_dismiss"), "dismiss briefing"): return
		var advisor := loader.get_node_or_null("AdvisorDialogue") as CanvasLayer
		var voice := advisor.get_node("Voice") as AudioStreamPlayer if advisor else null
		if not advisor or not advisor.visible:
			if seen and voice and voice.playing: OS.delay_msec(10)
			if voice_started and (not voice or not voice.playing): break
			if not seen and loader.ParkTurn - park.Turn > 1000: return stop("missing cleaning advice " + visitors.Describe())
			continue
		var speech := int(voice.get_meta("speech", -1))
		if not seen and speech != 23: continue
		if speech != 23: return stop("interrupted cleaning advice")
		if not seen:
			var sender := loader.get_node_or_null("WindowSpeech") as AudioStreamPlayer
			if loader.get_node_or_null("ChallengeSender") or (sender and sender.playing):
				return stop("a challenge owns the speech channel")
			if not advisor.find_child("advisor_MD2", true, false) or visitors.Closed or visitors.LitterCount < 1:
				return stop("real visible advisor with litter in an open park")
			log_step("cleaning", "SP_0023", visitors.Describe())
			seen = true
		if voice.playing and not voice_started:
			voice_started = true
			shot("01_cleaning_advice")
	if not voice_started or Time.get_ticks_msec() >= deadline: return stop("cleaning voice and natural exit")

	# Same pan and placement as the existing Q → R UI replay.
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_D, 9)
	await pan(KEY_Z, 5)
	await pan(KEY_Q, 7)
	await pan(KEY_S, 5)
	if not await hire_at("Handyman", Vector2i(47,25)): return
	await frames(12)
	var now = JSON.parse_string(loader.CapturePark())
	if now.Staff.filter(func(s): return s.Role == "Handyman").size() != 1:
		return stop("cleaner hired through the agency")
	shot("02_handyman")
	# Cross the second repeat threshold (300 four-turn units) and a full 290-entry scan.
	var until_turn := int(loader.ParkTurn) + 1500
	var limit := frame + 5000
	while loader.ParkTurn < until_turn:
		await frames(1)
		if frame > limit: return stop("park advancing after hiring")
		var dialogue := loader.get_node_or_null("AdvisorDialogue") as CanvasLayer
		if dialogue and dialogue.visible and int(dialogue.get_node("Voice").get_meta("speech", 0)) in range(23,29):
			return stop("repeated no-handyman advice after hire")
	if failed: return stop("capture")
	log_step("cleaning", "one handyman and no repeat", visitors.Describe())
	print("TEST PASS autonomous Inc cleaning advice SP_0023 and no repeat after hiring")
	quit(0)
