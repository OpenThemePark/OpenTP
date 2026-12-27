# B03. Use a disposable copy of the Arabian Inc-17Prix profile and a virtual
# display. --fixed-fps 10 --disable-render-loop --script res://tools/test_guest_needs.gd -- <shots>
# The inherited menu replay compares the loaded park with its file at T0.
# All actions below go through the catalogue, world clicks and the shop window.
extends "res://tools/test_arabian_scorpions.gd"

const DRINKS := 3200
const ICE_CREAM := 3415
const TOILETS := [3416, 3417]
# Arabian shops/drinks.wad, shops/icecrm.wad, facilities/{m,f}toilet.wad.
# Price, goods, thirst relief, hunger relief, nausea, litter, toilet need, happiness.
const DRINK := [30, 12, 50, 0, 9, 45, 25, 5]
const FOOD := [20, 15, 15, 10, 19, 45, 20, 15]
const RELIEF := [0, 0, 0, 0, 0, 0, 0, 0]

var toilet_type := 0
var admissions := {}
var effects_seen := {}
var margins_seen := {}
var receipts := {}
var journeys := {}

func snapshot() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func counter_in(data: Dictionary, kind: int) -> Dictionary:
	for site in data.VisitorState.Rides:
		if int(site.TypeId) == kind: return site
	return {}

func build(m, park):
	if m.Number != 17 or not park.GateOpenRequested or park.VisitorState.Visitors.People.is_empty():
		return stop("open Arabian campaign park with guests")
	for kind in [DRINKS, ICE_CREAM]:
		var site := counter_in(park, kind)
		if site.is_empty() or site.Status != 0 or site.Ride.Customers == 0:
			return stop("existing Arabian shop " + str(kind))
	# Centre the promenade between the two shops. The start of this move
	# (four zoom steps, pan north) is shared with the Arabian campaign replay.
	await pan(KEY_Z, 5)
	if not await place_toilet(): return
	shot("180_services")
	if not await observe_services(): return
	shot("181_purchases")
	if not await verify_closed_access(): return
	shot("184_resumed")
	print("B03_OK turn=", loader.ParkTurn, " services=", receipts, " margins=", margins_seen,
		" same_guest=", journeys.keys().filter(func(id): return journeys[id].size() == 3))
	quit(1 if failed else 0)

func place_toilet() -> bool:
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
		print("B03_CATALOGUE ", title, " ", row.get_text(1))
		if not selected and ("toilet" in title or "restroom" in title or "loo" in title): selected = row
	if not selected or not await choose_row(tree, selected): return stop("toilet listed")
	var buy := root.find_children("*", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], "place toilet"): return stop("toilet purchase")
	var before: int = snapshot().Objects.size()
	# Both SAM shapes are two wide and three deep with MapOffsetY=1.
	# CentredAnchor subtracts the offset and one row. The click at
	# (47,28) puts the door at (48,27), in the gap between the shops.
	for cell in [Vector2i(47,28), Vector2i(47,34), Vector2i(48,34), Vector2i(42,34), Vector2i(54,34)]:
		if not await tile(cell): return false
		await frames(10)
		var data := snapshot()
		if data.Objects.size() == before: continue
		if data.Objects.size() != before + 1: return stop("one new facility")
		for kind in TOILETS:
			var site := counter_in(data, kind)
			if site.is_empty(): continue
			toilet_type = int(kind)
			print("B03_FACILITY ", site.TypeId, " entrance=", site.Entrance, " path=", site.Path, " status=", site.Status)
			if site.Status != 0 or not data.Paths.any(func(pt): return pt.Y == site.Path.X and pt.X - 4 == site.Path.Y):
				return stop("open toilet next to the promenade")
			return true
		return stop("toilet registered at " + str(cell))
	return stop("space for toilet beside path")

func person_index(data: Dictionary) -> Dictionary:
	var people := {}
	for person in data.VisitorState.Visitors.People: people[int(person.Id)] = person
	return people

func effects(kind: int) -> Array:
	if kind == DRINKS: return DRINK
	if kind == ICE_CREAM: return FOOD
	return RELIEF

func stock(p: Dictionary) -> Array:
	return [int(p.Thirst), int(p.Hunger), int(p.Nausea), int(p.Litter), int(p.Toilet),
		int(p.Happiness), int(p.Purchases), int(p.Cash), int(p.Spent), int(p.Owed)]

func check_service(kind: int, site: Dictionary, old: Dictionary, a: Dictionary, b: Dictionary, turn: int) -> bool:
	var rules := effects(kind)
	var price := int(rules[0])
	var id := int(a.Id)
	var ticket := Vector2i(id, int(site.Ride.Id))
	if a.Owed != price or b.Owed != 0 or b.Cash != a.Cash - price or b.Spent != a.Spent + price:
		return stop("one settlement " + str([kind, id, stock(a), stock(b)]))
	if site.Ride.Customers != old.Ride.Customers + 1 or site.Ride.Takings != old.Ride.Takings + price:
		return stop("one receipt at counter " + str(kind))
	# 006118d0 and 00612740 precede the visitor's staggered 00619b50
	# need tick. A different phase gives an uncontaminated before/after pair.
	var admitted: bool = admissions.has(ticket)
	admissions.erase(ticket)
	if not admitted or (id & 3) == (turn & 3): return true
	var expected := [
		maxi(0, int(a.Thirst) - int(rules[2])), maxi(0, int(a.Hunger) - int(rules[3])),
		mini(100, int(a.Nausea) + int(rules[4])), mini(100, int(a.Litter) + int(rules[5])),
		mini(100, int(a.Toilet) + int(rules[6])), mini(100, int(a.Happiness) + int(rules[7])),
		int(a.Purchases) + 1, int(a.Cash) - price, int(a.Spent) + price, 0]
	if kind == toilet_type:
		expected[4] = 0
		expected[6] = int(a.Purchases)
		var reward := -20 if old.Ride.Cleanliness < 25 else int(a.Toilet * 0.5)
		if a.Nausea > 90:
			expected[2] = 0
			reward = -50
		expected[5] = clampi(int(a.Happiness) + reward, 0, 100)
		var clean := maxf(0.0, float(old.Ride.Cleanliness) - float(a.Toilet) * 0.05)
		# A handyman can finish cleaning after the same settlement.
		if absf(float(site.Ride.Cleanliness) - clean) > 0.001:
			if site.Ride.Cleanliness == 100: return true
			return stop("toilet cleanliness " + str([clean, site.Ride.Cleanliness]))
	if stock(b) != expected:
		return stop("effect stock " + str([kind, id, stock(a), expected, stock(b)]))
	# Require a real need to be relieved, even if an earlier sale clamped at zero.
	if (kind == DRINKS and a.Thirst == 0) or (kind == ICE_CREAM and a.Hunger == 0) or (kind == toilet_type and a.Toilet == 0):
		return true
	var visits: Dictionary = journeys.get_or_add(id, {})
	visits[kind] = turn
	if not effects_seen.has(kind) or visits.size() == 3:
		print("B03_EFFECT ", turn, " kind=", kind, " person=", id, " before=", stock(a), " after=", stock(b),
			" cleanliness=", [old.Ride.Cleanliness, site.Ride.Cleanliness], " visits=", visits)
	effects_seen[kind] = id
	return true

func check_turn(previous: Dictionary, now: Dictionary) -> bool:
	if now.Turn != previous.Turn + 1: return stop("consecutive park turns")
	var before := person_index(previous)
	var after := person_index(now)
	var by_ride := {}
	var gross := 0
	var admissions_now := 0
	var net := int(now.Account.Balance - previous.Account.Balance)
	for site in previous.VisitorState.Rides: by_ride[int(site.Ride.Id)] = site
	for site in now.VisitorState.Rides:
		var old = by_ride.get(int(site.Ride.Id))
		if not old: return stop("unchanged service roster")
		gross += int(site.Ride.Takings - old.Ride.Takings)
	if gross != now.VisitorState.Sales - previous.VisitorState.Sales:
		return stop("gross sales match all receipts")
	for id in after:
		if not before.has(id): continue
		var a = before[id]
		var b = after[id]
		if not a.Paid and b.Paid: admissions_now += 1
		if a.RideId != b.RideId or int(a.State) not in [17,20]: continue
		var old = by_ride.get(int(a.RideId))
		if not old: return stop("guest served by registered attraction")
		var kind := int(old.TypeId)
		if kind not in [DRINKS, ICE_CREAM, toilet_type]: continue
		if b.State == 20:
			if a.Cash != b.Cash or a.Spent != b.Spent or a.Owed != b.Owed:
				return stop("no payment while admitted " + str(id))
			if a.State == 17:
				admissions[Vector2i(id, int(a.RideId))] = now.Turn
			continue
		if a.State != 20: continue
		if b.State != 19: return stop("walk out after service " + str(id))
		var site := counter_in(now, kind)
		if not check_service(kind, site, old, a, b, int(now.Turn)): return false
	for kind in [DRINKS, ICE_CREAM, toilet_type]:
		var site := counter_in(now, kind)
		var old = by_ride[int(site.Ride.Id)]
		var served := int(site.Ride.Customers - old.Ride.Customers)
		if served == 0: continue
		var rules := effects(kind)
		receipts[kind] = int(receipts.get(kind, 0)) + served
		# Require a turn with just this sale, without admissions or other
		# balance changes, for each paid service and for the free facility.
		if not margins_seen.has(kind) and gross == rules[0] and admissions_now == 0 and net == rules[0] - rules[1]:
			margins_seen[kind] = net
			print("B03_LEDGER ", now.Turn, " kind=", kind, " gross=", gross, " net=", net, " accounts=", [previous.Account.Balance, now.Account.Balance])
	return true

func observe_services() -> bool:
	var previous := snapshot()
	var start := int(previous.Turn)
	for i in 8000:
		await frames(1)
		if loader.ParkTurn == previous.Turn: continue
		var now := snapshot()
		if not check_turn(previous, now): return false
		previous = now
		if effects_seen.size() == 3 and margins_seen.size() == 3: return true
		if (int(now.Turn) - start) % 200 == 0:
			print("B03_PROGRESS ", now.Turn, " receipts=", receipts, " effects=", effects_seen, " margins=", margins_seen)
	return stop("three proven services " + str([receipts, effects_seen, margins_seen]))

func verify_closed_access() -> bool:
	var panel: Control
	for point in [Vector2i(45, 27), Vector2i(46, 27), Vector2i(45, 28), Vector2i(46, 28)]:
		if not await tile(point): return false
		await frames(8)
		panel = control("Ride")
		if panel: break
		await key(KEY_ESCAPE)
	if not panel: return stop("drinks shop window")
	var price: HSlider = panel.find_child("Price", true, false)
	if not price or price.value != DRINK[0]: return stop("drinks price in shop window")
	var door: Button = panel.find_child("Open", true, false)
	if not await use(door, "close drinks shop"): return false
	var closed := counter_in(snapshot(), DRINKS)
	if closed.Status != 1: return stop("drinks counter closed")
	shot("182_closed")
	# A guest already served can finish. No fresh selection, queue,
	# boarding or receipt is possible once that final service drains.
	var until_turn := int(loader.ParkTurn) + 30
	if not await until(func(): return loader.ParkTurn >= until_turn, 180, "drain counter"): return false
	var baseline := snapshot()
	var empty := counter_in(baseline, DRINKS)
	var changed := {}
	var prior := person_index(baseline)
	var last := int(baseline.Turn) - 1
	for i in 520:
		if loader.ParkTurn != last:
			var now := snapshot()
			last = int(now.Turn)
			var site := counter_in(now, DRINKS)
			if site.Status != 1 or not site.Ride.Queue.is_empty() or site.Ride.Called != 0 or site.Ride.Customers != empty.Ride.Customers or site.Ride.Takings != empty.Ride.Takings:
				return stop("closed counter remains empty")
			for p in now.VisitorState.Visitors.People:
				var state := int(p.BeforeEmote if p.State == 8 else p.State)
				if p.RideId == site.Ride.Id and state in [13,14,15,16,17,20]:
					return stop("visitor trying closed counter " + str([p.Id, state]))
				var old = prior.get(int(p.Id))
				if old and old.Paid and old.Walker.Position != p.Walker.Position: changed[int(p.Id)] = true
			if last >= baseline.Turn + 100: break
		await frames(1)
	if last < baseline.Turn + 100 or changed.is_empty(): return stop("100 active turns while closed")
	print("B03_CLOSED ", baseline.Turn, " through ", last, " moving guests=", changed.size(), " receipts=", empty.Ride.Takings)
	shot("183_no_loop")
	if not await use(door, "reopen drinks shop"): return false
	if not await use(panel.find_child("Done", true, false), "leave drinks shop"): return false
	if counter_in(snapshot(), DRINKS).Status != 0: return stop("drinks counter reopened")
	var seen_turn := -1
	for i in 3600:
		await frames(1)
		if loader.ParkTurn == seen_turn: continue
		seen_turn = loader.ParkTurn
		var site := counter_in(snapshot(), DRINKS)
		if site.Ride.Customers == empty.Ride.Customers: continue
		if site.Ride.Customers != empty.Ride.Customers + 1 or site.Ride.Takings != empty.Ride.Takings + DRINK[0]:
			return stop("one paid drink after reopening")
		print("B03_REOPENED ", seen_turn, " customers=", site.Ride.Customers, " receipts=", site.Ride.Takings)
		return true
	return stop("new paying customer after reopening")
