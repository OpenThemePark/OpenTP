# Fresh campaign, real UI, no CallAdvisor, data overrides or debug visitors.
# --script res://tools/test_park_advisor.gd -- queue Astra <empty capture dir>
extends "res://tools/test_campaign_replay.gd"

func active(speech: int) -> bool:
	var advisor := loader.get_node_or_null("AdvisorDialogue") as CanvasLayer
	if not advisor or not advisor.visible: return false
	var voice := advisor.get_node("Voice") as AudioStreamPlayer
	return voice.get_meta("speech", -1) == speech

func check_advice(speech: int, step: String) -> bool:
	var visitors := loader.get_node("visitors")
	var start: int = loader.ParkTurn
	while not active(speech):
		if loader.ParkTurn - start > 1000 or frame > 15000:
			return stop("missing %s SP_%04d, %s" % [step, speech, visitors.Describe()])
		await frames(1)
	var advisor := loader.get_node("AdvisorDialogue") as CanvasLayer
	var voice := advisor.get_node("Voice") as AudioStreamPlayer
	var mesh := advisor.find_child("advisor_MD2", true, false) as MeshInstance3D
	if not mesh or voice.playing: return stop("visible model before the deferred voice")
	if speech == 1 and (not visitors.Closed or "Admitted=" not in visitors.Describe()):
		return stop("visitors waiting in state 3 with closed gates")
	var sender := loader.get_node_or_null("WindowSpeech") as AudioStreamPlayer
	if (sender and sender.playing) or loader.get_node_or_null("ChallengeSender"):
		return stop("exclusive speech channel")
	log_step(step, "SP_%04d" % speech, visitors.Describe())
	if not await until(func(): return voice.playing and active(speech), 120, "deferred voice"): return false
	await frames(3)
	shot(step + "_speaking")
	# Audio uses the system mixer clock even with --fixed-fps and Dummy.
	var deadline := Time.get_ticks_msec() + int(voice.stream.get_length() * 1000) + 15000
	while advisor.visible or voice.playing:
		if Time.get_ticks_msec() > deadline: return stop("automatic exit " + step)
		if voice.get_meta("speech", -1) != speech: return stop("interrupted " + step)
		await frames(1)
		if not advisor.visible and voice.playing: OS.delay_msec(10)
	shot(step + "_gone")
	log_step(step, "idle", visitors.Describe())
	return true

func use(node: Control, name: String) -> bool:
	# The base replay has completed Bellows, its queue and exit. Leave the gate
	# closed for the regular automatic scan, then use the real park info dialog.
	if name == "park":
		if not await check_advice(1, "09_waiting"): return false
	if not await super.use(node, name): return false
	if name != "open park": return true
	await key(KEY_ESCAPE)
	if not await check_advice(342, "10_opened"): return false
	if not loader.get_node("visitors").GatesOpen: return stop("gate opened normally")
	if not await super.use(control("giz_park"), "park again"): return false
	var items := control("ToolbarPopup").find_children("*", "Button", true, false)
	if not await super.use(items[0], "gates again"): return false
	if not await super.use(control("OpenPark"), "close park"): return false
	await key(KEY_ESCAPE)
	if not await check_advice(344, "11_closed"): return false
	if not loader.get_node("visitors").Closed: return stop("gate closed normally")
	if failed: return stop("capture")
	print("TEST PASS autonomous Inc advisor, opening, closing and natural exit")
	quit(0)
	return false
