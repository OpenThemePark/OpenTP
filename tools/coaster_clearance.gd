# Sample only the swept geometry in world space, independently of support
# height and centreline. Use with the debug build on a loaded park.
extends RefCounted

# The closed curve repeats marker 1 at the end. Its incoming handle belongs
# to the return ramp. Check the actual curve with the model's world markers.
static func station_axis(train: Node3D, site: Node3D, key: String) -> bool:
	if not train or not site.has_meta(key): return false
	var points: PackedVector3Array = site.get_meta(key)
	var curve: Curve3D = train.get_meta("debug_rail_curve", null)
	if points.size() != 3 or not curve or curve.point_count < 4: return false
	var holder := train.get_parent() as Node3D
	var worst := 1.0
	for i in [0,2]:
		var entered: int = curve.point_count-1 if i == 0 else i
		var expected := (points[1]-points[0] if i == 0 else points[2]-points[1]).normalized()
		# The catalogue uses a common end-to-end axis on all three markers.
		if key == "coaster_station": expected = (points[2]-points[0]).normalized()
		if holder.to_global(curve.get_point_position(entered)).distance_to(points[i]) > 0.001: return false
		if holder.to_global(curve.get_point_position(i)).distance_to(points[i]) > 0.001: return false
		var arriving := -(holder.global_basis * curve.get_point_in(entered)).normalized()
		var leaving := (holder.global_basis * curve.get_point_out(i)).normalized()
		worst = minf(worst,minf(arriving.dot(expected),leaving.dot(expected)))
	print("STATION_AXIS ",key," min_dot ",worst)
	return worst > 0.99999

static func measure(loader: Node, holder: Node) -> Dictionary:
	var low := INF
	var where := Vector3.ZERO
	var below := 0
	var tested := 0
	var bounds := AABB()
	for part in holder.get_children():
		# The supports are stamped instances with a local transform.
		# Only the rails are swept directly into the holder's coordinates.
		if not part is MeshInstance3D or part.transform != Transform3D.IDENTITY or part.has_meta("dbg_model"): continue
		var faces: PackedVector3Array = part.mesh.get_faces()
		for i in range(0, faces.size(), 3):
			var a: Vector3 = part.to_global(faces[i])
			var b: Vector3 = part.to_global(faces[i+1])
			var c: Vector3 = part.to_global(faces[i+2])
			for point in [a, b, c, (a+b+c)/3.0]:
				var distance: float = loader.DebugGroundClearance(point)
				if not is_finite(distance): return {}
				if tested == 0: bounds = AABB(point, Vector3.ZERO)
				bounds = bounds.expand(point)
				tested += 1
				if distance < -0.001: below += 1
				if distance < low:
					low = distance
					where = point
	if tested == 0: return {}
	print("CLEARANCE samples ", tested, " buried ", below, " minimum ", low, " at ", where, " extent ", bounds)
	return {"bounds":bounds,"minimum":low,"lowest":where,"buried":below,"samples":tested}
