# Run from a fresh profile with "queue Astra". Monitor every park turn from
# the first briefing, then follow the head of the first queue home after closing.
extends "res://tools/test_campaign_replay.gd"

var histories := {}
var last_turn := -1

func use(node: Control, name: String) -> bool:
	if name == "dismiss briefing": process_frame.connect(track_arrivals)
	return await super.use(node, name)

func track_arrivals():
	if loader.ParkTurn == last_turn: return
	last_turn = loader.ParkTurn
	var data = JSON.parse_string(loader.CapturePark())
	for p in data.VisitorState.Visitors.People:
		var records: Array = histories.get_or_add(p.Id, [])
		if records.is_empty() or records[-1].state != p.State or records[-1].paid != p.Paid:
			records.append({"turn":data.Turn, "state":p.State, "paid":p.Paid, "cash":p.Cash, "spent":p.Spent, "ride":p.RideId, "phase":data.VisitorState.Transport.Machine.Variables[1] if data.VisitorState.Transport else -1})

func follow_guest(saved: Dictionary, branch: String) -> bool:
	var start = saved.VisitorState.Rides[0]
	var id = start.Ride.Queue[0]
	var records: Array = histories[id]
	print("JOURNEY arrivals ",id," ",JSON.stringify(records))
	var first = records[0]
	if start.Script.Machine.Variables[2] != 5: return stop("Bellows capacity")
	if first.paid or first.state != 2 or first.phase != 2: return stop("named passenger from transport")
	var queue = records[-1]
	if not queue.paid or queue.spent != 10 or first.cash != queue.cash or queue.ride != start.Ride.Id: return stop("single admission and queue")
	if not records.any(func(r):return r.state == 13 and r.ride == start.Ride.Id):return stop("chose Bellows")
	if not await super.follow_guest(saved,branch):return false
	process_frame.disconnect(track_arrivals)
	var live = JSON.parse_string(loader.CapturePark())
	var entry = live.VisitorState.Rides[0]
	print("JOURNEY ride ",id," ",JSON.stringify(records)," ",entry.Script.Machine.Variables)
	if entry.Ride.Queue.has(id) or entry.Ride.Called == id or entry.Ride.Customers != 1 or entry.Ride.Takings != 10: return stop("ride and queue released")
	if not records.any(func(r):return r.state==20):return stop("riding observed")
	if not await use(control("giz_park"),"park"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"gates"):return false
	if not await use(control("OpenPark"),"close gates"):return false
	await key(KEY_ESCAPE)
	var last := -1
	var waiting := false
	for i in 5500:
		await frames(1)
		if last == loader.ParkTurn:continue
		last=loader.ParkTurn
		var data = JSON.parse_string(loader.CapturePark())
		var matches = data.VisitorState.Visitors.People.filter(func(p):return p.Id==id)
		var phase: int = data.VisitorState.Transport.Machine.Variables[1] if data.VisitorState.Transport else -1
		if matches.is_empty():
			if not waiting or phase!=4 or data.GateOpenRequested or data.VisitorState.Rides[0].Ride.Queue.has(id):return stop("depart in bus phase 4")
			print("JOURNEY departed ",id," ",data.Turn," ",phase)
			shot("171_departure")
			return true
		var person = matches[0]
		if person.Spent != 20 or person.Cash != first.cash-10: return stop("unchanged cash after exit")
		if person.State==30 and not waiting:
			waiting=true
			print("JOURNEY stop ",id," ",data.Turn," ",phase)
			shot("170_waiting")
	return stop("transport did not collect customer")
