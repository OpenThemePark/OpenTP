# godot4 --path . --script res://tools/test_missions.gd -- <out dir>   (use a throwaway XDG_DATA_HOME)
# Arrives in the science park, reads the first briefing, passes the mission and takes the next.
extends SceneTree
var failures := 0
var out := ""
func _initialize(): run.call_deferred()
func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok: failures += 1
func shot(name: String):
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])
func button(name: String) -> Button:
	return root.find_child(name, true, false)
func run():
	out = OS.get_cmdline_user_args()[0]
	DirAccess.remove_absolute("user://missions.cfg")
	# The arrival flight has its own test.
	var seen := ConfigFile.new()
	seen.set_value("arrivals", "science", true)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	scene.get_node("LevelLoader").LevelName = "science"
	root.add_child(scene)
	await create_timer(9.0).timeout
	var dialog = root.find_child("MissionDialog", true, false)
	check(dialog != null and dialog.visible, "the briefing opens on arrival")
	var speech = root.find_child("WindowSpeech", true, false)
	check(speech != null and speech.stream != null, "the briefing is read out")
	if speech: print("    briefing clip ", speech.stream.get_length(), " s, playing ", speech.playing)
	var advisor = root.find_child("AdvisorDialogue", true, false)
	check(advisor == null or not advisor.visible, "without the advisor on screen")
	await shot("briefing")
	button("mission_details").pressed.emit()
	await create_timer(0.5).timeout
	await shot("details")
	button("mission_challenges").pressed.emit()
	await create_timer(0.5).timeout
	check(root.find_child("WindowSpeech", true, false).playing, "a challenge is read out")
	await shot("challenges")
	var offer_clip: AudioStream = root.find_child("WindowSpeech", true, false).stream
	button("mission_fail").pressed.emit()
	await create_timer(0.5).timeout
	check(root.find_child("WindowSpeech", true, false).stream != offer_clip, "the director says it is lost")
	var offers: Tree = root.find_child("mission_offers", true, false)
	var first := offers.get_root().get_first_child()
	check(first == null or first.get_text(1) in ["Lost", "Échoué"], "a failed challenge says so")
	button("mission_test").pressed.emit()
	await create_timer(0.5).timeout
	first = offers.get_root().get_first_child()
	check(first == null or first.get_text(1) in ["Won", "Réussi"], "then won")
	await shot("challenge_won")
	button("mission_objectives").pressed.emit()
	await create_timer(0.5).timeout
	button("mission_test").pressed.emit()
	# What the mission opens is filmed before the mail says it is done.
	for i in 600:
		await create_timer(0.2).timeout
		if button("mission_next") != null: break
	check(button("mission_next") != null and button("mission_next").visible, "a passed mission offers the next one")
	await shot("completed")
	button("mission_next").pressed.emit()
	# Mission 1's works site is filmed first.
	await create_timer(3.0).timeout
	for i in 600:
		if dialog.visible and button("mission_test").visible: break
		await create_timer(0.2).timeout
	check(dialog.visible and button("mission_test").visible, "the second briefing follows")
	await shot("second")
	var progress := ConfigFile.new()
	progress.load("user://missions.cfg")
	check(progress.get_value("campaign", "mission", -1) == 1, "progress is saved")
	print("FAILURES ", failures)
	quit(failures)
