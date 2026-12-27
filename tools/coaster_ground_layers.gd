# Geometry-only complement to coaster_floor_triangles.gd. No game state writes.
extends RefCounted

const Triangle = preload("res://tools/coaster_floor_triangles.gd")
const LAYERS := ["floor","underlay","station_plate","other_plate","base_MD2","obstacles"]
var buckets := {}
var faces := [0,0,0,0,0,0]
var next_face := 0

func collect(vertices:PackedVector3Array, xf:Transform3D, kind:int, item:String=""):
	for i in range(0,vertices.size(),3):
		var a := xf * vertices[i]
		var b := xf * vertices[i+1]
		var c := xf * vertices[i+2]
		var area := Triangle.edge(a,b,c)
		if absf(area)<0.000001:continue
		faces[kind]+=1
		next_face+=1
		var face := [a,b,c,area,next_face,kind,item]
		for tile in Triangle.tiles(a,b,c):
			if not buckets.has(tile):buckets[tile]=[]
			buckets[tile].append(face)

func read_ground(loader:Node, station:Node3D):
	for part:MeshInstance3D in loader.find_children("floor_*","MeshInstance3D",true,false):
		if not part.is_visible_in_tree() or not part.mesh:continue
		collect(part.mesh.get_faces(),part.global_transform,0)
		# ShapeFloorUnder may create several underlays. Godot renames child duplicates.
		for child in part.get_children():
			if child is MeshInstance3D and not child.is_queued_for_deletion() and child.is_visible_in_tree() and child.mesh:
				collect(child.mesh.get_faces(),child.global_transform,1)
	for node:Node3D in loader.find_children("*","Node3D",true,false):
		if not node.is_visible_in_tree() or not node.has_meta("plate_points") or node.is_queued_for_deletion():continue
		# ConformBaseToTerrain has already converted these triangles to world space.
		collect(node.get_meta("plate_points"),Transform3D.IDENTITY,2 if node==station else 3)
	for part:MeshInstance3D in loader.get_node("terrain").find_children("base_MD2","MeshInstance3D",true,false):
		if part.is_visible_in_tree() and part.mesh:collect(part.mesh.get_faces(),part.global_transform,4)

	for part:MeshInstance3D in loader.get_node("obstacles").find_children("*","MeshInstance3D",true,false):
		if part.is_visible_in_tree() and part.mesh:
			collect(part.mesh.get_faces(),part.global_transform,5,str(part.get_path()))

func measure(label:String, vertices:PackedVector3Array) -> Dictionary:
	var low:=[INF,INF,INF,INF,INF,INF]
	var where:=[Vector3.ZERO,Vector3.ZERO,Vector3.ZERO,Vector3.ZERO,Vector3.ZERO,Vector3.ZERO]
	var pairs:=[0,0,0,0,0,0]
	var below:=[0,0,0,0,0,0]
	var missed:=0
	var tested:=0
	var recovery:={}
	var residual:=0
	var obstacle_count:={}
	var obstacle_min:={}
	var plane_hits:={}
	var obstacle_positions:={}
	var miss_bounds:=AABB()
	for mesh in [vertices]:
		for i in range(0,mesh.size(),3):
			var a:Vector3=mesh[i]
			var b:Vector3=mesh[i+1]
			var c:Vector3=mesh[i+2]
			tested+=1
			var seen:={}
			var parts:={}
			var hit:=0
			var bottom:=[INF,INF,INF,INF,INF,INF]
			for tile in Triangle.tiles(a,b,c):
				for face:Array in buckets.get(tile,[]):
					if seen.has(face[4]):continue
					seen[face[4]]=true
					var points:=[a,b,c]
					var area:float=face[3]
					for k in range(3):
						points=Triangle.clip(points,face[k],face[(k+1)%3],signf(area))
						if points.is_empty():break
					if points.is_empty():continue
					var kind:int=face[5]
					hit|=1<<kind
					pairs[kind]+=1
					var lo:=INF
					var hi:=-INF
					for q:Vector3 in points:
						var y:float=(face[0].y*Triangle.edge(face[1],face[2],q)+face[1].y*Triangle.edge(face[2],face[0],q)+face[2].y*Triangle.edge(face[0],face[1],q))/area
						var gap:=q.y-y
						lo=minf(lo,gap)
						hi=maxf(hi,gap)
						bottom[kind]=minf(bottom[kind],gap)
						if gap<low[kind]:
							low[kind]=gap
							where[kind]=q
					if kind==5:
						var item:String=face[6]
						parts[item]=true
						if lo<obstacle_min.get(item,INF):
							obstacle_min[item]=lo
							obstacle_positions[item]=a
						if lo<=0.0 and hi>=0.0:plane_hits[item]=plane_hits.get(item,0)+1
			if (hit&31)==0:
				for item in parts:obstacle_count[item]=obstacle_count.get(item,0)+1
			for kind in LAYERS.size():
				if bottom[kind]<-0.001:below[kind]+=1
			if (hit&1)==0:
				if missed==0:miss_bounds=AABB(a,Vector3.ZERO)
				missed+=1
				recovery[hit]=recovery.get(hit,0)+1
				if hit==0:residual+=1
				for point:Vector3 in [a,b,c]:
					miss_bounds=miss_bounds.expand(point)
	if not label.contains("_candidate_") or not plane_hits.is_empty() or residual>0 or low.slice(0,5).min()<=0:
		print("LAYER_OBSTACLES ",label," unresolved_by_floor=",obstacle_count," minimum=",obstacle_min," near=",obstacle_positions," plane_crossings=",plane_hits)
		print("LAYER_OMITTED ",label," total=",tested," off_floor=",missed," hits=",recovery," unrecovered=",residual," AABB=",miss_bounds)
		for k in LAYERS.size():
			print("LAYER_RESULT ",label," kind=",LAYERS[k]," triangles=",faces[k]," pairs=",pairs[k]," below=",below[k]," min=",low[k]," at=",where[k])
	var best:=0
	for k in range(1,5):
		if low[k]<low[best]:best=k
	return {"ok":tested>0 and is_finite(low[best]) and low[best]>0 and plane_hits.is_empty() and residual==0, "minimum":low[best], "point":where[best], "missing":residual}

# Conservative world-coordinate bound for a moving rigid model. If the bound
# overlaps the track surroundings, clip the actual triangles on this frame.
var ceilings:={}
func upper(bounds:AABB) -> float:
	var y:=-INF
	for cell in Triangle.tiles(bounds.position,bounds.end,bounds.end):
		if not ceilings.has(cell):
			var highest:=-INF
			for face in buckets.get(cell,[]):
				highest=maxf(highest,maxf(face[0].y,maxf(face[1].y,face[2].y)))
			ceilings[cell]=highest
		y=maxf(y,ceilings[cell])
	return y
