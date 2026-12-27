# Water. Accept Sales of Photographs through the challenge letter.
# X is linked, Y is in progress and Z is won. Use V and the two travel parks.
extends "res://tools/test_husky.gd"

const BOOTH := 2500

func booth_entry(data):
	var entries = data.VisitorState.Rides.filter(func(r): return r.TypeId == BOOTH)
	return entries[0] if entries.size() == 1 else null

func play_expanded(m, park):
	var dir := "user://saves/Astra/water"
	var saved = JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(DirAccess.get_files_at(dir)[0])))
	for field in ["Turn", "Account", "Campaign", "Paths", "Objects", "Staff", "GateOpenRequested", "VisitorState"]:
		if park[field] != saved[field]: return stop("T0 photos " + field)
	await frames(120)
	if m.Number != 17 or m.Here or m.ChallengeStage(25) != 4: return stop("Water after Sleigh Swing")
	print("PHOTOS state ", m.ChallengeStage(PHOTOS), " ", m.GoldenTickets, " ", m.SharesOwned)
	if m.ChallengeStage(PHOTOS) == 4:
		if m.SharesOwned != 13250 or m.GoldenTickets != 2: return stop("one photo win")
		print("PHOTOS restored win")
		quit(0)
		return
	if m.GoldenTickets != 1 or m.SharesOwned != 12550: return stop("Husky purchase")
	for i in 4: await key(KEY_DOWN)
	await frame_site(Vector2(78,18))
	var target = loader.get_node("rides/husky")
	if not booth_entry(park):
		var screen := root.get_camera_3d().unproject_position(target.global_position)
		await click(screen)
		await frames(8)
		shot("157_buy_photo")
		if not await use(control("PhotoBooth"), "ride photo booth"): return
		await key(KEY_W)
		await key(KEY_W)
		var before: int = loader.ParkBalance
		if not await tile(Vector2i(81,16)): return
		print("PHOTOS purchase ", before - loader.ParkBalance)
		if before - loader.ParkBalance != 600: return stop("booth upgrade cost")
		await frames(40)
		shot("158_booth")
		var now = JSON.parse_string(loader.CapturePark())
		var sites = now.Objects.filter(func(o): return o.TypeId == BOOTH)
		print("PHOTOS objects ", sites, " rides ", now.VisitorState.Rides.map(func(r): return r.TypeId))
		if sites.size()!=1 or not sites[0].has("PhotoParent"): return stop("one linked booth")
		if not booth_entry(now): return stop("reachable photo booth")
		await click(root.get_camera_3d().unproject_position(target.global_position))
		await frames(8)
		var dialog := control("Ride")
		if not dialog or dialog.find_child("PhotoBooth", true, false): return stop("no second booth")
		if not await use(dialog.find_child("Done", true, false), "close ride"): return
		if not await save_checkpoint("X"): return
	var live = JSON.parse_string(loader.CapturePark())
	var counter = booth_entry(live)
	var parent = husky_entry(live)
	if not counter or not parent or counter.Ride.get("PhotoParentId",0) != parent.Ride.Id or parent.Ride.get("PhotoBoothId",0) != counter.Ride.Id:
		return stop("two way photo link")
	if m.ChallengeStage(PHOTOS) == 1:
		if not await take_offer(m, PHOTOS, "photographs"): return
	if m.ChallengeStage(PHOTOS) not in [2,3]: return stop("photo run")
	var done: bool = m.ChallengeStage(PHOTOS) == 3
	for i in 180:
		await frames(24)
		if i % 8 == 0 or m.ChallengeStage(PHOTOS) in [1,4]:
			var data = JSON.parse_string(loader.CapturePark())
			var ride = husky_entry(data).Ride
			var booth = booth_entry(data).Ride
			var totals = data.Campaign.filter(func(e): return e.Section == "offers-water" and e.Key in ["26.value","26.second"])
			print("PHOTOS count ", data.Turn, " ", m.ChallengeStage(PHOTOS), " ", ride.Customers, " ", booth.Customers, " ", booth.Takings, " ", totals.map(func(e):return e.Value), " ", m.SharesOwned, " ", m.GoldenTickets)
			if booth.Takings != 40 * booth.Customers: return stop("receipts per photo")
		if not done and m.ChallengeStage(PHOTOS)==3:
			done=true
			shot("159_sales")
			if not await save_checkpoint("Y"): return
		if m.ChallengeStage(PHOTOS) in [1,4]: break
	if m.ChallengeStage(PHOTOS)!=4 or m.SharesOwned!=13250 or m.GoldenTickets!=2: return stop("photo reward")
	shot("160_photo_win")
	if not await save_checkpoint("Z"): return
	print("PHOTOS won")
	quit(0)
