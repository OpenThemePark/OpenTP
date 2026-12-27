# Natural save from the previous observation. Proceed in the objective window.
extends "res://tools/test_arabian_staffing.gd"

func build(m, park):
	if m.Number != 17 or m.Completed or m.ForceReady or m.Awards != 6 or m.SharesOwned != 15300:
		return stop("mission 17 before real Proceed")
	if not staffing_ready(park): return
	if not await until(func():return m.AwaitingStart, 5200, "all four objectives reached"):return
	var data=JSON.parse_string(loader.CapturePark())
	var count:int=data.VisitorState.Visitors.People.size()
	var net:=int(data.Account.Balance)
	for loan in data.Account.Loans:
		if loan.Bought != 0: net -= int(loan.Amount)
	if count<200 or net<100000 or m.Awards!=6 or m.SharesOwned!=15300 or loader.GameEnded:
		return stop("four natural thresholds before the ending")
	print("FINALE ready ",data.Turn," guests ",count," net ",net," awards ",m.Awards," shares ",m.SharesOwned)
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"):return
	shot("240_objectives")
	if not await use(control("mission_activate"), "proceed"):return
	if not await until(func():return loader.GameEnded and m.Completed, 240, "inc ending"):return
	await frames(24)
	shot("241_victory")
	print("FINALE won ",loader.ParkTurn," ",m.Number," ",m.Completed," ",loader.GameEnded)
	await key(KEY_ESCAPE)
	if not await until(func():return not loader.GameEnded,120,"return from the ending"):return
	if not m.Completed or m.AwaitingStart or m.Number!=17:return stop("the final mission stays completed")
	if not await save_checkpoint("A"):return
	print("FINALE complete A ",loader.ParkTurn," ",m.Awards," ",m.SharesOwned)
	quit(1 if failed else 0)
