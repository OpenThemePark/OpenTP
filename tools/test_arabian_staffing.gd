# Start with inc17dv/U (Magic Carpet) or inc17dr/R as Arabian.otpsave.
# The parent checks every section at T0. A second run from V only observes.
extends "res://tools/test_arabian200.gd"

const PROMENADE_CENTRES := [45, 50]
const CLEANER_STARTS := [Vector2i(50, 26), Vector2i(46, 34)]

func build(m, park):
	if m.Number != 17 or m.Awards != 6 or not park.GateOpenRequested or loader.ParkShadeOrigin != Vector2i(4, 0):
		return stop("open Arabian with six awards")
	if not wc_on_promenade(park) or entertainer_count(park) != 2:
		return stop("two entertainers and promenade toilets")
	var shares: int = m.SharesOwned
	var tickets: int = m.GoldenTickets
	if park.Account.AdmissionFee == 50:
		if cleaner_count(park) != 2: return stop("R or U with two handymen")
		var artists: Array = park.Staff.filter(func(p): return p.Role == "Entertainer")
		for i in PROMENADE_CENTRES.size():
			if artists[i].PatrolPosition: return stop("unassigned entertainer at start")
			if not await zone_artist(artists[i].Name, PROMENADE_CENTRES[i]): return
		for point in CLEANER_STARTS:
			if not park.Paths.any(func(pt): return pt.Y == point.x and pt.X - 4 == point.y):
				return stop("cleaner starting path " + str(point))
			await centre_palace(Vector2(point))
			var before := cleaner_count(JSON.parse_string(loader.CapturePark()))
			if not await hire_at("Handyman", point): return
			await frames(12)
			var after := cleaner_count(JSON.parse_string(loader.CapturePark()))
			if after != before + 1: return stop("one new handyman at " + str(point))
			print("STAFFING hired ", point, " ", after)
		if not await change_admission(): return
		if not staffing_ready(JSON.parse_string(loader.CapturePark())): return
		if m.SharesOwned != shares or m.GoldenTickets != tickets or m.Awards != 6:
			return stop("no campaign reward for staffing")
		if not await save_checkpoint("V"): return
		print("STAFFING saved V ", loader.ParkTurn, " ", loader.ParkBalance)
	elif not staffing_ready(park):
		return
	await measure_staffing(m)

func cleaner_count(data) -> int:
	return data.Staff.filter(func(p): return p.Role == "Handyman").size()

func staffing_ready(data) -> bool:
	if not data.GateOpenRequested or data.Account.AdmissionFee != 37 or cleaner_count(data) != 4:
		return stop("park open at 37 with four handymen")
	var artists: Array = data.Staff.filter(func(p): return p.Role == "Entertainer")
	if artists.size() != 2: return stop("both entertainers retained")
	for i in artists.size():
		if not assigned_to(artists[i], PROMENADE_CENTRES[i]): return stop("saved patrol " + str(i))
	return true

func assigned_to(member, x: int) -> bool:
	# Two inclusive corners, all three cells on the promenade. The map stores (row + 4, column).
	return member.PatrolPosition != null and member.PatrolSize != null and member.PatrolPosition.X == 30 and member.PatrolPosition.Y == x - 1 and member.PatrolSize.X == 1 and member.PatrolSize.Y == 3

func zone_artist(full_name: String, x: int) -> bool:
	await centre_palace(Vector2(x, 26))
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[1], "roster"): return false
	if not await use(control("Entertainer"), "entertainers"): return false
	await frames(8)
	var roster: Tree = control("Staff")
	if not roster or not roster.get_root(): return stop("entertainer roster")
	var row: TreeItem
	for candidate in roster.get_root().get_children():
		if candidate.get_text(0) == full_name.replace("\n", " "):
			row = candidate
			break
	if not row or not await choose_row(roster, row): return stop("roster row " + full_name)
	if not await use(control("SetPatrol"), "set patrol"): return false
	await frames(8)
	if not await tile(Vector2i(x - 1, 26)): return false
	if not await tile(Vector2i(x + 1, 26)): return false
	await frames(8)
	var people: Array = JSON.parse_string(loader.CapturePark()).Staff
	var found := people.filter(func(p): return p.Role == "Entertainer" and p.Name == full_name)
	if found.size() != 1 or not assigned_to(found[0], x): return stop("patrol at " + str(x))
	print("STAFFING patrol ", full_name.replace("\n", " "), " ", found[0].PatrolPosition, " ", found[0].PatrolSize)
	return true

func change_admission() -> bool:
	if not await use(control("giz_park"), "park"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "entrance"): return false
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(), "admission"): return stop("admission field")
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_3, 51)
	await key(KEY_7, 55)
	await key(KEY_ENTER)
	if price.value != 37: return stop("admission 37")
	shot("233_admission_37")
	await key(KEY_ESCAPE)
	await frames(12)
	return true

func measure_staffing(m):
	var visitors = loader.get_node("visitors")
	var peak := 0
	var first_id := 0
	var first_count := 0
	var both := false
	var intervals := 24
	var custom := OS.get_environment("OPENTPI_STAFFING_INTERVALS")
	if custom.is_valid_int(): intervals = clampi(custom.to_int(), 1, 300)
	for i in range(intervals + 1):
		if i > 0: await frames(240)
		var data = JSON.parse_string(loader.CapturePark())
		if not staffing_ready(data): return
		var state = data.VisitorState.Visitors
		var guests: Array = state.People
		if i == 0:
			first_id = int(state.NextId)
			first_count = guests.size()
		var arrivals := int(state.NextId) - first_id
		var exits := first_count + arrivals - guests.size()
		peak = maxi(peak, guests.size())
		var net := int(data.Account.Balance)
		for loan in data.Account.Loans:
			if loan.Bought != 0: net -= int(loan.Amount)
		var low := guests.filter(func(p): return p.Happiness < 25).size()
		var dirty := guests.filter(func(p): return p.Thought == 7).size()
		var artists: Array = data.Staff.filter(func(p): return p.Role == "Entertainer")
		var positions := artists.map(func(p): return Vector2i(int(p.Duty.Walker.Position.X) >> 16, int(p.Duty.Walker.Position.Y) >> 16))
		print("STAFFING sample ", data.Turn, " score ", visitors.Score, " guests ", guests.size(), " net ", net, " arrivals ", arrivals, " exits ", exits, " unhappy ", low, " litter ", state.Litter.size(), " dirty ", dirty, " artists ", positions, " customers ", data.VisitorState.Rides.map(func(r): return int(r.Ride.Customers)))
		if guests.size() >= 200 and net >= 100000:
			both = true
			shot("234_staffing_goals")
			break
	if m.Awards != 6 or loader.ParkTurn <= 0: return stop("retained awards during observation")
	print("STAFFING peak ", peak, " both ", both, " ", loader.ParkTurn, " ", loader.ParkBalance)
	quit(1 if failed else 0)
