# Use inc17dy/V or inc17dv/U as Arabian.otpsave in an isolated Astra profile.
# study() selects the lab project by its real ID and level (Ghost Palace, 3106/0).
# The catalogue uses the SAM name Ghost Train. All changes go through the UI.
extends "res://tools/test_palace_research.gd"

const GHOST_TRAIN := 3106

func build(m, park):
	if m.Number != 17 or not park.GateOpenRequested or loader.ParkShadeOrigin != Vector2i(4, 0):
		return stop("open Arabian mission 17")
	var tickets: int = m.GoldenTickets
	var lab = loader.get_node("visitors")
	var research = park.VisitorState.Research
	print("GHOST start ", park.Turn, " ", research, " admission ", park.Account.AdmissionFee)
	if not lab.ResearchDone(GHOST_TRAIN):
		if research.Teams.any(func(team): return team != null): return stop("free laboratory")
		if not await study(GHOST_TRAIN, 0): return
		var active = JSON.parse_string(loader.CapturePark()).VisitorState.Research
		if not active.Teams.any(func(t): return t != null and t.ObjectId == GHOST_TRAIN and t.Goal == 350):
			return stop("base Ghost Palace project costs 350")
		if not await until(func(): return lab.ResearchDone(GHOST_TRAIN), 6500, "Ghost Palace researched"): return
		var next = JSON.parse_string(loader.CapturePark()).VisitorState.Research
		var spent := float(next.Paid) + float(next.Owed) - float(research.Paid) - float(research.Owed)
		print("GHOST research ",loader.ParkTurn," ",spent," ",next.Done)
		if absf(spent - 350.0) > 0.002 or not next.Done.any(func(id):return int(id)==GHOST_TRAIN):
			return stop("350 in research and a new catalogue entry")
		print("GHOST studied ", loader.ParkTurn, " ", spent, " ", next)
		if OS.get_environment("OPENTPI_GHOST_RESEARCH_ONLY") == "1":
			if not await save_checkpoint("W"): return
			print("GHOST research saved W ", loader.ParkTurn)
			quit(1 if failed else 0)
			return
	var existing: bool = park.Objects.any(func(o): return o.TypeId == GHOST_TRAIN)
	if not existing:
		var roads: Array = park.Paths.map(ghost_cell)
		if Vector2i(54, 32) not in roads or Vector2i(55, 36) not in roads:
			return stop("eastern road to the Palace")
		await centre_palace(Vector2(54, 50))
		var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
		if not await polar_buy(cursor, "Rides", ["ghost train", "ghost palace", "fantôme"], GHOST_TRAIN, 32, [54], [50]): return
		await frames(24)
	if m.GoldenTickets != tickets: return stop("no ticket for Ghost Train")
	var data = JSON.parse_string(loader.CapturePark())
	if not ghost_layout(data): return
	var machine=data.VisitorState.Rides.filter(func(r):return r.TypeId==GHOST_TRAIN)[0].Script.Machine
	print("GHOST settings ",machine.Variables[2]," ",machine.Variables[3])
	if not existing and (machine.Variables[2]!=1 or machine.Variables[3]!=3):return stop("3106 bounded settings")
	await centre_palace(Vector2(54, 47))
	shot("236_ghost_connected")
	if not existing:
		if not await save_checkpoint("W"): return
		print("GHOST saved W ", loader.ParkTurn, " ", loader.ParkBalance)
	else:
		print("GHOST restored ", loader.ParkTurn, " ", loader.ParkBalance)
	if OS.get_environment("OPENTPI_GHOST_TRIP") == "0":
		quit(1 if failed else 0)
		return
	await ghost_trip()

func ghost_cell(cell) -> Vector2i:
	return Vector2i(cell.Y, cell.X - 4)

func polar_connect(cursor, item: Dictionary, path_y: int) -> bool:
	# ghost.sam, 4x5, MapOffsetY=1. CentredAnchor subtracts (3,1) from
	# (54,50) in map order, leaving the two actual doors at y=48.
	if item.TypeId != GHOST_TRAIN or item.Queue.size() != 1 or ghost_cell(item.Queue[0]) != Vector2i(54, 47):
		return stop("Ghost Train first queue tile at (54,47)")
	shot("235_ghost_placed")
	for y in [40, path_y]:
		await centre_palace(Vector2(54, y + 3))
		if cursor.get("_tool") != 5 or not await tile(Vector2i(54, y)): return stop("queue down to " + str(y))
	print("GHOST queue ", cursor.get("_tool"), " ", cursor.ExitPathEnd())
	if cursor.get("_tool") != 6 or cursor.ExitPathEnd() != Vector2i(51, 55):
		return stop("exit begins at (55,47)")
	await centre_palace(Vector2(55, 39))
	if not await tile(Vector2i(55, 36)): return false
	return cursor.get("_tool") == 0 or stop("Ghost Train exit connected")

func ghost_layout(data) -> bool:
	var sites: Array = data.Objects.filter(func(o): return o.TypeId == GHOST_TRAIN)
	if sites.size() != 1 or sites[0].QueueOpen or sites[0].Angle != 0:
		return stop("one connected Ghost Train")
	var site = sites[0]
	if ghost_cell(site.TopLeft) != Vector2i(53, 48) or ghost_cell(site.Entrance) != Vector2i(54, 48) or site.Exit == null or ghost_cell(site.Exit) != Vector2i(55, 48):
		return stop("Ghost Train footprint and doors")
	var expected := []
	for y in range(47, 32, -1): expected.append(Vector2i(54, y))
	if site.Queue.map(ghost_cell) != expected: return stop("fifteen queue tiles for sixty people")
	var roads: Array = data.Paths.map(ghost_cell)
	for y in range(36, 48):
		if Vector2i(55, y) not in roads: return stop("exit path y=" + str(y))
	var rides: Array = data.VisitorState.Rides.filter(func(r): return r.TypeId == GHOST_TRAIN)
	if rides.size() != 1 or rides[0].Status != 0 or rides[0].Script == null:
		return stop("Ghost Train open with a passenger script")
	var ride = rides[0]
	if ride.Entrance.X != 54 or ride.Entrance.Y != 48 or ride.Path.X != 54 or ride.Path.Y != 32:
		return stop("Ghost Train route to (54,32)")
	print("GHOST connected ", data.Turn, " ", ride.Ride.Id, " ", site.Queue.size(), " ", ride.Entrance, " ", ride.Path, " IP ", ride.Script.Machine.InstructionPointer)
	return true

func ghost_trip():
	var boarded := {}
	for i in 420:
		var data = JSON.parse_string(loader.CapturePark())
		var r = data.VisitorState.Rides.filter(func(site): return site.TypeId == GHOST_TRAIN)[0]
		var ride = r.Ride
		var people: Array = data.VisitorState.Visitors.People
		if i % 8 == 0:
			print("GHOST trip ", data.Turn, " score ", loader.get_node("visitors").Score, " guests ", people.size(), " cash ", data.Account.Balance, " queued ", ride.Queue.size(), " aboard seen ", boarded.size(), " paid ", ride.Customers, " takings ", ride.Takings, " IP ", r.Script.Machine.InstructionPointer, " ", r.Script.Machine.Variables)
		for p in people:
			if p.State == 20 and p.RideId == ride.Id and not boarded.has(p.Id):
				boarded[p.Id] = [p.Owed, p.Spent]
				if boarded.size() == 1: shot("237_ghost_aboard")
			if not boarded.has(p.Id) or p.Ridden[0] != ride.Id or p.State == 20: continue
			var receipt: Array = boarded[p.Id]
			if receipt[0] != 15 or p.Owed != 0 or p.Spent != receipt[1] + 15 or ride.Customers < 1 or ride.Takings != 15 * ride.Customers:
				return stop("one Ghost Train fare at the exit")
			print("GHOST returned ", data.Turn, " passenger ", p.Id, " paid ", ride.Customers, " takings ", ride.Takings)
			shot("238_ghost_returned")
			if not await save_checkpoint("X"): return
			print("GHOST saved X ", loader.ParkTurn, " ", loader.ParkBalance)
			quit(1 if failed else 0)
			return
		await frames(24)
	return stop("a named Ghost Train passenger completed a paid trip")
