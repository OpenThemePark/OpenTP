# Resume Z in Water, take the atlas to Arabian and verify both local
# objectives simultaneously. J is the first arrival and K the first pass.
extends "res://tools/test_photo_travel.gd"

func play_expanded(m, park):
	await frames(120)
	if not reward_kept(m) or park.Turn != 38088: return stop("start with Water Z")
	if not await travel("arabian", "AtlasNext", 1): return
	await frames(120)
	if m.Number != 17 or not m.Here or m.SharesOwned != 13250 or m.GoldenTickets != 2 or not m.HasAward(5) or not m.HasAward(3):
		return stop("back from Water")
	if not await save_checkpoint("J"): return
	shot("163_arabian")
	await grow(m)

func grow(m):
	for i in 300:
		await frames(60)
		if i % 8 != 0 and loader.ParkBalance < 100000: continue
		var data = JSON.parse_string(loader.CapturePark())
		var net := int(data.Account.Balance)
		for loan in data.Account.Loans:
			if loan.Bought != 0: net -= int(loan.Amount)
		var count: int = data.VisitorState.Visitors.People.size()
		if i % 8 == 0:
			print("FINALE ", data.Turn, " cash ", data.Account.Balance, " net ", net, " people ", count, " awards ", m.Awards, " rides ", data.VisitorState.Rides.map(func(r): return [r.TypeId,r.Ride.Customers,r.Ride.Condition]))
		if net < 100000 or count < 200: continue
		if m.SharesOwned != 13250 or m.GoldenTickets != 2 or m.AwaitingStart: return stop("incomplete final mission")
		if not await save_checkpoint("K"): return
		if not await use(control("giz_park"), "park"): return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return
		if not await use(control("mission_details"), "details"): return
		await frames(12)
		shot("164_local_objectives")
		print("FINALE local ", data.Turn, " ", net, " ", count)
		quit(0)
		return
	return stop("both local Arabian objectives within 7200 turns")
