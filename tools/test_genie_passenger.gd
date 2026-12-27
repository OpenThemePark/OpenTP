# Resume the unmodified Inc-17Finale save from the menu. The previous
# passenger is riding, the next is still in line, neither has paid.
extends "res://tools/test_palace_coaster.gd"

func spinner_pose(site: Node) -> Array:
	var result := []
	for mesh in site.find_children("*","MeshInstance3D",true,false):
		if mesh.mesh and mesh.is_visible_in_tree() and not mesh.get_parent().name.begins_with("hoarding"):
			for surface in mesh.mesh.get_surface_count():
				var vertices: PackedVector3Array = mesh.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]
				for v in vertices: result.append(mesh.to_global(v))
	return result

func build(m, park):
	var initial = park.VisitorState.Rides.filter(func(r):return r.TypeId==3109)
	if initial.size()!=1 or initial[0].Status!=0 or not park.GateOpenRequested or m.Number!=17:
		return stop("operating Genie Spinner")
	var start = initial[0].Ride
	if start.Queue.is_empty(): return stop("next Genie passenger in line at T0")
	var people: Array = park.VisitorState.Visitors.People
	var next = people.filter(func(p):return p.Id==start.Queue[0])[0]
	var riding = people.filter(func(p):return p.RideId==start.Id and p.State==20)
	if riding.size()!=1 or riding[0].Owed!=25 or next.Owed!=0 or next.RideId!=start.Id:
		return stop("one rider and one waiting for the Genie")
	print("SPINNER start ",park.Turn," rider ",riding[0].Id," next ",next.Id," sales ",start.Customers," receipts ",start.Takings)
	var site = loader.get_node("rides/g-spnr")
	await centre_palace(Vector2(20,20))
	var aboard := false
	var moved := false
	var first_pose := []
	var previous_clip := -1
	var best := 0.0
	var previous_paid := false
	var clip_time := -1.0
	for i in 200:
		var data = JSON.parse_string(loader.CapturePark())
		var r = data.VisitorState.Rides.filter(func(a):return a.TypeId==3109)[0]
		var ride = r.Ride
		var earlier = data.VisitorState.Visitors.People.filter(func(p):return p.Id==riding[0].Id)
		if not previous_paid and earlier.size()==1 and earlier[0].State!=20 and earlier[0].Ridden[0]==ride.Id:
			if earlier[0].Owed!=0 or earlier[0].Spent!=riding[0].Spent+25: return stop("one fare for the resumed rider")
			previous_paid=true
			print("SPINNER first exit ",data.Turn," ",earlier[0].Id," paid ",earlier[0].Spent-riding[0].Spent)
		var matches = data.VisitorState.Visitors.People.filter(func(p):return p.Id==next.Id)
		if matches.size()!=1:return stop("waiting passenger still tracked")
		var p = matches[0]
		if p.State==20 and p.RideId==ride.Id:
			if p.Owed!=25 or p.Spent!=next.Spent or ride.Queue.has(p.Id):return stop("boarding before payment")
			if not aboard:
				print("SPINNER aboard ",data.Turn," ",p.Id," owed ",p.Owed)
				shot("243_spinner_aboard")
				aboard=true
			for c in r.Script.Host.Clips:
				if not c.Playing: continue
				var pose := spinner_pose(site)
				if previous_clip!=int(c.Index):
					first_pose=pose
					previous_clip=int(c.Index)
					clip_time=c.Elapsed
					print("SPINNER clip ",data.Turn," ",previous_clip," vertices ",pose.size())
				elif c.Elapsed!=clip_time and first_pose.size()==pose.size():
					var distance := 0.0
					for j in pose.size():
						distance=maxf(distance,pose[j].distance_to(first_pose[j]))
					if distance>best:
						best=distance
						print("SPINNER motion ",data.Turn," clip ",c.Index," ",clip_time," to ",c.Elapsed," distance ",best)
						shot("244_spinner_moving")
					if distance>5.0:moved=true
		if aboard and p.State!=20 and p.Ridden[0]==ride.Id:
			print("SPINNER exit ",data.Turn," ",p.Id," paid ",p.Spent-next.Spent," sales ",ride.Customers," receipts ",ride.Takings)
			if not moved or not previous_paid or p.Owed!=0 or p.Spent!=next.Spent+25 or ride.Customers<start.Customers+2 or ride.Takings-start.Takings!=25*(ride.Customers-start.Customers):
				return stop("animated cycle and a single payment at each exit")
			shot("245_spinner_exit")
			quit(1 if failed else 0)
			return
		await frames(8)
	return stop("named passenger left the Genie")
