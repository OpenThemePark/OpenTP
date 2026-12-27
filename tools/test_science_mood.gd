extends "res://tools/test_science_growth.gd"

func check_promotion() -> bool:
	if not await super.check_promotion(): return false
	var m=root.find_child("ParkMissions",true,false)
	for x in [45,49,54,42,50]:
		if not await hire_at("Entertainer",Vector2i(x,27)): return false
		await frames(24)
	if not await save_checkpoint("J"):return false
	for i in 100:
		await frames(36)
		if i%6==0: log_step("mood",str([m.ChallengeStage(13),m.ChallengeValue(13)]),loader.get_node("visitors").Describe())
		if m.ChallengeValue(13)>=68: break
	shot("90_crowd")
	if not await take_offer(m,13,"happiness"):return false
	for i in 130:
		await frames(36)
		if i%6==0: log_step("mood",str([m.ChallengeStage(13),m.ChallengeValue(13)]),loader.get_node("visitors").Describe())
		if m.ChallengeStage(13) in [4,5]:break
	shot("91_review")
	if m.ChallengeStage(13)!=4:return stop("happiness drive")
	return await save_checkpoint("K")
