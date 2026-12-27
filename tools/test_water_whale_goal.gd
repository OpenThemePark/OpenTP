extends "res://tools/test_polar_resume.gd"

func play_expanded(m,_park):
	await frames(120)
	if m.Number!=14 or m.GoldenTickets!=3 or m.ChallengeStage(24)!=1:return stop("offer after reopening")
	var visitors=loader.get_node("visitors")
	log_step("whale before",str(m.ChallengeValue(24)),visitors.Describe())
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	for x in [46,49,54]:
		if not await hire_at("Entertainer",Vector2i(x,26)):return
		await frames(18)
	if not await save_checkpoint("G"):return
	if not await take_offer(m,24,"special guests"):return
	for i in 125:
		await frames(36)
		if i%6==0:log_step("whale review",str([m.ChallengeStage(24),m.ChallengeValue(24)]),visitors.Describe())
		if m.ChallengeStage(24) in [4,5]:break
	if m.ChallengeStage(24)!=4 or m.GoldenTickets!=4 or m.SharesOwned!=7900:return stop("whale challenge")
	if not await save_checkpoint("H"):return
	print("WHALE_GOAL 7900")
	quit(0)
