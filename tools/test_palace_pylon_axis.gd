# Same Inc-17Records park and isolated menu route as test_palace_passenger.gd.
# Check the actual stamped meshes, including the foot datum and the four deformed rim corners.
extends "res://tools/test_palace_coaster.gd"

func build(m, park):
	var entries: Array = park.Objects.filter(func(o): return o.TypeId == 3180)
	if m.Number != 17 or entries.size() != 1:
		return stop("Palace coaster for the pylon axis check")
	var site = loader.get_node("rides/apcoast")
	var train = loader.TrainOf(site)
	var station = site.get_meta("apcoast_station", [])
	if not train or station.size() != 3:
		return stop("Palace train and three station markers")
	var supports: Array = entries[0].Track.Pylons
	var origin := Vector2i(entries[0].TopLeft.X, entries[0].TopLeft.Y)
	var points: Array[Vector3] = []
	for i in supports.size():
		var p = supports[i]
		points.append(station[i] if i < 3 else loader.MapTileCentre(origin + Vector2i(p.X, p.Y)))
	var tops: PackedVector3Array = train.get_meta("debug_rail_markers", PackedVector3Array())
	if tops.size() != points.size():
		return stop("rail marker count")
	# 0046fdc0 computes the yaw before the animated rail marker moves
	# sideways. Use the actual mast height and its independent footprint.
	var centres: PackedVector3Array = tops.duplicate()
	var markers := []
	var axes := []
	for i in centres.size():
		var v := Vector3(points[i].x,tops[i].y,points[i].z)
		centres[i] = v
		markers.append([v.x, v.y, -v.z])
	var regular := 0
	var loops := 0
	var stacks := 0
	var minimum := 1.0
	for i in range(3, points.size()):
		var loop := int(supports[i].Loop)
		var u := (centres[i - 1] - centres[i]).normalized()
		var v := (centres[(i + 1) % centres.size()] - centres[i]).normalized()
		var heading := (v - u) if absf(u.dot(v)) <= 0.999 else v
		if loop != 0:
			heading = -(u + v) if u.dot(v) >= -0.8 and u.dot(v) <= 0.999 else ((v - u) if loop == 1 else (u - v))
			if heading.x == 0 and heading.z == 0: heading = Vector3.FORWARD
		heading.y = 0
		heading = heading.normalized()
		var count := 0
		for child in train.get_parent().get_children():
			if not child is MeshInstance3D:
				continue
			var file := str(child.get_meta("dbg_model", "")).to_lower()
			if file != "stdpylon.md2" and file != "looppylon.md2":
				continue
			var offset: Vector3 = child.global_position - points[i]
			offset.y = 0
			if offset.length() > 0.05:
				continue
			# TrackDummyIn to TrackDummyOut = +Z game, -Z Godot. The loop
			# control point sits on the entry side of the same model axis.
			var axis: Vector3 = -child.global_basis.z.normalized()
			if file == "looppylon.md2":
				axes.append([i, loop, axis.x, -axis.z])
				# apcoast/looppylon.MD2 has one control at native Z -5.5562115.
				var expected := centres[i] - axis * 5.5562115
				if expected.distance_to(tops[i]) > 0.001:
					return stop("Palace loop contact %d %s vs %s" % [i,tops[i],expected])
			# Inc 004717f2 / 004c9b60 uses the middle of the four terrain
			# extremes. Test the actual mesh and do not assume a flat tile.
			var datum_min := INF
			var datum_max := -INF
			for dx in [-5.0,5.0]:
				for dz in [-5.0,5.0]:
					var error:float=loader.DebugGroundClearance(child.global_position+Vector3(dx,0,dz))
					if not is_finite(error):return stop("terrain at Palace pylon %d" % i)
					datum_min=minf(datum_min,error)
					datum_max=maxf(datum_max,error)
			var datum_error:float=(datum_min+datum_max)*0.5
			var low := INF
			var rim := [-INF,-INF,-INF,-INF]
			var feet := [false,false,false,false]
			for vertex:Vector3 in child.mesh.get_faces():
				low=minf(low,vertex.y)
				var quadrant: int=int(vertex.x>0)+2*int(vertex.z>0)
				rim[quadrant]=maxf(rim[quadrant],vertex.y)
				if absf(vertex.y)<0.001:feet[quadrant]=true
			if absf(datum_error)>0.001 or absf(low)>0.001 or false in feet:
				return stop("Palace pylon %d foot %s datum %s" % [i,low,datum_error])
			var apex:float=(rim[0]+rim[1]+rim[2]+rim[3])*0.25
			var requested:float=tops[i].y-child.global_position.y
			# L ends at +90. The single loop marker lies 1.96808 below
			# its top face. I and B are packed vertex deltas on regular heads.
			var attachment:float=apex-(1.9680805 if loop!=0 else 0.0)
			var wanted:float=minf(requested,95.641914 if loop!=0 else 98.72918)
			print("PALACE_SURFACE ",i," foot ",low," datum ",datum_error," rim ",rim," attachment ",attachment," request ",requested," clamped ",wanted)
			if not is_finite(apex) or absf(attachment-wanted)>(0.001 if loop!=0 else 0.2):
				return stop("Palace pylon %d actual head %s expected %s" % [i,attachment,wanted])
			minimum = minf(minimum, axis.dot(heading))
			if axis.dot(heading) < 0.9999:
				return stop("Palace pylon %d %s axis %s vs rail %s" % [i, file, axis, heading])
			if file == "looppylon.md2":
				loops += 1
			count += 1
		if count == 0:
			return stop("missing Palace support %d" % i)
		if loop == 0:
			regular += 1
		stacks += count - 1
	if regular != 2 or loops != 6 or stacks != 0:
		return stop("two regular and six loop heads, one deformed mesh per cell")
	print("PALACEMARKERS ", JSON.stringify({"markers":markers,"axes":axes}, "", true, true))
	print("PALACEAXIS regular ", regular, " loops ", loops, " stacks ", stacks, " min_dot ", minimum)
	quit(1 if failed else 0)
