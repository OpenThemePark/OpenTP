# Natural continuation of Arabian mission 17. Start on X with two operational
# rides 4190 and 3106. No writes to the simulation or to campaign progress.
extends "res://tools/test_arabian_staffing.gd"

func build(m, park):
	if m.Number != 17 or m.Awards != 6 or m.SharesOwned != 15300 or m.GoldenTickets != 3:
		return stop("mission 17 with six awards and all shares")
	if not staffing_ready(park): return
	for id in [4190, 3106]:
		if not park.VisitorState.Rides.any(func(r): return r.TypeId == id and r.Ride.Customers > 0):
			return stop("paid passenger for " + str(id))
	var peak := 0
	var last := 0
	var guests_at_max := 0
	var visitors=loader.get_node("visitors")
	var intervals := 30
	var override := OS.get_environment("OPENTPI_FINALE_INTERVALS")
	if override.is_valid_int(): intervals = clampi(override.to_int(), 1, 200)
	for i in range(intervals + 1):
		if i > 0: await frames(240)
		var data=JSON.parse_string(loader.CapturePark())
		var count:int=data.VisitorState.Visitors.People.size()
		var net:=int(data.Account.Balance)
		for loan in data.Account.Loans:
			if loan.Bought != 0: net -= int(loan.Amount)
		if count>peak:
			if peak<200 and count>=200: shot("239_two_hundred")
			peak=count
		if net>last:
			last=net
			guests_at_max=count
		print("FINALE step ", data.Turn, " guests ",count," net ",net," score ",visitors.Score," awards ",m.Awards," shares ",m.SharesOwned," end ",loader.GameEnded," customers ",data.VisitorState.Rides.map(func(r):return int(r.Ride.Customers)))
		if loader.GameEnded:
			shot("240_ending")
			if not m.Completed or m.Awards!=6 or m.SharesOwned!=15300 or net<100000:
				return stop("game ended before mission 17 was won")
			print("FINALE won ",loader.ParkTurn," ",count," ",net)
			quit(1 if failed else 0)
			return
		if i==intervals:
			if not await save_checkpoint(OS.get_environment("OPENTPI_FINALE_SLOT") if OS.has_environment("OPENTPI_FINALE_SLOT") else "Y"):return
			print("FINALE progress ",loader.ParkTurn," peak ",peak," maximum cash ",last," guests then ",guests_at_max)
	quit(1 if failed else 0)
