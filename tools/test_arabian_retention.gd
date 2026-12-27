extends "res://tools/test_arabian200.gd"

func build(m,park):
	if not wc_on_promenade(park) or entertainer_count(park)!=2 or park.Account.AdmissionFee!=50:return stop("saved services")
	var visitors=loader.get_node("visitors")
	var peak=0
	for i in 25:
		var data=JSON.parse_string(loader.CapturePark())
		var count=data.VisitorState.Visitors.People.size()
		peak=maxi(count,peak)
		trace_services("observation",data)
		print("RETENTION ",data.Turn," ",visitors.Score," ",count," ",data.Account.Balance," ",data.VisitorState.Rides.map(func(r):return int(r.Ride.Customers)))
		if count>=200 or i==24:break
		await frames(240)
	if m.SharesOwned!=(15300 if park.Campaign.any(func(c):return c.Section=="challenges" and c.Key=="22" and c.Value==1) else 14900) or m.Awards!=6:return stop("retained prizes")
	if not await save_checkpoint("Q"):return
	print("RETENTION peak ",peak," ",loader.ParkTurn," ",loader.ParkBalance)
	quit(1 if failed else 0)
