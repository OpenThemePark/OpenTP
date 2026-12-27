# Inc-17M, Water. Preserve the same customer across queue, ride and exit.
extends "res://tools/test_sleigh_swing.gd"

func run_fear(_m, site, _tickets: int, _shares: int):
	var waiting := {}
	var boarded := {}
	var rotations := {}
	var poses := {}
	var motion := {}
	var first_sale := -1
	var initial := -1
	for i in 550:
		var data = JSON.parse_string(loader.CapturePark())
		var snapshot = data.VisitorState.Rides.filter(func(r):return r.TypeId==SWING)[0]
		var ride = snapshot.Ride
		if first_sale<0:
			first_sale=int(ride.Customers)
			initial=int(ride.Takings)
		for id in ride.Queue: waiting[id]=true
		var stage := -1
		var elapsed := -1.0
		for c in snapshot.Script.Host.Clips:
			if c.Playing:
				stage=int(c.Index)
				elapsed=c.Elapsed
		if i%30==0:print("SWING cycle ",data.Turn," queue ",ride.Queue.size()," seen ",boarded.size()," clip ",stage," paid ",ride.Customers)
		var pose := []
		for p in data.VisitorState.Visitors.People:
			if not waiting.has(p.Id):continue
			if p.State==20 and p.RideId==ride.Id:
				if p.Owed!=25 or ride.Queue.has(p.Id):return stop("Sleigh Swing seat with pending fare")
				if not boarded.has(p.Id):
					boarded[p.Id]=p.Spent
					if boarded.size()==1:
						print("SWING boarding ",data.Turn," ",p.Id," pending ",p.Owed)
						shot("246_swing_boarded")
				if stage<0 or motion.has(p.Id):continue
				if pose.is_empty():
					for part in site.find_children("*","MeshInstance3D",true,false):
						if not part.mesh or not part.is_visible_in_tree() or part.get_parent().name.begins_with("hoarding"):continue
						for surface in part.mesh.get_surface_count():
							var points: PackedVector3Array = part.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]
							for v in points:pose.append(part.to_global(v))
				if rotations.get(p.Id,[-1])[0]!=stage:
					rotations[p.Id]=[stage,elapsed]
					poses[p.Id]=pose
				elif rotations[p.Id][1]!=elapsed and poses[p.Id].size()==pose.size():
					var distance := 0.0
					for j in pose.size():distance=maxf(distance,pose[j].distance_to(poses[p.Id][j]))
					if distance>5.0:
						motion[p.Id]=true
						if motion.size()==1:
							print("SWING motion ",data.Turn," ",p.Id," clip ",stage," displacement ",distance)
							shot("247_swing_motion")
			elif boarded.has(p.Id) and p.Ridden[0]==ride.Id:
				print("SWING exit ",data.Turn," ",p.Id," paid ",p.Spent-boarded[p.Id]," sales ",ride.Customers," receipts ",ride.Takings)
				if not motion.has(p.Id) or p.Owed!=0 or p.Spent!=boarded[p.Id]+25 or ride.Customers<=first_sale or ride.Takings-initial!=25*(ride.Customers-first_sale):
					return stop("Sleigh Swing moved with a rider, charged once and released them")
				shot("248_swing_exit")
				quit(1 if failed else 0)
				return
		await frames(12)
	return stop("Sleigh Swing passenger cycle")
