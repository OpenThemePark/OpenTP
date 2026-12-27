# Water checkpoint M. Accept immediately, before the queue has filled, and
# keep the original ride settings. Let the time limit expire in the park.
extends "res://tools/test_challenge_speech.gd"

func run_fear(m, _site, tickets: int, shares: int):
	if not await take_offer(m, FEAR, "fear of rides"): return
	for i in 3200:
		await frames(1)
		if m.ChallengeStage(FEAR) in [2,3]: continue
		if m.ChallengeStage(FEAR)!=1 or m.SharesOwned!=shares or m.GoldenTickets!=tickets:
			return stop("lost challenge, no reward")
		if not director(1051, "151_lost"): return
		print("DIRECTOR lost ",loader.ParkTurn)
		quit(0)
		return
	return stop("challenge deadline")
