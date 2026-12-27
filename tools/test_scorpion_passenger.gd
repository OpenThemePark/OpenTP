# Inc-17S.otpsave in an isolated Astra/arabian profile, fixed-fps 10.
# Use the menu and camera keys only. No injected park state or viewport camera.
extends "res://tools/test_campaign_replay.gd"

const PERSON := 512
const FARE := 25
# Arabian/scorps/car.MD2, seat 0x80 #1 at 0x2450, parent 0x22a8, then GameToGodot.
const SEAT := Vector3(0.057928, 2.452211, -0.353282)
var camera_ready := false

# JSON.parse_string produces floats. Array.has distinguishes 512.0 from 512.
func includes_passenger(ids: Array) -> bool:
	return ids.any(func(id): return int(id) == PERSON)

func focus_arena():
	# Same pan as the playable sponsorship test. Follow the passenger meanwhile.
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z, 4)
	await pan(KEY_Z, 35)
	camera_ready = true
	await pan(KEY_D, 29)

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"), "campaign"): return
	if not await use(control("tile1"), "Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]), "Astra"): return
	if not await use(control("EnterGame"), "resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return

	var park = JSON.parse_string(loader.CapturePark())
	var state = park.VisitorState
	var rides = state.Rides.filter(func(r): return r.TypeId == 3140)
	var people = state.Visitors.People.filter(func(p): return p.Id == PERSON)
	if park.Turn != 26174 or rides.size() != 1 or people.size() != 1 or not state.get("Bumpers"):
		return stop("Inc-17S Scorpions passenger at T26174")
	var start = rides[0].Ride
	var person = people[0]
	var pool = state.Bumpers
	if pool.Bindings.size() != 1 or pool.Bindings[0].TypeId != 3140 or pool.Bindings[0].VisitorRide != start.Id:
		return stop("arena bound to the saved ride")
	var arena := int(pool.Bindings[0].Index)
	var cars = pool.World.Vehicles.filter(func(v): return int(v.Ride) == arena and includes_passenger(v.Riders))
	var arenas = pool.World.Rides.filter(func(r): return int(r.Index) == arena)
	if arenas.size() != 1 or int(arenas[0].Type) != -15 or cars.size() != 1 or int(cars[0].Slot) != 0 or int(cars[0].Model) != 0:
		print("SCORPIONTRIP restore diagnostic ", arena, " arenas ", arenas, " cars ", pool.World.Vehicles, " matching ", cars.size())
		return stop("restored Scorpions car and seat")
	if start.Id != 9 or start.Customers != 26 or start.Takings != 650 or includes_passenger(start.Queue):
		return stop("sale baseline excludes the current passenger")
	if person.State != 20 or person.RideId != start.Id or person.Owed != FARE or person.Spent != 32 or person.Cash != 642 or person.RidesTried != 0:
		return stop("passenger restored aboard with one pending fare")
	print("SCORPIONTRIP aboard ", park.Turn, " passenger ", PERSON, " car ", cars[0].Slot, " debt ", person.Owed, " spent ", person.Spent, " sales ", start.Customers, " takings ", start.Takings)
	call_deferred("focus_arena")
	var first_native := Vector2(cars[0].X, cars[0].Y)
	var first_seat := Vector3.ZERO
	var first_screen := Vector3.INF
	var native_distance := 0.0
	var sprite_distance := 0.0
	var head_views := {}
	var matched := 0
	var max_error := 0.0
	var turned := false
	var two_views := false
	var paid_turn := -1
	var landing := Vector2.ZERO
	for i in 720:
		await process_frame
		var data = JSON.parse_string(loader.CapturePark())
		var s = data.VisitorState
		var now = s.Rides.filter(func(r): return r.TypeId == 3140)
		var group = s.Visitors.People.filter(func(p): return p.Id == PERSON)
		if now.size() != 1 or group.size() != 1 or not s.get("Bumpers"):
			return stop("Scorpions and passenger still present")
		var ride = now[0].Ride
		var p = group[0]
		var world = s.Bumpers.World
		var seated = world.Vehicles.filter(func(v): return includes_passenger(v.Riders))
		if ride.Id != start.Id or ride.Customers < start.Customers or ride.Takings - start.Takings != FARE * (ride.Customers - start.Customers):
			return stop("one 25-unit fare per completed Scorpions ride")
		if p.State == 20:
			if paid_turn >= 0 or p.RideId != ride.Id or includes_passenger(ride.Queue) or p.Owed != FARE or p.Spent != person.Spent or p.Cash != person.Cash or p.RidesTried != person.RidesTried:
				return stop("no payment before release")
			# 0069b5a0 can move the passenger to the release list before LETMEOFF.
			if seated.is_empty(): continue
			if seated.size() != 1 or int(seated[0].Ride) != arena or int(seated[0].Slot) != 0 or int(seated[0].Riders[0]) != PERSON:
				return stop("same passenger and car throughout the ride")
			var v = seated[0]
			var vehicle := loader.get_node_or_null("bumpers/boat_0") as Node3D
			var body := loader.get_node_or_null("visitors/visitor_512") as Sprite3D
			if not vehicle or not body: continue
			var marker: Vector3 = vehicle.global_transform * SEAT
			var error := marker.distance_to(body.global_position)
			var current = world.Rides.filter(func(r): return int(r.Index) == arena)
			if current.size() != 1: return stop("Scorpions arena preserved")
			if int(current[0].State) != 2 or not body.is_visible_in_tree() or not body.texture: continue
			var view := int(body.get_meta("dbg_head_frame", -1))
			if view < 0 or view >= 56 or body.flip_h or not is_equal_approx(body.pixel_size, 0.0685):
				return stop("rider head frame, scale and orientation")
			head_views[view] = true
			var mesh := vehicle.get_child(0) as MeshInstance3D
			if not mesh or not mesh.mesh or not mesh.is_visible_in_tree() or mesh.mesh.get_surface_count() == 0:
				return stop("visible Scorpions vehicle mesh")
			if not marker.is_equal_approx(body.global_position):
				print("SCORPIONTRIP marker mismatch ", data.Turn, " ", marker, " ", body.global_position, " ", error)
				return stop("sprite follows car.MD2 seat marker")
			max_error = maxf(max_error, error)
			if matched == 0: first_seat = body.global_position
			matched += 1
			turned = turned or v.Heading != cars[0].Heading
			native_distance = maxf(native_distance, first_native.distance_to(Vector2(v.X, v.Y)))
			sprite_distance = maxf(sprite_distance, first_seat.distance_to(body.global_position))
			if camera_ready and root.get_camera_3d() and root.get_camera_3d().is_position_in_frustum(body.global_position):
				if not first_screen.is_finite():
					first_screen = body.global_position
					shot("scorpion_1_moving")
					print("SCORPIONTRIP moving ", data.Turn, " ", v.X, " ", v.Y, " ", v.Heading, " sprite ", first_screen, " marker error ", error)
				elif not two_views and first_screen.distance_to(body.global_position) > 2.0:
					two_views = true
					shot("scorpion_2_moving")
					print("SCORPIONTRIP moved ", data.Turn, " ", v.X, " ", v.Y, " ", v.Heading, " sprite ", body.global_position, " marker error ", error)
			continue

		if seated.size() != 0 or p.Ridden[0] != ride.Id or p.RidesTried != person.RidesTried + 1 or p.Owed != 0 or p.Cash != person.Cash - FARE or p.Spent != person.Spent + FARE or ride.Customers <= start.Customers:
			return stop("one release, ride history and one payment by passenger 512")
		var walk := Vector2(p.Walker.Position.X, p.Walker.Position.Y)
		if paid_turn < 0:
			paid_turn = int(data.Turn)
			landing = walk
			print("SCORPIONTRIP released ", data.Turn, " state ", p.State, " spent ", p.Spent, " cash ", p.Cash, " customers ", ride.Customers, " takings ", ride.Takings, " matched ", matched, " native distance ", native_distance, " sprite distance ", sprite_distance, " turned ", turned, " two views ", two_views)
			if matched < 3 or not turned or native_distance < 614.4 or sprite_distance < 2.0 or not two_views:
				return stop("animated vehicle with the named passenger at two visible positions")
			print("SCORPIONTRIP max_seat_error ", max_error)
			shot("scorpion_3_exit")
		if data.Turn < paid_turn + 10 or p.State == 19 or p.RideId == ride.Id or walk == landing: continue
		var walker := loader.get_node_or_null("visitors/visitor_512") as Sprite3D
		if not walker or not walker.texture or not walker.is_visible_in_tree(): continue
		shot("scorpion_4_walking")
		print("HEADVIEWS scorpion ",head_views.keys())
		if head_views.size() < 2 or loader.get_node("visitors/visitor_512").has_meta("dbg_head_frame") or not is_equal_approx(loader.get_node("visitors/visitor_512").pixel_size, 0.1):
			return stop("head rotates on the ride and switches to a pedestrian on exit")
		print("SCORPIONTRIP complete ", data.Turn, " passenger ", PERSON, " walked ", walk.distance_to(landing), " spent ", p.Spent, " cash ", p.Cash, " owed ", p.Owed, " rides ", p.RidesTried, " customers ", ride.Customers, " takings ", ride.Takings)
		quit(1 if failed else 0)
		return
	return stop("complete Scorpions trip and return to the path")
