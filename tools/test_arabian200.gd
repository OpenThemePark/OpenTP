# Inc mission 17. Start a disposable Astra profile with only inc17df/O in
# saves/Astra/arabian. The inherited replay compares all park data at T0.
extends "res://tools/test_palace_coaster.gd"

func build(m, park):
	if m.Number != 17 or not park.GateOpenRequested or park.Account.AdmissionFee != 32:
		return stop("open Arabian O with admission 32")
	if not wc_sites(park).is_empty() or entertainer_count(park) != 0:
		return stop("O has no toilets or entertainers")
	trace_services("O", park)
	# Same initial camera and shop gap as test_guest_needs.gd.
	await pan(KEY_Z, 5)
	if not await buy_wc(): return
	var data = JSON.parse_string(loader.CapturePark())
	print("ARABIAN200 placed ",park.Objects.size()," ",data.Objects.size()," ",data.VisitorState.Rides.map(func(r):return int(r.TypeId)))
	if data.Objects.size() != park.Objects.size() + 1 or not wc_on_promenade(data):
		return stop("one open toilet between drinks and ice cream")
	shot("220_wc")
	for front in [Vector2i(43,26), Vector2i(46,35)]:
		if not data.Paths.any(func(pt): return pt.Y == front.x and pt.X - 4 == front.y):
			return stop("entertainer on path " + str(front))
		await centre_palace(Vector2(front))
		var before := entertainer_count(data)
		if not await hire_at("Entertainer", front): return
		await frames(12)
		data = JSON.parse_string(loader.CapturePark())
		if entertainer_count(data) != before + 1: return stop("entertainer hired at " + str(front))
		print("ARABIAN200 hire ", front, " ", data.Turn, " ", entertainer_count(data))
	shot("221_entertainers")
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "entrance"): return
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(), "admission"): return stop("admission field")
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_5, 53)
	await key(KEY_0, 48)
	await key(KEY_ENTER)
	if price.value != 50: return stop("admission 50")
	shot("222_admission")
	await key(KEY_ESCAPE)
	await frames(12)
	data = JSON.parse_string(loader.CapturePark())
	if not data.GateOpenRequested or data.Account.AdmissionFee != 50 or not wc_on_promenade(data) or entertainer_count(data) != 2:
		return stop("P keeps the gates open, admission 50, two entertainers and a toilet")
	trace_services("P", data)
	if not await save_checkpoint("P"): return
	quit(1 if failed else 0)

func entertainer_count(data) -> int:
	return data.Staff.filter(func(person): return person.Role == "Entertainer").size()

func wc_sites(data) -> Array:
	return data.VisitorState.Rides.filter(func(r): return int(r.TypeId) in [3416,3417])

func wc_on_promenade(data) -> bool:
	var sites := wc_sites(data)
	if sites.size() != 1: return false
	var site = sites[0]
	print("ARABIAN200 WC ", site.TypeId, " ", site.Entrance, " ", site.Path, " ", site.Status)
	return site.Status == 0 and site.Path.X == 48 and site.Path.Y == 26 and data.Paths.any(func(pt): return pt.Y == site.Path.X and pt.X - 4 == site.Path.Y)

func buy_wc() -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "catalogue"): return false
	await frames(8)
	var tabs := root.find_children("Facilities", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Facilities")
	if tabs.is_empty() or not await use(tabs[0], "facilities"): return stop("facilities tab")
	await frames(6)
	var trees := root.find_children("*", "Tree", true, false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("facilities catalogue")
	var tree: Tree = trees[0]
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		if "toilet" in title or "restroom" in title or "loo" in title:
			selected = row
			break
	if not selected or not await choose_row(tree, selected): return stop("toilet listed")
	var buy := root.find_children("*", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], "place toilet"): return stop("toilet purchase")
	if not await tile(Vector2i(47,28)): return false
	await frames(10)
	return true

func trace_services(tag: String, data):
	var guests: Array = data.VisitorState.Visitors.People
	print("ARABIAN200 ", tag, " turn ", data.Turn, " cash ", data.Account.Balance,
		" admission ", data.Account.AdmissionFee, " guests ", guests.size(),
		" toilet>80 ", guests.filter(func(p): return p.Toilet > 80).size(),
		" unhappy ", guests.filter(func(p): return p.Happiness < 25).size(),
		" WC uses ", wc_sites(data).map(func(r): return r.Ride.Customers),
		" entertainers ", entertainer_count(data))
