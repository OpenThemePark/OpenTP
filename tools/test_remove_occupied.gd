# Run like test_campaign_replay.gd -- resume Astra <shots>, with a copy of
# the single Bellows park from "aboard" or "queue". Never touch the witness.
extends "res://tools/test_campaign_replay.gd"

func follow_guest(saved: Dictionary, _branch: String) -> bool:
	var start = saved.VisitorState
	var first = start.Rides[0].Ride
	var target = start.Visitors.People.filter(func(p): return p.State == 20 if first.Queue.is_empty() else p.Id == first.Queue[0])
	if target.is_empty(): return stop("occupied witness")
	for i in 4: await key(KEY_DOWN)
	# Approach the ride before the waiting guest boards.
	for down in [true, false]:
		var move := InputEventKey.new()
		move.keycode = KEY_Z
		move.pressed = down
		Input.parse_input_event(move)
		await frames(3 if down else 4)
	if not await use(label_button(["Demolish", "Démolir"]), "demolish"): return false
	var tile_on_ride := Vector2i(54,35)
	if not await tile(tile_on_ride): return false
	var live = JSON.parse_string(loader.CapturePark()).VisitorState
	var person = live.Visitors.People.filter(func(p): return p.Id == target[0].Id)
	if person.size() != 1 or person[0].RideId != first.Id: return stop("guest still targets Bellows")
	var previous = person[0]
	if not first.Queue.is_empty() and previous.Id not in live.Rides[0].Ride.Queue: return stop("still in queue")
	if first.Queue.is_empty() and previous.State != 20: return stop("still occupied")
	shot("29_occupied")
	if not await tile(tile_on_ride): return false
	if not await until(func(): return JSON.parse_string(loader.CapturePark()).VisitorState.Rides.is_empty(), 80, "ride removed"): return false
	var now = JSON.parse_string(loader.CapturePark()).VisitorState
	var same = now.Visitors.People.filter(func(p): return p.Id == previous.Id)
	if same.size() != 1 or same[0].Cash != previous.Cash or same[0].Spent != previous.Spent or now.Sales != live.Sales:
		return stop("same guest without exit sale")
	if now.Visitors.People.any(func(p): return p.RideId == first.Id or first.Id in p.Ridden):
		return stop("no stale ride reference")
	if previous.State == 20 and previous.Walker.Position != same[0].Walker.Position:
		return stop("reappeared at boarding position")
	shot("30_removed")
	log_step("demolished", "guest and cash retained", str([previous.Id, previous.State, same[0].State, same[0].Cash]))
	print("OCCUPIED_REMOVAL passed")
	return true
