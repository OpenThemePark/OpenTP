# R01, Science, Giant Waterwheel 1160. Use resume Astra with Inc-17's N save.
# The campaign menu replay compares positions, riders, pools and receipts at T0.
extends "res://tools/test_campaign_replay.gd"

const RIDER := 543
# wr_ring.MD2, seat helpers 0x80 #1..3, converted to Godot's Z direction.
const SEATS := [Vector3(2.2115605, 3.0844564, 0.19105646),
	Vector3(0.50970393, 3.0844564, 2.090001), Vector3(-1.9146359, 3.0844564, 1.0619024)]

func carries_guest(ids: Array) -> bool:
	return ids.any(func(id): return int(id) == RIDER)

func ring_shot(target: Vector3, name: String):
	var view := Camera3D.new()
	root.add_child(view)
	view.look_at_from_position(target + Vector3(15, 17, 15), target)
	view.current = true
	await frames(2) # Publish the temporary camera transform before force_draw.
	shot(name)
	view.current = false
	view.queue_free()

func check_promotion() -> bool:
	var path := "user://saves/Astra/science"
	var file := path.path_join(DirAccess.get_files_at(path)[0])
	var saved = JSON.parse_string(FileAccess.get_file_as_string(file))
	var state = saved.VisitorState
	var rides: Array = state.Rides.filter(func(r): return r.TypeId == 1160)
	var people: Array = state.Visitors.People.filter(func(p): return p.Id == RIDER)
	var pool = state.Bumpers
	var arenas: Array = pool.World.Rides.filter(func(a): return a.Type == -5)
	var rings: Array = pool.World.Vehicles.filter(func(v): return carries_guest(v.Riders))
	if saved.Turn != 25048 or rides.size() != 1 or people.size() != 1 or arenas.size() != 1 or rings.size() != 1:
		return stop("Waterwheel T0 [turn, rides, people, circuits, rings] " + str([saved.Turn, rides.size(), people.size(), arenas.size(), rings.size()]))
	var start = rides[0].Ride
	var person = people[0]
	var circuit = arenas[0]
	var ring = rings[0]
	var bindings: Array = pool.Bindings.filter(func(b): return b.TypeId == 1160 and b.VisitorRide == start.Id and b.Index == circuit.Index)
	if bindings.size() != 1 or not bindings[0].CircuitAnimation or circuit.State != 2 or circuit.SpeedPercent != 75 or rides[0].Status != 0:
		return stop("active Waterwheel at speed 75")
	if start.Id != 8 or ring.Ride != circuit.Index or ring.Model != 0 or ring.Slot != 10 or ring.Riders.map(func(id): return int(id)) != [543,531,270]:
		return stop("three named riders and their Waterwheel seats")
	if person.State != 20 or person.RideId != start.Id or person.Owed != 25 or person.ChainIndex != -1 or carries_guest(start.Queue):
		return stop("Waterwheel rider 543 aboard with an unpaid fare of 25")
	if start.Customers != 21 or start.Takings != 525 or person.Ridden[0] == start.Id:
		return stop("Waterwheel receipts at T0")
	var route := loader.get_node_or_null("rides/wateride/Circuit")
	var boat := loader.get_node_or_null("bumpers/boat_%d" % ring.Slot) as Node3D
	if not route or not route.get_meta("running", false) or not boat or boat.get_child_count() == 0:
		return stop("restored Waterwheel section animation and ring node")
	var mesh := boat.get_child(0) as MeshInstance3D
	if not mesh or not mesh.mesh or mesh.mesh.get_surface_count() == 0 or not mesh.is_visible_in_tree() or str(mesh.get_meta("dbg_model", "")).to_lower() != "wr_ring.md2":
		return stop("visible Waterwheel wr_ring.md2")
	var riders: Array[Sprite3D] = []
	for id in ring.Riders:
		var body := loader.get_node_or_null("visitors/visitor_%d" % id) as Sprite3D
		if not body: return stop("visible Waterwheel rider %d" % id)
		riders.append(body)
	var first := boat.global_position
	var initial_axis := boat.global_basis.z
	var last := first
	var distance := 0.0
	var far := 0.0
	var least_dot := 1.0
	var head_views := {}
	var matched := 0
	var max_error := 0.0
	var moving := 0
	var seen_turn := false
	var departed := false
	var targets := {}
	print("WATERTRIP restored ", saved.Turn, " active ", loader.ParkTurn, " rider ", RIDER, " seats ", ring.Riders, " fare ", person.Owed, " receipts ", start.Takings)
	for sample in 240:
		var data = JSON.parse_string(loader.CapturePark())
		var ride = data.VisitorState.Rides.filter(func(r): return r.TypeId == 1160)[0].Ride
		var group: Array = data.VisitorState.Visitors.People.filter(func(p): return p.Id == RIDER)
		var vehicles: Array = data.VisitorState.Bumpers.World.Vehicles.filter(func(v): return carries_guest(v.Riders))
		if group.size() != 1 or ride.Id != start.Id or ride.Takings - start.Takings != person.Owed * (ride.Customers - start.Customers):
			return stop("one Waterwheel fare for each released passenger")
		var p = group[0]
		if p.State == 20 and p.RideId == start.Id:
			if p.Owed != person.Owed or p.Spent != person.Spent or p.Cash != person.Cash or p.ChainIndex != -1 or carries_guest(ride.Queue):
				return stop("no payment while on the water")
			# The ring disappears before the script releases its three riders individually.
			if vehicles.is_empty():
				departed = true
			else:
				var v = vehicles[0]
				if departed or vehicles.size() != 1 or v.Slot != ring.Slot or v.Model != ring.Model or v.Ride != circuit.Index or v.Riders != ring.Riders or not is_instance_valid(boat):
					return stop("Waterwheel passengers retain their assigned ring and seats")
				targets[int(v.Target)] = true
				var pos := boat.global_position
				var step := pos.distance_to(last)
				if step > 0.1: moving += 1
				distance += step
				far = maxf(far, pos.distance_to(first))
				least_dot = minf(least_dot, initial_axis.dot(boat.global_basis.z))
				last = pos
				for i in riders.size():
					var sprite := riders[i]
					var seat: Vector3 = boat.global_transform * SEATS[i]
					var view := int(sprite.get_meta("dbg_head_frame", -1))
					if view < 0 or view >= 56 or sprite.flip_h or not is_equal_approx(sprite.pixel_size, 0.0685):
						return stop("rider head frame, scale and orientation")
					head_views[view] = true
					var error := sprite.global_position.distance_to(seat)
					if not sprite.is_visible_in_tree() or not sprite.texture or not sprite.global_position.is_equal_approx(seat):
						return stop("Waterwheel current seat %d at turn %d, error %s" % [i + 1, data.Turn, error])
					max_error = maxf(max_error, error)
				matched += 1
				if matched == 6: await ring_shot(boat.global_position, "r01_waterwheel_riders")
				if not seen_turn and far > 35 and least_dot < 0:
					seen_turn = true
					await ring_shot(boat.global_position, "r01_waterwheel_turn")
		elif p.Ridden[0] == start.Id:
			if not vehicles.is_empty() or p.Owed != 0 or p.Spent - person.Spent != 25 or person.Cash - p.Cash != 25 or p.RidesTried != person.RidesTried + 1 or ride.Customers <= start.Customers:
				return stop("Waterwheel exit [vehicles, debt, spent, cash, rides, customers] " + str([vehicles.size(), p.Owed, p.Spent, p.Cash, p.RidesTried, ride.Customers]))
			if not seen_turn or targets.size() < 3 or distance < 60 or moving < 10 or matched < 10:
				return stop("Waterwheel movement [distance, displacement, min dot, moves, seats, targets] " + str([distance, far, least_dot, moving, matched, targets.size()]))
			await frames(4)
			var after = JSON.parse_string(loader.CapturePark())
			var released = after.VisitorState.Visitors.People.filter(func(t): return t.Id == RIDER)[0]
			if released.State == 20 or released.ChainIndex < 0 or released.Spent != p.Spent or released.Cash != p.Cash or released.RidesTried != p.RidesTried or not riders[0].is_visible_in_tree():
				return stop("Waterwheel rider back on foot without a second charge")
			await ring_shot(riders[0].global_position, "r01_waterwheel_exit")
			print("HEADVIEWS wateride ",head_views.keys())
			if head_views.size() < 2 or riders[0].has_meta("dbg_head_frame") or not is_equal_approx(riders[0].pixel_size, 0.1):
				return stop("head rotates on the ride and switches to a pedestrian on exit")
			print("WATERTRIP exit ", after.Turn, " rider ", RIDER, " paid ", p.Spent - person.Spent, " rides ", released.RidesTried - person.RidesTried, " customers ", ride.Customers, " receipts ", ride.Takings, " distance ", distance, " displacement ", far, " min_dot ", least_dot, " moving ", moving, " all_three_seated ", matched, " targets ", targets.size(), " max_seat_error ", max_error)
			return true
		else:
			return stop("Waterwheel rider left without a completed ride")
		await frames(3)
	return stop("ring returned and Waterwheel rider 543 exited")
