# Fresh XDG_DATA_HOME, virtual X11 display, --fixed-fps 30 --disable-render-loop
# --script res://tools/test_occupied_demolition.gd -- queue Astra <empty capture dir>
# The campaign replay creates the profile, builds Bellows and saves the queue.
# Only mouse and keyboard input change the park. The final save has suffix B.
extends "res://tools/test_campaign_replay.gd"

const BELLOWS := Vector2i(54, 35)
const RIDING := 0x14
const LEAVING_RIDE := 0x13

var rapid := false

# Bellows can finish its cycle during the normal eight-frame waits between
# button presses. Keep both mouse edges and dispatch them on successive frames.
func click(at: Vector2):
	if not rapid:
		await super.click(at)
		return
	root.warp_mouse(at)
	var move := InputEventMouseMotion.new()
	move.position = at
	move.global_position = at
	root.push_input(move,true)
	for down in [true,false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = down
		button.position = at
		button.global_position = at
		root.push_input(button,true)
		await frames(1)

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 3 or args[0] != "queue":
		print("Expected: queue <new player> <empty capture dir>")
		quit(2)
		return
	await super.run()

func guest(park: Dictionary, id: int) -> Dictionary:
	var found: Array = park.VisitorState.Visitors.People.filter(func(p): return p.Id == id)
	return found[0] if found.size() == 1 else {}

func seated(park: Dictionary, ride_id: int, id: int) -> bool:
	var entry = park.VisitorState.Rides
	if entry.size() != 1 or entry[0].TypeId != 1100 or entry[0].Ride.Id != ride_id: return false
	var person := guest(park, id)
	if person.is_empty() or person.State != RIDING or person.RideId != ride_id: return false
	if not person.Paid or person.Owed <= 0 or person.ChainIndex != -1: return false
	if id in entry[0].Ride.Queue or entry[0].Script == null: return false
	return entry[0].Script.Machine.Bouncing.filter(func(seat): return seat.Person == id).size() == 1

func cleared(park: Dictionary, ride_id: int) -> bool:
	if not park.Objects.is_empty() or not park.VisitorState.Rides.is_empty(): return false
	for person in park.VisitorState.Visitors.People:
		if person.RideId == ride_id or person.get("PhotoTargetId", 0) == ride_id or ride_id in person.Ridden:
			return false
		if person.State == RIDING: return false
	return true

func follow_guest(saved: Dictionary, _branch: String) -> bool:
	if saved.Objects.size() != 1 or saved.Objects[0].TypeId != 1100 or saved.VisitorState.Rides.size() != 1:
		return stop("one connected Bellows")
	var original = saved.VisitorState.Rides[0]
	if original.Status != 0 or original.Ride.Queue.is_empty(): return stop("open ride with a queue")
	var ride_id := int(original.Ride.Id)
	var id := int(original.Ride.Queue[0])
	var queued := guest(saved, id)
	if queued.is_empty() or not queued.Paid or queued.RideId != ride_id: return stop("named paying guest")

	# Wait for the person dispatcher AND the RSE bounce slot. A pending
	# VAR_LETMEON alone is still admission and exercises a different branch.
	if not await until(func(): return seated(JSON.parse_string(loader.CapturePark()), ride_id, id),
			3600, "queue head aboard Bellows"): return false
	# Wait for the loaded ride to start, beyond the boarding interval.
	var first_boarding: int = loader.ParkTurn
	if not await until(func():return loader.ParkTurn >= first_boarding + 45, 550, "in motion"):return false
	var aboard: Dictionary = JSON.parse_string(loader.CapturePark())
	if not seated(aboard,ride_id,id):return stop("riding after boarding interval")
	var rider := guest(aboard, id)
	if rider.Cash != queued.Cash or rider.Spent != queued.Spent: return stop("no sale on boarding")
	print("B05 aboard ", JSON.stringify([aboard.Turn, ride_id, id, rider.Walker.Position, rider.Owed]))
	shot("174_aboard")
	rapid = true

	# 005e4cb0/005e3cc0 stop new admissions. A rider already aboard
	# normally settles on VAR_LETMEOFF (00619980), not on the close click.
	if not await tile(BELLOWS): return false
	var panel := control("Ride")
	if not panel: return stop("Bellows settings")
	if not await use(panel.find_child("Open", true, false), "close occupied Bellows"): return false
	var closed: Dictionary = JSON.parse_string(loader.CapturePark())
	if not seated(closed, ride_id, id) or closed.VisitorState.Rides[0].Status != 1:
		return stop("closed while the same guest is still seated")
	shot("175_closed")
	if not await use(panel.find_child("Done", true, false), "dismiss settings"): return false
	if not await use(label_button(["Demolish", "Démolir"]), "demolish"): return false
	if not await tile(BELLOWS): return false
	var before: Dictionary = JSON.parse_string(loader.CapturePark())

	print("B05 preview ",JSON.stringify([before.Turn, before.VisitorState.Rides.size(), before.VisitorState.Rides[0].Status if before.VisitorState.Rides else -1,guest(before,id).State,guest(before,id).RideId,guest(before,id).Owed,guest(before,id).Cash]))
	if not seated(before, ride_id, id) or before.VisitorState.Rides[0].Status != 1:
		return stop("demolition preview keeps the closed ride occupied")
	var entry = before.VisitorState.Rides[0]
	if before.Objects != aboard.Objects or entry.Ride.Customers != original.Ride.Customers or entry.Ride.Takings != original.Ride.Takings:
		return stop("preview left the ride, queue and receipts intact")
	print("B05 closed ", JSON.stringify([before.Turn, entry.Status, ride_id, id, entry.Ride.Queue, before.VisitorState.Sales]))
	shot("176_demolition_preview")

	# Confirm at the same pointer position. Observe the first simulation
	# turn after the click, before the next walk can obscure reappearance.
	var at := root.get_mouse_position()
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.position = at
		event.global_position = at
		root.push_input(event, true)
		await frames(1)
	if not await until(func(): return loader.ParkTurn > before.Turn, 40, "first turn after demolition"): return false
	rapid = false
	var after: Dictionary = JSON.parse_string(loader.CapturePark())
	if after.Turn != before.Turn + 1: return stop("missed first post-demolition turn")
	if not cleared(after, ride_id) or after.Paths != before.Paths: return stop("ride and queue gone, public paths intact")

	# 005de7dd..005de829 sends event 0x0a. 0060d120 checks target +204.
	# 0060d14b..0060d18a restores state 0x14 locally with no exit sale.
	# State 6 can dispatch again within the same park turn. 0060d1f4..0060d215
	# clears the matching ridden slots and their paired refusal entries.
	for prior in before.VisitorState.Visitors.People:
		var same := guest(after, int(prior.Id))
		if same.is_empty(): return stop("retained guest %d exactly once" % int(prior.Id))
		for slot in prior.Ridden.size():
			if prior.Ridden[slot] == ride_id and same.Refused[slot] != 0:
				return stop("paired ride history slot cleared")
	var returned := guest(after, id)
	if returned.RideId != 0 or returned.State == LEAVING_RIDE or returned.ChainIndex < 0 or returned.Walker.Position != rider.Walker.Position:
		return stop("rider back at the boarding position, not at the exit")
	if returned.Cash != rider.Cash or returned.Spent != rider.Spent or after.VisitorState.Sales != aboard.VisitorState.Sales:
		return stop("no charge or sale from closure or demolition")
	var body := loader.get_node_or_null("visitors/visitor_%d" % id) as Sprite3D
	if not body or not body.is_visible_in_tree() or not body.texture: return stop("returned visitor is drawn")
	print("B05 returned ", JSON.stringify([after.Turn, id, returned.State, returned.Walker.Position, returned.Cash, returned.Spent, after.VisitorState.Sales]))
	shot("177_returned")

	# Allow the original 30-second ride cycle to expire. A delayed handoff
	# must not charge the passenger or restore a reference to the old ride.
	if not await until(func(): return loader.ParkTurn >= after.Turn + 160, 2400, "past original release"): return false
	var later: Dictionary = JSON.parse_string(loader.CapturePark())
	var survivor := guest(later, id)
	if survivor.is_empty() or not cleared(later, ride_id) or later.VisitorState.Sales != aboard.VisitorState.Sales:
		return stop("guest present, ride absent, no delayed sale")
	if survivor.Cash != rider.Cash or survivor.Spent != rider.Spent: return stop("no delayed charge")
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	if not await save_checkpoint("B"): return false
	print("B05 OCCUPIED_DEMOLITION passed ", JSON.stringify([id, ride_id, before.Turn, after.Turn, later.Turn]))
	return true
