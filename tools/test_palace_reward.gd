# Cold launch on E, after the loss and the successful second acceptance.
extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	if not check_prize(m,park):return
	var site=loader.get_node("rides/apcoast")
	await centre_palace(Vector2(80,28))
	if not loader.TrainOf(site):return stop("restored train")
	if not await open_palace(site,106):return
	if control("Upgrade"):return stop("no third upgrade")
	shot("205_restored")
	if not await use(control("Done"),"dismiss ride"):return
	await frames(320)
	var current=JSON.parse_string(loader.CapturePark())
	if not check_prize(m,current):return
	print("PALACE single reward ",current.Turn," ",m.SharesOwned," ",m.GoldenTickets)
	quit(1 if failed else 0)

func check_prize(m,snapshot) -> bool:
	if m.ChallengeStage(29)!=4 or m.SharesOwned!=13850 or m.GoldenTickets!=3:return stop("unique prize")
	var rides=snapshot.VisitorState.Rides.filter(func(r):return r.TypeId==3180)
	if rides.size()!=1 or rides[0].Ride.Upgrade.Level!=2 or rides[0].Ride.Upgrade.Requested:return stop("completed improvement")
	if rides[0].Speed!=90 or rides[0].Train.Variables.VAR_CAPACITY!=6:return stop("upgraded train")
	if rides[0].Ride.Customers<9 or rides[0].Ride.Takings!=35*rides[0].Ride.Customers:return stop("passenger payments")
	print("PALACE level ",snapshot.Turn," ",rides[0].Ride.Customers," ",rides[0].Ride.Takings," ",snapshot.Account.Balance)
	return true
