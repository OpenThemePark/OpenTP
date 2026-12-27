extends "res://tools/test_scarab_circuit.gd"

func complete_route(m,site,draft):
	if draft.Price!=1040 or draft.SectionCount!=28 or not draft.Complete:return stop("Scarabs track quotation")
	var before=loader.ParkBalance
	if not await use(control("TrackBuild"),"build Scarabs"):return
	await frames(24)
	var snapshot=JSON.parse_string(loader.CapturePark())
	var items=snapshot.Objects.filter(func(o):return o.TypeId==3150)
	print("SCARAB payment ",before," now ",snapshot.Account.Balance," tickets ",m.GoldenTickets," items ",items.size())
	if items.size()!=1 or m.GoldenTickets!=2 or items[0].get("Circuit",[]).size()!=28:return stop("closed purchase")
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	print("SCARAB stubs ",items[0].Queue," ",items[0].Exit," ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	await centre_palace(Vector2(17,63))
	if cursor.get("_tool")==5 and not await tile(Vector2i(17,62)):return
	if cursor.get("_tool")==5 and not await tile(Vector2i(18,62)):return
	if cursor.get("_tool")==6 and not await tile(Vector2i(18,62)):return
	await frames(120)
	if cursor.get("_tool")!=0:return stop("queue and exit connected")
	var data=JSON.parse_string(loader.CapturePark())
	var rides=data.VisitorState.Rides.filter(func(r):return r.TypeId==3150)
	var circuits=data.VisitorState.Bumpers.World.Rides.filter(func(r):return r.Type==-4)
	print("SCARAB roster ",rides.size()," pools ",circuits.size()," offer ",m.ChallengeStage(27)," value ",m.ChallengeValue(27)," ",site.get_meta("dbg_catalog_id",""))
	shot("212_scarab_open")
	if rides.size()!=1 or circuits.size()!=1:return stop("one operating kart circuit")
	print("SCARAB stats ",rides[0].Status," ",rides[0].Speed," ",rides[0].Script.Machine.get("Variables",{})," ",circuits[0].State," ",circuits[0].Vehicles)
	if not await save_checkpoint("J"):return
	print("SCARAB saved ",loader.ParkTurn," ",m.GoldenTickets," ",m.ChallengeStage(27))
	quit(1 if failed else 0)
