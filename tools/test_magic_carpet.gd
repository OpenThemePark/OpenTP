# Inc 17, Arabian. Put just inc17dq/P or inc17dr/R in the Arabian saves
# directory of a disposable Astra profile. Resume U to check the first trip.
# OPENTPI_CARPET_TRIP=1 also follows the first passenger right after saving U.
extends "res://tools/test_palace_coaster.gd"

const CARPET := 4190

func build(m, park):
	if m.Number != 17 or not park.GateOpenRequested or loader.ParkShadeOrigin != Vector2i(4, 0):
		return stop("open Arabian mission 17")
	if not park.VisitorState.Rides.any(func(r): return int(r.TypeId) in [3416,3417] and r.Status == 0):
		return stop("open toilets on the promenade")
	if park.Staff.filter(func(p): return p.Role == "Entertainer").size() != 2:
		return stop("two entertainers after the service expansion")
	var existing: bool = park.Objects.any(func(o): return o.TypeId == CARPET)
	var tickets: int = m.GoldenTickets
	if not existing:
		var paths: Array = park.Paths.map(carpet_cell)
		if Vector2i(40,26) not in paths or Vector2i(40,37) not in paths:
			return stop("western path from the promenade to the tunnel")
		await centre_palace(Vector2(36,39))
		var cursor = root.find_children("*","Node",true,false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
		if not await polar_buy(cursor, "Rides", ["magic carpet", "tapis volant"], CARPET, 26, [36], [40]): return
		await frames(24)
		if m.GoldenTickets != tickets: return stop("Magic Carpet costs cash only")
	var data = JSON.parse_string(loader.CapturePark())
	if not carpet_layout(data): return
	await centre_palace(Vector2(36,38))
	shot("230_carpet")
	if not existing:
		if not await save_checkpoint("U"): return
		print("CARPET saved U ", loader.ParkTurn, " ", loader.ParkBalance)
		if OS.get_environment("OPENTPI_CARPET_TRIP") != "1":
			quit(1 if failed else 0)
			return
	await carpet_trip()

func carpet_cell(cell) -> Vector2i:
	return Vector2i(cell.Y, cell.X - 4)

func polar_connect(cursor, item: Dictionary, path_y: int) -> bool:
	# carpet.sam, final row *2N**. The first queue and exit tiles are
	# automatically attached one row south of the entrance and exit doors.
	if item.TypeId != CARPET or item.Queue.size() != 1 or carpet_cell(item.Queue[0]) != Vector2i(35,37):
		return stop("Magic Carpet head at (35,37)")
	shot("228_carpet_placed")
	await centre_palace(Vector2(36,34))
	if cursor.get("_tool") != 5 or not await tile(Vector2i(35,31)): return stop("first queue leg")
	await centre_palace(Vector2(37,28))
	for endpoint in [Vector2i(35,path_y), Vector2i(40,path_y)]:
		if cursor.get("_tool") != 5: return stop("queue before " + str(endpoint))
		if not await tile(endpoint): return false
	print("CARPET queue ", cursor.get("_tool"), " ", cursor.ExitPathEnd())
	if cursor.get("_tool") != 6 or cursor.ExitPathEnd() != Vector2i(41,36):
		return stop("exit tool at (36,37)")
	shot("229_carpet_queue")
	await centre_palace(Vector2(37,37))
	if not await tile(Vector2i(40,37)): return false
	return cursor.get("_tool") == 0 or stop("exit joins the park road")

func carpet_layout(data) -> bool:
	var sites: Array = data.Objects.filter(func(o): return o.TypeId == CARPET)
	if sites.size() != 1 or sites[0].QueueOpen or sites[0].Angle != 0:
		return stop("one connected Magic Carpet")
	var site = sites[0]
	if carpet_cell(site.TopLeft) != Vector2i(34,38) or carpet_cell(site.Entrance) != Vector2i(35,38) or site.Exit == null or carpet_cell(site.Exit) != Vector2i(36,38):
		return stop("Magic Carpet footprint and doors")
	var expected := []
	for y in range(37,25,-1): expected.append(Vector2i(35,y))
	for x in range(36,40): expected.append(Vector2i(x,26))
	if site.Queue.map(carpet_cell) != expected: return stop("sixteen queue tiles from the ride to the promenade")
	var paths: Array = data.Paths.map(carpet_cell)
	for x in range(36,41):
		if Vector2i(x,37) not in paths: return stop("missing exit path at " + str(x))
	var rides: Array = data.VisitorState.Rides.filter(func(r): return r.TypeId == CARPET)
	if rides.size() != 1 or rides[0].Status != 0 or rides[0].Script == null:
		return stop("open Magic Carpet with passenger script")
	var r = rides[0]
	if r.Entrance.X != 35 or r.Entrance.Y != 38 or r.Path.X != 40 or r.Path.Y != 26:
		return stop("visitor entrance and queue connection")
	print("CARPET connected ", data.Turn, " ", r.Ride.Id, " ", site.Queue.size(), " ", r.Entrance, " ", r.Path, " ", r.Script.Machine.InstructionPointer)
	return true

func carpet_trip():
	var boarded := {}
	for i in 200:
		var data = JSON.parse_string(loader.CapturePark())
		var r = data.VisitorState.Rides.filter(func(site): return site.TypeId == CARPET)[0]
		var ride = r.Ride
		if i % 8 == 0:
			print("CARPET trip ", data.Turn, " queued ", ride.Queue.size(), " aboard seen ", boarded.size(),
				" paid ", ride.Customers, " takings ", ride.Takings, " IP ", r.Script.Machine.InstructionPointer, " ", r.Script.Machine.Variables)
		for p in data.VisitorState.Visitors.People:
			if p.State == 20 and p.RideId == ride.Id and not boarded.has(p.Id):
				boarded[p.Id] = [p.Owed, p.Spent]
				if boarded.size() == 1: shot("231_carpet_aboard")
			if not boarded.has(p.Id) or p.Ridden[0] != ride.Id or p.State == 20: continue
			var receipt: Array = boarded[p.Id]
			if receipt[0] != 25 or p.Owed != 0 or p.Spent != receipt[1] + 25 or ride.Customers < 1 or ride.Takings != 25 * ride.Customers:
				return stop("one Magic Carpet fare on exit")
			print("CARPET returned ", data.Turn, " passenger ", p.Id, " paid ", ride.Customers, " takings ", ride.Takings)
			shot("232_carpet_returned")
			quit(1 if failed else 0)
			return
		await frames(24)
	return stop("a named Magic Carpet passenger completed a paid trip")
