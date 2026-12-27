# M05/28. Astra Arabian, mission 7. Original C, then the UI checkpoints F and W.
# No direct mission calls, clock changes, save edits or ride writes.
extends "res://tools/test_campaign_replay.gd"

const GENIE_ID := 3109
const CHALLENGE := 28

func challenge_snapshot() -> Dictionary:
	var park = JSON.parse_string(loader.CapturePark())
	var entries = park.VisitorState.Rides.filter(func(r): return r.TypeId == GENIE_ID)
	var result := {"turn": int(park.Turn), "result": -1, "duration": -1}
	if entries.size() == 1 and entries[0].Script:
		result["duration"] = int(entries[0].Script.Machine.Variables[3])
		result["status"] = int(entries[0].Status)
	for entry in park.Campaign:
		if entry.Section == "offers-arabian" and entry.Key.begins_with("28."):
			result[entry.Key.trim_prefix("28.")] = int(entry.Value)
		if entry.Section == "challenges" and entry.Key == "28":
			result["result"] = int(entry.Value)
	return result

func rewards(m, won: bool) -> bool:
	return m.GoldenTickets == (4 if won else 2) and m.SharesOwned == (7400 if won else 4900) and m.PromotionLevel == (4 if won else 3)

func verify(m, label: String, stage: int, losses: int, duration: int, expected: int) -> bool:
	var snap := challenge_snapshot()
	print("GENIERETRY ", label, " ", JSON.stringify(snap), " promotion ", m.PromotionLevel, " tickets ", m.GoldenTickets, " shares ", m.SharesOwned)
	if m.ChallengeStage(CHALLENGE) != stage or snap.get("state") != stage or snap.get("type") != 55:
		return stop("Sickness Problem stage " + label)
	if snap.get("losses") != losses or snap.duration != duration:
		return stop("loss counter and actual Genie duration " + label)
	if expected >= 0 and (snap.get("value") != expected or snap.get("second") != 0):
		return stop("Genie excitement and clean park " + label)
	# A fresh board omits won offers from its live runs. The saved row retains the score.
	if stage != 4 and expected >= 0 and m.ChallengeValue(CHALLENGE) != expected:
		return stop("live score " + label)
	if not rewards(m, stage == 4) or snap.result != (1 if stage == 4 else (0 if losses > 0 else -1)):
		return stop("promotion, tickets, shares and outcome " + label)
	return true

func change_duration(m, before: int, after: int, expected: int) -> bool:
	var site := loader.get_node_or_null("rides/g-spnr") as Node3D
	if not site or not site.has_meta("footprint"): return stop("purchased Genie Spinner")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_Q, 21)
	await pan(KEY_S, 6)
	var camera := root.get_camera_3d()
	var at := camera.unproject_position(site.global_position)
	print("GENIERETRY camera ", camera.global_position, " site ", site.global_position, " click ", at)
	if not root.get_visible_rect().has_point(at): return stop("Genie visible")
	await click(at)
	await frames(9)
	var slider := control("Duration") as HSlider
	if not control("Ride") or not slider or slider.value != before or challenge_snapshot().duration != before:
		return stop("Genie panel and saved VAR_DURATION before change")
	if not await use(control("DurationLess" if after < before else "DurationMore"), "duration " + str(after)): return false
	await frames(8)
	if slider.value != after or challenge_snapshot().duration != after: return stop("Genie duration applied in both UI and VM")
	shot("genie_duration_" + str(after))
	await key(KEY_ESCAPE)
	await frames(6)
	if not await until(func(): return m.ChallengeValue(CHALLENGE) == expected, 300, "Genie rating " + str(expected)): return false
	return verify(m, "adjusted", 1, 0 if after == 2 else 1, after, expected)

func play_attempt(m, win: bool) -> bool:
	var duration := 3 if win else 2
	var rating := 70 if win else 52
	var losses := 1 if win else 0
	if not await take_offer(m, CHALLENGE, "sickness"): return false
	if not verify(m, "accepted", 2, losses, duration, -1): return false
	var preparation_end: int = challenge_snapshot().end
	if not await until(func(): return m.ChallengeStage(CHALLENGE) != 2, 3000, "preparation elapsed"): return false
	if not verify(m, "running", 3, losses, duration, rating): return false
	if challenge_snapshot().end != preparation_end + 30: return stop("30-day run")
	if not await until(func(): return m.ChallengeStage(CHALLENGE) != 3, 3000, "28 outcome"): return false
	if not verify(m, "won" if win else "reoffered", 4 if win else 1, 1, duration, rating): return false
	shot("genie_won" if win else "genie_lost")
	if not await save_checkpoint("W" if win else "F"): return false
	return verify(m, "saved", 4 if win else 1, 1, duration, rating)

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"), "campaign"): return
	if not await use(control("tile1"), "Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]), "Astra"): return
	if not await use(control("EnterGame"), "resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return
	var m = root.find_child("ParkMissions", true, false)
	var initial := challenge_snapshot()
	var saved = JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/arabian/Arabian.otpsave"))
	if initial.turn != int(saved.Turn) or initial.duration != int(saved.VisitorState.Rides[0].Script.Machine.Variables[3]):
		return stop("same turn and duration on cold start")
	if not await until(func(): return m.Number == 7, 120, "mission 07"): return
	await frames(120)
	if initial.get("state") == 4:
		if not verify(m, "restored", 4, 1, 3, 70): return
		await frames(180)
		if not verify(m, "unique", 4, 1, 3, 70): return
		shot("genie_restored")
		print("GENIERETRY complete ", loader.ParkTurn)
	elif initial.get("losses") == 1:
		if not verify(m, "retry", 1, 1, 2, 52): return
		if not await change_duration(m, 2, 3, 70): return
		if not await play_attempt(m, true): return
	else:
		if initial.turn != 4593: return stop("original checkpoint C")
		if not verify(m, "initial", 1, 0, 3, 70): return
		if not await change_duration(m, 3, 2, 52): return
		if not await play_attempt(m, false): return
	quit(1 if failed else 0)
