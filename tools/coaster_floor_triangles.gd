# Independent of the terrain sampler and of the support and curve formulae.
# The difference between two triangle planes reaches its minimum at one of
# the vertices of their intersection projected onto the horizontal plane.
extends RefCounted

static func edge(a: Vector3, b: Vector3, p: Vector3) -> float:
	return (b.x-a.x)*(p.z-a.z) - (b.z-a.z)*(p.x-a.x)

static func clip(points: Array, a: Vector3, b: Vector3, signum: float) -> Array:
	var result := []
	var previous: Vector3 = points.back()
	var d := edge(a, b, previous)*signum
	for point: Vector3 in points:
		var e := edge(a, b, point)*signum
		if (d < 0) != (e < 0):
			result.append(previous.lerp(point, d/(d-e)))
		if e >= 0:
			result.append(point)
		previous = point
		d = e
	return result

static func tiles(a: Vector3, b: Vector3, c: Vector3) -> Array:
	var result := []
	var lo := a.min(b).min(c) / 10.0
	var hi := a.max(b).max(c) / 10.0
	for x in range(floori(lo.x), floori(hi.x)+1):
		for z in range(floori(lo.z), floori(hi.z)+1):
			result.append(Vector2i(x,z))
	return result

static func measure(loader: Node, holder: Node) -> Dictionary:
	var floors := {}
	var count := 0
	for part: MeshInstance3D in loader.find_children("floor_*", "MeshInstance3D", true, false):
		if not part.is_visible_in_tree() or not part.mesh: continue
		var faces: PackedVector3Array = part.mesh.get_faces()
		for i in range(0, faces.size(), 3):
			var a: Vector3 = part.to_global(faces[i])
			var b: Vector3 = part.to_global(faces[i+1])
			var c: Vector3 = part.to_global(faces[i+2])
			var area := edge(a,b,c)
			if absf(area) < 0.000001: continue
			count += 1
			for cell in tiles(a,b,c):
				if not floors.has(cell): floors[cell] = []
				floors[cell].append([a,b,c,area,count])
	var low := INF
	var where := Vector3.ZERO
	var paired := 0
	var uncovered := 0
	var buried := 0
	var tested := 0
	for part in holder.get_children():
		if not part is MeshInstance3D or part.transform != Transform3D.IDENTITY or part.has_meta("dbg_model"): continue
		var faces: PackedVector3Array = part.mesh.get_faces()
		for i in range(0, faces.size(), 3):
			var a: Vector3 = part.to_global(faces[i])
			var b: Vector3 = part.to_global(faces[i+1])
			var c: Vector3 = part.to_global(faces[i+2])
			tested += 1
			var initial := paired
			var seen := {}
			var bottom := INF
			for cell in tiles(a,b,c):
				for face: Array in floors.get(cell, []):
					if seen.has(face[4]): continue
					seen[face[4]] = true
					var points := [a,b,c]
					var area: float = face[3]
					for k in range(3):
						points = clip(points, face[k], face[(k+1)%3], signf(area))
						if points.is_empty(): break
					if points.is_empty(): continue
					paired += 1
					for q: Vector3 in points:
						var y: float = (face[0].y*edge(face[1],face[2],q) + face[1].y*edge(face[2],face[0],q) + face[2].y*edge(face[0],face[1],q))/area
						var gap := q.y - y
						bottom = minf(bottom, gap)
						if gap < low:
							low = gap
							where = q
			if initial == paired: uncovered += 1
			if bottom < -0.001: buried += 1
	print("MESH_CLEARANCE floor ", count, " rail ", tested, " intersections ", paired, " off_floor ", uncovered, " buried ", buried, " minimum ", low, " at ", where)
	if paired == 0: return {}
	return {"minimum": low, "lowest": where, "buried": buried}
