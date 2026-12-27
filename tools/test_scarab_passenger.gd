# R01, Inc-17Records. Resume Astra's L checkpoint, turn 31591, from the menu.
# test_arabian_scorpions compares the whole restored visitor/vehicle state at T0.
extends "res://tools/test_palace_coaster.gd"

# gk_red.MD2, seat 1 of kind 0x80, with Z reflected into Godot space.
const RED_SEAT := Vector3(0.029651701, 2.406594, -0.82543427)
const DRIVER := 591

# JSON.parse_string stores ids as floats. Array.has requires the same Variant type.
func scarab_driver(ids: Array) -> bool:
	return ids.any(func(id): return int(id) == DRIVER)

func scarab_shot(target: Vector3, name: String):
	var view := Camera3D.new()
	root.add_child(view)
	view.look_at_from_position(target + Vector3(18, 14, 21), target)
	view.current = true
	await frames(2) # Publish the temporary camera transform before force_draw.
	shot(name)
	view.current = false
	view.queue_free()

func build(m, park):
	var entries: Array = park.VisitorState.Rides.filter(func(r): return r.TypeId == 3150)
	var people: Array = park.VisitorState.Visitors.People.filter(func(p): return p.Id == DRIVER)
	var pool = park.VisitorState.Bumpers
	var arenas: Array = pool.World.Rides.filter(func(a): return a.Type == -4)
	var cars: Array = pool.World.Vehicles.filter(func(v): return scarab_driver(v.Riders))
	if m.Number != 17 or entries.size() != 1 or people.size() != 1 or arenas.size() != 1 or cars.size() != 1:
		return stop("Scarabs T0 [mission, rides, people, circuits, karts] " + str([m.Number, entries.size(), people.size(), arenas.size(), cars.size()]))
	var start = entries[0].Ride
	var person = people[0]
	var circuit = arenas[0]
	var car = cars[0]
	var bindings: Array = pool.Bindings.filter(func(b): return b.TypeId == 3150 and b.VisitorRide == start.Id and b.Index == circuit.Index)
	if bindings.size() != 1 or car.Ride != circuit.Index or car.Model != 0 or car.Slot != 8 or circuit.State != 2 or circuit.Aboard != 4:
		return stop("red kart of the four-car race on disk")
	if entries[0].Status != 0 or person.State != 20 or person.RideId != start.Id or person.Owed != 25 or person.ChainIndex != -1 or scarab_driver(start.Queue):
		return stop("Scarabs driver aboard with one unpaid fare")
	if start.Customers != 9 or start.Takings != 225 or person.Ridden[0] == start.Id:
		return stop("Scarabs receipts before the resumed race")
	var sprite := loader.get_node_or_null("visitors/visitor_%d" % DRIVER) as Sprite3D
	var kart := loader.get_node_or_null("bumpers/boat_%d" % car.Slot) as Node3D
	if not sprite or not kart or kart.get_child_count() == 0:
		return stop("Scarabs restored nodes [driver, kart] " + str([sprite, kart]))
	var mesh := kart.get_child(0) as MeshInstance3D
	if not mesh or not mesh.mesh or mesh.mesh.get_surface_count() == 0 or not mesh.is_visible_in_tree() or str(mesh.get_meta("dbg_model", "")).to_lower() != "gk_red.md2":
		return stop("red kart mesh " + str(mesh.get_meta("dbg_model", "") if mesh else null))
	var first := kart.global_position
	var initial_axis := kart.global_basis.z
	var last := first
	var distance := 0.0
	var far := 0.0
	var least_dot := 1.0
	var head_views := {}
	var attached := 0
	var max_error := 0.0
	var moving := 0
	var seen_turn := false
	var lap_progress := false
	var departed := false
	print("SCARABTRIP restored ", park.Turn, " active ", loader.ParkTurn, " driver ", DRIVER, " slot ", car.Slot, " fare ", person.Owed, " receipts ", start.Takings, " duration ", car.Duration)
	for sample in 240:
		var data = JSON.parse_string(loader.CapturePark())
		var ride = data.VisitorState.Rides.filter(func(r): return r.TypeId == 3150)[0].Ride
		var group: Array = data.VisitorState.Visitors.People.filter(func(p): return p.Id == DRIVER)
		var vehicles: Array = data.VisitorState.Bumpers.World.Vehicles.filter(func(v): return scarab_driver(v.Riders))
		if group.size() != 1 or ride.Id != start.Id or ride.Takings - start.Takings != person.Owed * (ride.Customers - start.Customers):
			return stop("named Scarabs driver and one fare per customer")
		var p = group[0]
		if p.State == 20 and p.RideId == start.Id:
			if p.Owed != person.Owed or p.Spent != person.Spent or p.Cash != person.Cash or p.ChainIndex != -1 or scarab_driver(ride.Queue):
				return stop("no payment while racing")
			# BUMP 2 may hand off a finished driver to the RSE before VAR_LETMEOFF.
			if vehicles.is_empty():
				departed = true
			else:
				var v = vehicles[0]
				if departed or vehicles.size() != 1 or v.Slot != car.Slot or v.Model != car.Model or v.Ride != circuit.Index or not is_instance_valid(kart):
					return stop("same driver, kart and vehicle slot throughout the race")
				var pos := kart.global_position
				var step := pos.distance_to(last)
				if step > 0.1:
					moving += 1
				distance += step
				far = maxf(far, pos.distance_to(first))
				least_dot = minf(least_dot, initial_axis.dot(kart.global_basis.z))
				last = pos
				if v.Duration != car.Duration:
					lap_progress = true
				var seat := kart.global_transform * RED_SEAT
				var view := int(sprite.get_meta("dbg_head_frame", -1))
				if view < 0 or view >= 56 or sprite.flip_h or not is_equal_approx(sprite.pixel_size, 0.0685):
					return stop("rider head frame, scale and orientation")
				head_views[view] = true
				var error := sprite.global_position.distance_to(seat)
				if not sprite.is_visible_in_tree() or not sprite.texture or not sprite.global_position.is_equal_approx(seat):
					return stop("Scarabs current seat at turn %d, error %s" % [data.Turn, error])
				max_error = maxf(max_error, error)
				attached += 1
				if attached == 1:
					await scarab_shot(kart.global_position, "r01_scarab_driver")
				if not seen_turn and far > 50 and least_dot < 0:
					seen_turn = true
					await scarab_shot(kart.global_position, "r01_scarab_turn")
		elif p.Ridden[0] == start.Id:
			if not vehicles.is_empty() or p.Owed != 0 or p.Spent - person.Spent != 25 or person.Cash - p.Cash != 25 or p.RidesTried != person.RidesTried + 1 or ride.Customers <= start.Customers:
				return stop("Scarabs exit [vehicles, debt, spent, cash, rides, customers] " + str([vehicles.size(), p.Owed, p.Spent, p.Cash, p.RidesTried, ride.Customers]))
			if not seen_turn or not lap_progress or distance < 200 or moving < 10 or attached < 10:
				return stop("Scarabs lap, direction changes and a visible driver at the red seat: %s" % str([distance, far, least_dot, moving, attached, lap_progress]))
			await frames(4)
			var after = JSON.parse_string(loader.CapturePark())
			var released = after.VisitorState.Visitors.People.filter(func(t): return t.Id == DRIVER)[0]
			if released.State == 20 or released.ChainIndex < 0 or released.Spent != p.Spent or released.Cash != p.Cash or released.RidesTried != p.RidesTried or not sprite.is_visible_in_tree():
				return stop("Scarabs driver back on foot without a second charge")
			await scarab_shot(sprite.global_position, "r01_scarab_exit")
			print("HEADVIEWS scarab ",head_views.keys())
			if head_views.size() < 2 or sprite.has_meta("dbg_head_frame") or not is_equal_approx(sprite.pixel_size, 0.1):
				return stop("head rotates on the ride and switches to a pedestrian on exit")
			print("SCARABTRIP exit ", after.Turn, " driver ", DRIVER, " paid ", p.Spent - person.Spent, " rides ", released.RidesTried - person.RidesTried, " customers ", ride.Customers, " receipts ", ride.Takings, " distance ", distance, " displacement ", far, " min_dot ", least_dot, " moving ", moving, " seated ", attached, " max_seat_error ", max_error)
			quit(1 if failed else 0)
			return
		else:
			return stop("Scarabs driver left without a completed ride")
		await frames(10)
	return stop("red kart returned and its driver exited")
