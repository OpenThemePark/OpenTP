# Resume Z with both travel files. Inspect the remaining Science sites and
# return to Water through the atlas. Both parks must keep their own receipts.
extends "res://tools/test_husky_photos.gd"

func reward_kept(m) -> bool:
	return m.Number == 17 and not m.Here and m.ChallengeStage(PHOTOS) == 4 and m.GoldenTickets == 2 and m.SharesOwned == 13250

func play_expanded(m, park):
	await frames(120)
	if not reward_kept(m): return stop("start after photos")
	if not await travel("science", "AtlasPrevious", 4): return
	await frames(120)
	if not reward_kept(m): return stop("photo shares in Science")
	var science = JSON.parse_string(loader.CapturePark())
	print("TRANSFER Science ", science.Turn, " ", science.Account.Balance, " ", science.Staff.map(func(a):return [a.Role,a.Ability]))
	for key in ["tourride", "wateride"]:
		var site = loader.get_node_or_null("rides/" + key)
		if not site: return stop("Science " + key)
		var cells = site.get_meta("special_footprint", [])
		print("TRANSFER ", key, " ", site.global_position, " ", cells, " shaded ", cells.filter(func(c):return loader.ParkShadeAt(c) < 1).size())
	if not await save_checkpoint("F"): return
	shot("161_science")
	if not await travel("water", "AtlasNext", 3): return
	await frames(120)
	var now = JSON.parse_string(loader.CapturePark())
	var counter = booth_entry(now)
	var ride = husky_entry(now)
	if not counter or not ride or counter.Ride.get("PhotoParentId",0) != ride.Ride.Id or ride.Ride.get("PhotoBoothId",0) != counter.Ride.Id:
		return stop("booth after travel")
	if not reward_kept(m) or counter.Ride.Takings < booth_entry(park).Ride.Takings or ride.Ride.Customers < husky_entry(park).Ride.Customers:
		return stop("sales and campaign after travel")
	print("TRANSFER Water ", now.Turn, " ", counter.Ride.Customers, " ", counter.Ride.Takings, " ", m.GoldenTickets, " ", m.SharesOwned)
	shot("162_water")
	quit(0)
