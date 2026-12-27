# Water. Load L to build the ride and hear the notification, M for the
# letter, replay and real result. No debug challenge resolution.
extends "res://tools/test_sleigh_swing.gd"

var notice_seen := false

func director(clip: int, title: String) -> bool:
	var layer = loader.get_node_or_null("ChallengeSender")
	var player = loader.get_node_or_null("WindowSpeech")
	var advisor = loader.get_node_or_null("AdvisorDialogue")
	if not layer or not layer.visible or layer.get_meta("sender",0) != 4 or layer.get_meta("speech",0) != clip:
		return stop("Mr Topp SP_" + str(clip))
	if not player or not player.playing or (advisor and advisor.visible): return stop("director alone")
	var portrait: Control = layer.get_node("Portrait")
	var box := portrait.get_global_rect()
	var size := root.get_visible_rect().size
	if not is_equal_approx(box.size.x, 414.0 * 0.8 * minf(size.x / 3072, size.y / 2048)) or not root.get_visible_rect().encloses(box) or box.position.x < 0.7 * size.x or box.position.y < 0.5 * size.y:
		return stop("bottom right portrait " + str(box))
	print("DIRECTOR ", title, " ", clip, " ", player.stream.get_length(), " ", box)
	RenderingServer.force_draw(false)
	shot(title)
	return true

func letter(title: String) -> bool:
	var voice = loader.get_node_or_null("WindowSpeech")
	var portrait = control("mission_portrait")
	if not voice or not voice.playing or voice.get_meta("speech",0)!=1063: return stop("letter voice")
	if loader.has_node("ChallengeSender") or not portrait or not portrait.texture or portrait.get_meta("sender",0)!=4:
		return stop("letter portrait only")
	print("DIRECTOR ",title," letter only ",voice.stream.get_length())
	shot(title)
	return true

func watch_notice():
	if notice_seen: return
	var layer = loader.get_node_or_null("ChallengeSender")
	if not layer or not layer.visible: return
	notice_seen = true
	director(1042, "147_notice")

func connect_sleigh(site, m, tickets: int) -> bool:
	process_frame.connect(watch_notice)
	var connected := await super.connect_sleigh(site, m, tickets)
	process_frame.disconnect(watch_notice)
	if not connected or failed: return false
	if not notice_seen: return stop("short director announcement")
	# Dummy mixes on the audio thread, independently of fixed simulation frames.
	var end := Time.get_ticks_msec() + 10000
	while loader.has_node("ChallengeSender") and Time.get_ticks_msec() < end:
		await process_frame
	if loader.has_node("ChallengeSender") or loader.get_node("WindowSpeech").playing:
		return stop("portrait removed at end of announcement")
	print("DIRECTOR finished")
	return true

func use(node: Control, name: String) -> bool:
	if name == "accept challenge":
		if not letter("148_letter"): return false
		if not await super.use(control("mission_voice"), "replay"): return false
		if not letter("149_replay"): return false
	return await super.use(node, name)

func save_checkpoint(suffix: String) -> bool:
	if suffix == "O" and not director(1048, "150_won"): return false
	return await super.save_checkpoint(suffix)

# Leave one human-playable save with the path laid and the site untouched.
func open_site(target, type_id:=2195) -> bool:
	if type_id == SWING:
		if not await save_checkpoint("I"): return false
		shot("146_before_notice")
	return await super.open_site(target, type_id)
