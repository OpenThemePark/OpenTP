# Menu resume from Inc-17Records. The first customer in line has a pending fare for
# the Palace ride when the previous train comes back empty.
extends "res://tools/test_palace_coaster.gd"

func build(m, park):
	var entries = park.VisitorState.Rides.filter(func(r):return r.TypeId==3180)
	if m.Number!=17 or entries.size()!=1 or entries[0].Ride.Queue.is_empty():return stop("Palace queue on disk")
	var site = loader.get_node("rides/apcoast")
	var train = loader.TrainOf(site)
	if not train or train.get_child_count()==0 or train.get_meta("track_loops",0)!=3:return stop("three loops and a visible train")
	var start = entries[0].Ride
	var person = park.VisitorState.Visitors.People.filter(func(p):return p.Id==start.Queue[0])[0]
	if person.RideId!=start.Id or person.State!=17 or person.Owed!=35 or entries[0].Train.Variables.VAR_LETMEON!=person.Id:return stop("Palace customer in line")
	var front = train.get_child(0)
	var first: Vector3 = front.global_position
	print("PALACETRIP queue ",park.Turn," passenger ",person.Id," sales ",start.Customers," first ",first)
	await centre_palace(Vector2(80,30))
	var aboard := false
	var low := INF
	var high := -INF
	var far := 0.0
	var upside_down := false
	var count := 0
	for i in 540:
		var data = JSON.parse_string(loader.CapturePark())
		var r = data.VisitorState.Rides.filter(func(t):return t.TypeId==3180)[0]
		var ride = r.Ride
		var group = data.VisitorState.Visitors.People.filter(func(p):return p.Id==person.Id)
		if group.size()!=1:return stop("named Palace passenger")
		var p = group[0]
		if p.State==20 and p.RideId==ride.Id:
			if p.Owed!=35 or p.Spent!=person.Spent or ride.Queue.has(p.Id) or not r.Train.Riders.has(p.Id):
				return stop("Palace seat assigned before payment")
			if not aboard:
				print("PALACETRIP aboard ",data.Turn," ",p.Id," ",r.Train.Riders)
				shot("249_palace_passenger")
				aboard=true
			if train.Running:
				var pos:Vector3=front.global_position
				high=maxf(high,pos.y)
				low=minf(low,pos.y)
				far=maxf(far,pos.distance_to(first))
				count+=1
				if not upside_down and front.global_basis.y.y<0:
					print("PALACETRIP loop ",data.Turn," ",pos," ",front.global_basis.y)
					# Observe the moving car itself, beyond the normal park camera.
					var view := Camera3D.new()
					root.add_child(view)
					view.look_at_from_position(pos+Vector3(32,13,24),pos)
					view.current=true
					await frames(2)
					shot("250_palace_loop")
					view.look_at_from_position(first+Vector3(182,140,126),first+Vector3(15,35,-52))
					await frames(2)
					shot("250_palace_ride")
					view.current=false
					view.queue_free()
					upside_down=true
		elif aboard and p.Ridden[0]==ride.Id:
			print("PALACETRIP exit ",data.Turn," ",p.Id," paid ",p.Spent-person.Spent," height ",high-low," displacement ",far," moving ",count," inverted ",upside_down," receipts ",ride.Takings)
			if not upside_down or high-low<20 or far<40 or count<3:return stop("moving train through the loops")
			if p.Owed!=0 or p.Spent!=person.Spent+35 or ride.Customers<=start.Customers or ride.Takings-start.Takings!=35*(ride.Customers-start.Customers) or r.Train.Riders.has(p.Id):
				return stop("exit and single payment of 35")
			shot("251_palace_exit")
			quit(1 if failed else 0)
			return
		await frames(5)
	return stop("Palace lap and return")
