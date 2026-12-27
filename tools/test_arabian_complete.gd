extends "res://tools/test_arabian_staffing.gd"

func build(m, park):
	if m.Number != 17 or not m.Completed or m.ForceReady or m.AwaitingStart:
		return stop("mission 17 completed on disk")
	if not park.Campaign.any(func(c): return c.Section=="campaign" and c.Key=="completed" and c.Value==1):
		return stop("completion flag persisted")
	var paid = park.VisitorState.Rides.map(func(r):return int(r.Ride.Customers))
	for i in 12:
		await frames(24)
		if loader.GameEnded or m.Number!=17 or not m.Completed or m.AwaitingStart:
			return stop("no repeated victory or mission 18")
	var resumed = JSON.parse_string(loader.CapturePark())
	if resumed.Turn<=park.Turn or resumed.VisitorState.Rides.size()!=paid.size():
		return stop("live park after completing the campaign")
	if m.Awards!=6 or m.SharesOwned!=15300 or m.GoldenTickets!=3:
		return stop("no duplicate awards")
	shot("242_after_victory")
	print("FINALE resumed ",resumed.Turn," ",m.Completed," ",m.Awards," ",m.SharesOwned," ",m.GoldenTickets," ",resumed.Account.Balance)
	quit(1 if failed else 0)
