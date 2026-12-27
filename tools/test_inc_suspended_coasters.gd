# Use a fresh profile and a debug build of the game.
# godot --path . --disable-render-loop --fixed-fps 10 --script res://tools/test_inc_suspended_coasters.gd -- arabian
# Repeat with science. OPENTPI_CAR_TURNS can limit the four rotations, e.g. "0 2".
# Disposable geometry bench only. The car is compared to the actual section
# point with U=0, (X,Y)=(0,-0.4) in all three original suspended SAMs.
extends SceneTree
const Ground=preload("res://tools/coaster_ground_layers.gd")
const Axis=preload("res://tools/coaster_clearance.gd")
const BOUNDS={3185:Vector2(-5.381031,.504779),4208:Vector2(-7.982481,1.250827),4500:Vector2(-8.735327,1.673003)}
var loader

func _initialize():run.call_deferred()

func run():
	var args:=OS.get_cmdline_user_args()
	if args.is_empty() or args[0] not in ["arabian","science"]:
		quit(2)
		return
	var seen:=ConfigFile.new()
	seen.set_value("arrivals",args[0],true)
	seen.set_value("campaign","briefed",0)
	seen.save("user://missions.cfg")
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	loader.LevelName=args[0]
	loader.PreloadCatalog=true
	root.add_child(scene)
	for i in 12:await process_frame
	var turns:=OS.get_environment("OPENTPI_CAR_TURNS").split(" ",false)
	if turns.is_empty():turns=PackedStringArray(["0","1","2","3"])
	var seen_turns:={}
	for token in turns:
		if token not in ["0","1","2","3"] or seen_turns.has(token):
			quit(2)
			return
		seen_turns[token]=true
	var signed_fixture=JSON.parse_string(FileAccess.get_file_as_string("res://tools/inc_suspended_axes.json"))
	if not (signed_fixture is Dictionary) or signed_fixture.get("Game.exe","")!="6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7":
		quit(2)
		return
	var tested:=0
	var loops:=0
	var errors:=0
	for file in loader.CoasterDesigns():
		var raw:=FileAccess.get_file_as_bytes(file)
		var object_id:=raw.decode_s32(140)
		if not BOUNDS.has(object_id):continue
		var witness:Array=signed_fixture.designs.get(FileAccess.get_sha256(file),[])
		if witness.size()!=4:
			print("FAIL missing native witness ",file)
			quit(2)
			return
		for token in turns:
			var turn:=int(token)
			var label:String=file.get_file().get_basename().replace(" ","_")+"_"+str(turn)
			var track=loader.DebugCatalogueTrack(file,turn,Vector2i(44,40))
			if not track:
				print("FAIL no placement ",label)
				errors+=1
				continue
			var station:Node3D=track.get_meta("audit_station")
			var train=loader.TrainOf(station)
			if not Axis.station_axis(train,station,"coaster_station") or not await lap(train,station,object_id,raw,label,witness[turn]):
				print("FAIL lap ",label)
				errors+=1
			loops+=int(train.get_meta("track_loops"))
			tested+=1
			station.free()
			await process_frame
	var ok:=errors==0 and not turns.is_empty() and tested==turns.size()*(3 if args[0]=="arabian" else 4) and loops==turns.size()*(7 if args[0]=="arabian" else 8)
	print("SUSPENDED_END ",args[0]," tested=",tested," loops=",loops," errors=",errors," ok=",ok)
	quit(0 if ok else 1)

func packed(parts:Array) -> PackedVector3Array:
	var xyz:=PackedVector3Array()
	for part:MeshInstance3D in parts:xyz.append_array(part.global_transform*part.mesh.get_faces())
	return xyz

func underside(rails:Array,curve:Curve3D) -> PackedVector3Array:
	var normals:=PackedVector3Array()
	var length:=curve.get_baked_length()
	var steps:=ceili(length/1.5)
	normals.resize(steps+1)
	for part:MeshInstance3D in rails:
		for surf in part.mesh.get_surface_count():
			var data:=part.mesh.surface_get_arrays(surf)
			var v:PackedVector3Array=data[Mesh.ARRAY_VERTEX]
			var uv:PackedVector2Array=data[Mesh.ARRAY_TEX_UV]
			for i in uv.size():
				if absf(uv[i].x)>.0001:continue
				var ring:=roundi(uv[i].y*10.0*steps/length)
				var d:=v[i]-curve.sample_baked(length*ring/steps,true)
				if absf(d.length()-.4)>.003:
					print("FAIL rail section ",ring," radius ",d.length())
					return PackedVector3Array()
				normals[ring]=d.normalized()
	if normals.has(Vector3.ZERO):return PackedVector3Array()
	return normals

# Use COS flags and the actual arc. The signed vertical at a crest can
# change across rotations, including in the Game.exe guide primitive.
func crowns(curve:Curve3D,raw:PackedByteArray)->Array:
	var result:=[]
	var count:=raw.decode_s32(12964)
	var pos:=12968+10*count
	var partial:=Curve3D.new()
	for i in range(3+count):
		var start:=partial.get_baked_length() if i>0 else 0.0
		partial.add_point(curve.get_point_position(i),curve.get_point_in(i),curve.get_point_out(i))
		if i<3:continue
		var flags:=raw.decode_s32(pos)
		pos+=28+4*raw.decode_s32(pos+24)
		if (flags & 0xc0)!=0x40:continue
		var stop:=partial.get_baked_length()
		var highest:=-INF
		var apex:=0.0
		for j in 101:
			var x:=lerpf(start,stop,j*.01)
			var y:=curve.sample_baked(x,true).y
			if y>highest:
				apex=x
				highest=y
		result.append([start,stop,apex,i])
	return result

# Inc uses fused model bounds plus half a world unit for the train pitch.
# Suspended cars are stamped with zero horizontal offset. Reconstruct the
# AABB of the original parts before moving the four-car formation.
func wagon_pitch(car:Node3D)->float:
	var bounds:=AABB()
	var first:=true
	for part in car.get_children():
		if not part is MeshInstance3D or not part.mesh:continue
		var box:AABB=part.transform*part.mesh.get_aabb()
		bounds=box if first else bounds.merge(box)
		first=false
	if first:return 0.0
	return single(bounds.size.z+.5)

func single(x:float)->float:
	return Vector2(x,0).x

func select_ring(x:float,length:float,count:int)->int:
	# RoundToInt in the C# path uses nearest-even on a float.
	var raw:=single(single(x/length)*(count-1))
	var floor_value:=floori(raw)
	if raw-floor_value==.5:return floor_value+(floor_value&1)
	return clampi(roundi(raw),0,count-1)

# Recompute the signed local guide using the fixture's marker axes. Search
# the closest t by subdivision in local coordinates, independently of Newton.
func guide_segments(curve:Curve3D,holder:Node3D,axes:Array)->Dictionary:
	var markers:={}
	for row in axes:markers[int(row[0])]=native_axis(row[1],holder)*2.
	var seg:={}
	var partial:=Curve3D.new()
	var ends:=PackedFloat32Array()
	for i in curve.point_count:
		partial.add_point(curve.get_point_position(i),curve.get_point_in(i),curve.get_point_out(i))
		ends.append(partial.get_baked_length())
		if i<1 or (not markers.has(i) and not markers.has(i-1)):continue
		var p:=curve.get_point_position(i-1)
		var q:=curve.get_point_position(i)-p
		var left:Vector3=markers.get(i-1,Vector3.UP)
		var right:Vector3=markers.get(i,Vector3.UP)
		var da:=curve.get_point_out(i-1)
		var db:=curve.get_point_in(i)
		var ratio:=reach(q+right-left)/reach(q)
		seg[i]=[p,q,da,q+db,left,right,left+da*ratio,q+right+db*ratio]
	return {"ends":ends,"segments":seg}

func car_guide(info:Dictionary,x:float,point:Vector3)->Dictionary:
	var ends:PackedFloat32Array=info.ends
	var i:=ends.bsearch(x)
	if not info.segments.has(i):return {}
	var g:Array=info.segments[i]
	var p:Vector3=g[0]
	var q:Vector3=g[1]
	var a:Vector3=g[2]
	var b:Vector3=g[3]
	var start:Vector3=g[4]
	var stop:Vector3=q+g[5]
	var target:=point-p
	var nearest:=0
	var best:=INF
	for j in 17:
		var gap:=Vector3.ZERO.bezier_interpolate(a,b,q,j/16.).distance_squared_to(target)
		if gap<best:
			nearest=j
			best=gap
	var low:=maxi(0,nearest-1)/16.
	var high:=mini(16,nearest+1)/16.
	for _j in 24:
		var t1:=lerpf(low,high,1./3.)
		var t2:=lerpf(low,high,2./3.)
		if Vector3.ZERO.bezier_interpolate(a,b,q,t1).distance_squared_to(target)<Vector3.ZERO.bezier_interpolate(a,b,q,t2).distance_squared_to(target):high=t2
		else:low=t1
	var t:=(low+high)*.5
	var centre:=Vector3.ZERO.bezier_interpolate(a,b,q,t)
	var guide:=start.bezier_interpolate(g[6],g[7],stop,t)
	var direction:=Vector3.ZERO.bezier_derivative(a,b,q,t).normalized()
	var down:=(centre-guide).slide(direction).normalized()
	return {"t":t,"axis":down,"heading":direction,"error":centre.distance_to(target)}

func check_join(train,label:String,curve:Curve3D,info:Dictionary,normals:PackedVector3Array,ring:int)->bool:
	if label not in ["Centrale_électrac_1","Centrale_électrac_3"]:return true
	var turn1:=label.ends_with("_1")
	if ring!=(702 if turn1 else 703):return false
	var step:=curve.get_baked_length()/(normals.size()-1)
	var x:=(ring-.5)*step
	var before:Basis=train.DebugFrameAt(x-.001)
	var after:Basis=train.DebugFrameAt(x+.001)
	var jump:=rad_to_deg(before.y.angle_to(after.y))
	var last:=Vector3.ZERO
	var maximum:=0.
	var worst:=1.
	for j in 129:
		var at:=single((ring-1+j/128.)*step)
		var frame:Basis=train.DebugFrameAt(at)
		var expect:=car_guide(info,at,curve.sample_baked(at,true))
		if expect.is_empty() or expect.error>.03:return false
		worst=minf(worst,minf((-frame.y).dot(expect.axis),(-frame.z).dot(expect.heading)))
		if j>0:maximum=maxf(maximum,rad_to_deg(last.angle_to(frame.y)))
		last=frame.y
	var roll:=rad_to_deg(normals[ring-1].angle_to(normals[ring]))
	print("SUSPENDED_JOIN ",JSON.stringify({"name":label,"at":x,"ring":ring,"rail_degrees":roll,"max_degrees_per_128":maximum,"boundary_degrees":jump,"min_dot":worst},"",true,true))
	# Game.exe, same anchors. Native 89.765 / 85.661 degrees and steps
	# 1.495 / 1.390. The old rounded train would jump almost 90 degrees.
	return absf(roll-(89.765 if turn1 else 85.661))<1. and jump<.5 and maximum<2. and worst>.9999

func lap(train,site:Node3D,object_id:int,raw:PackedByteArray,label:String,axes:Array)->bool:
	if train.Looping or train.Running or train.get_child_count()!=4:return false
	var holder:Node3D=train.get_parent()
	var curve:Curve3D=train.get_meta("debug_rail_curve")
	var length:=curve.get_baked_length()
	var loop_ranges:=crowns(curve,raw)
	if loop_ranges.size()!=int(train.get_meta("track_loops")) or axes.size()!=2*loop_ranges.size():return false
	var ground=Ground.new()
	ground.read_ground(loader,site)
	var rails:=[]
	for part in holder.get_children():
		if part is MeshInstance3D and part.transform==Transform3D.IDENTITY and not part.has_meta("dbg_model") and part.mesh and part.is_visible_in_tree():
			rails.append(part)
	var normals:=underside(rails,curve)
	if normals.is_empty():
		print("FAIL swept profile ",label)
		return false
	var rail:Dictionary=ground.measure(label+"_rail",packed(rails))
	var parts:=[]
	var cars:Array=train.get_children()
	var hull:=[]
	var spans:=[]
	var original:=[]
	var ok:bool=rail.ok
	for car:Node3D in cars:
		var low:=INF
		var high:=-INF
		var corner:=Vector3.ZERO
		for part:MeshInstance3D in car.find_children("*","MeshInstance3D",true,false):
			if not part.is_visible_in_tree() or not part.mesh:continue
			parts.append(part)
			for v:Vector3 in part.mesh.get_faces():
				var p:=car.to_local(part.to_global(v))
				if p.y<low:
					low=p.y
					corner=p
				high=maxf(high,p.y)
		spans.append(Vector2(low,high))
		hull.append(corner)
		original.append(car.global_position)
		if spans[-1].distance_to(BOUNDS[object_id])>.01:ok=false
	# Include the ground and the station's conforming plate at the dock.
	# Scenery enclosing the legitimate loading bay is not a ground layer.
	var dock:Dictionary=ground.measure(label+"_dock",packed(parts))
	print("SUSPENDED_DOCK ",label," Y=",spans," rail_min=",rail.minimum," dock_min=",dock.minimum," station=",site.global_position)
	if not dock.ok:ok=false
	var best:float=dock.minimum
	var checks:=0
	var steps:=0
	var max_error:=0.0
	var worst:=1.0
	var worst_heading:=1.0
	var min_raw:=2.0
	var min_legacy:=2.0
	var max_raw_error:=0.0
	var neighbours:=2.0
	var bad_ring:=0
	var jump:=2.0
	var jump_at:={}
	var minimum:={}
	var former:={}
	var ring_misses:=0
	var previous:={}
	var worst_projected:={}
	var pitch:=wagon_pitch(cars[0])
	if not is_finite(pitch) or pitch<=0:return false
	for i in range(1,cars.size()):
		if absf(wagon_pitch(cars[i])-pitch)>.0001:return false
	for r in range(1,normals.size()):
		var pair_dot:=normals[r-1].dot(normals[r])
		if pair_dot<neighbours:
			neighbours=pair_dot
			bad_ring=r
	var guides:=guide_segments(curve,holder,axes)
	if not check_join(train,label,curve,guides,normals,bad_ring):
		print("FAIL rail angle step ",label)
		return false
	var guided_samples:=0
	var apexes:={}
	var nearest:={}
	var departed:=false
	var bottom:=INF
	var lowest_step:=0
	var start:float=train.Travelled
	train.Launch()
	while steps<5000:
		for index in cars.size():
			var car:Node3D=cars[index]
			var x:=single(fposmod(single(float(train.Travelled)-single(index*pitch)),length))
			var ring:=select_ring(x,length,normals.size())
			var d:Vector3=normals[ring]
			var point:=curve.sample_baked(x,true)
			var gap:=car.position.distance_to(point)
			max_error=maxf(max_error,gap)
			var forward:Vector3=(curve.sample_baked(single(fposmod(single(x+1.0),length)),true)-point).normalized()
			if not forward.is_finite() or forward.length_squared()<.99:return false
			var axis:Vector3=-car.basis.y.normalized()
			var alignment:=d.dot(axis)
			var expected:=d.slide(forward)
			var sample:=car_guide(guides,x,point)
			var raw_expected:=expected.length()
			if not sample.is_empty():
				if sample.error>.03 or not sample.heading.is_finite() or not sample.axis.is_finite():
					print("FAIL continuous curve ",label," at ",x," error ",sample.error)
					return false
				forward=sample.heading
				expected=sample.axis
				raw_expected=d.dot(expected)
				guided_samples+=1
			var projected:=axis.dot(expected.normalized())
			var heading:=forward.dot(-car.basis.z.normalized())
			if not is_finite(projected) or absf(expected.normalized().dot(forward))>.99 or (sample.is_empty() and absf(d.dot(forward))>.99):
				print("FAIL singular projection ",label," car ",index," at ",x," ring ",ring)
				return false
			var legacy:float=train.Travelled if index==0 else curve.get_closest_offset(car.position)
			var old_ring:=roundi(legacy/length*(normals.size()-1))
			if old_ring!=ring:ring_misses+=1
			var old_dot:=normals[old_ring].dot(axis)
			if old_dot<min_legacy:
				min_legacy=old_dot
				former={"car":index,"step":steps,"x":x,"ring":ring,"legacy":legacy,"legacy_ring":old_ring,"legacy_dot":old_dot,"raw":alignment,"projected":projected,"predicted":raw_expected}
			if alignment<min_raw:
				min_raw=alignment
				minimum={"car":index,"step":steps,"x":x,"ring":ring,"ring_x":length*ring/(normals.size()-1),"raw":alignment,"predicted":raw_expected,"projected":projected,"d":array3(d),"forward":array3(forward),"axis":array3(axis)}
			if projected<worst or heading<worst_heading:
				worst_projected={"car":index,"step":steps,"x":x,"ring":ring,"projected":projected,"heading":heading,"gap":gap}
			worst=minf(worst,projected)
			worst_heading=minf(worst_heading,heading)
			max_raw_error=maxf(max_raw_error,absf(alignment-raw_expected))
			if previous.has(index):
				var last:Array=previous[index]
				var delta:=axis.dot(last[0])
				if delta<jump:
					jump=delta
					jump_at={"car":index,"step":steps,"from":last[1],"to":x,"from_ring":last[2],"to_ring":ring,"dot":delta}
			previous[index]=[axis,x,ring]
			for k in loop_ranges.size():
				var span:Array=loop_ranges[k]
				if x<span[0] or x>span[1]:continue
				var delta:=absf(x-span[2])
				var key:=Vector2i(index,k)
				if delta<nearest.get(key,INF):
					nearest[key]=delta
					apexes[key]={"x":x,"guide":sample,"chord":forward,"ring":ring,"rail":d,"axis":-car.basis.y.normalized(),"forward":-car.basis.z.normalized(),"corner":hull[index],"hull":(car.basis*hull[index]).y,"centre_error":gap}
		if not train.Running:break
		await process_frame
		steps+=1
		if cars[0].global_position.distance_to(original[0])>10.0:departed=true
		var bound:=INF
		for part:MeshInstance3D in parts:
			var box:AABB=part.global_transform*part.mesh.get_aabb()
			var high:float=ground.upper(box)
			if not is_finite(high):return false
			bound=minf(bound,box.position.y-high)
		if bound<=best or bound<=0.0:
			checks+=1
			var detail:Dictionary=ground.measure(label+"_candidate_"+str(steps),packed(parts))
			if not detail.ok:ok=false
			if detail.minimum<best:
				best=detail.minimum
				lowest_step=steps
	var returned:=0.0
	for i in cars.size():returned=maxf(returned,cars[i].global_position.distance_to(original[i]))
	for k in apexes:
		var values:Dictionary=apexes[k]
		bottom=minf(bottom,values.hull)
		var witness:=geometric_crown(curve,holder,loop_ranges[k.y],axes,k.y,values.ring,normals.size())
		if nearest[k]>8.0 or not signed_check(label,k,witness,values):ok=false
	print("SUSPENDED_ALIGNMENT ",JSON.stringify({"name":label,"guided_samples":guided_samples,"pitch":pitch,"length":length,"dots_checked":4*(steps+1),"closest_misses":ring_misses,"legacy":former,"minimum":minimum,"min_projected":worst,"min_heading":worst_heading,"max_projection_error":max_raw_error,"projected":worst_projected,"adjacent_ring_min":neighbours,"ring":bad_ring,"ring_x":length*bad_ring/(normals.size()-1),"frame_min":jump_at},"",true,true))
	if guided_samples==0 or worst<=.9999 or worst_heading<=.9999 or max_raw_error>=.001 or max_error>=.001:
		print("FAIL pose ",label," projected ",worst," heading ",worst_heading," raw residual ",max_raw_error," centre ",max_error)
		ok=false
	print("SUSPENDED_LAP ",label," steps=",steps," crowns=",apexes.size()," hull_at_crown=",bottom," underside_dot=",worst," rail_offset=",max_error," checks=",checks," lowest=",best," step=",lowest_step," return=",returned)
	return ok and departed and not train.Running and absf(start-train.Travelled)<.001 and returned<.001 and worst>.9999 and max_error<.001 and apexes.size()==4*loop_ranges.size()

# The x86 fixture stores native marker Y,Z by SHA and by quarter-turn in
# UI order. Native (column, height, row) maps to (X, Y, -Z) in the loader.
# Test the base guide only. 0047e915 adds a separate acceleration-dependent
# suspended roll in the original train simulation. It is not asserted here.
func native_axis(row:Array,holder:Node3D)->Vector3:
	var direction:=Vector3(float(row[0]),float(row[1]),-float(row[2]))
	return (holder.global_basis.inverse()*loader.global_basis*direction).normalized()

func reach(v:Vector3)->float:
	return (v*Vector3(1,.7,1)).length()/3.0

func geometric_crown(curve:Curve3D,holder:Node3D,span:Array,axes:Array,k:int,ring:int,count:int)->Dictionary:
	var a:Array=axes[2*k]
	var b:Array=axes[2*k+1]
	var i:=int(a[0])
	var j:=int(b[0])
	if i+1!=j or j!=int(span[3]):return {}
	var p:=curve.get_point_position(i)
	var q:=curve.get_point_position(j)
	var dy1:=native_axis(a[1],holder)*2.
	var dy2:=native_axis(b[1],holder)*2.
	var dz1:=native_axis(a[2],holder)
	var dz2:=native_axis(b[2],holder)
	var arm_a:=reach(q-p)*float(a[3])
	var arm_b:=reach(q-p)*float(b[3])
	if curve.get_point_out(i).distance_to(dz1*arm_a)>.003 or curve.get_point_in(j).distance_to(-dz2*arm_b)>.003:return {}
	var offset:=curve.get_baked_length()*ring/(count-1)
	if offset<span[0] or offset>span[1]:return {}
	var sample:=curve.sample_baked(offset,true)
	# Recover the nearest parameter independently of the game's Newton solver.
	var low:=0.0
	var high:=1.0
	for step in 30:
		var t1:=lerpf(low,high,1./3.)
		var t2:=lerpf(low,high,2./3.)
		if p.bezier_interpolate(p+dz1*arm_a,q-dz2*arm_b,q,t1).distance_squared_to(sample)<p.bezier_interpolate(p+dz1*arm_a,q-dz2*arm_b,q,t2).distance_squared_to(sample):high=t2
		else:low=t1
	var t:=(low+high)*.5
	var guide_arm:=reach(q+dy2-p-dy1)
	var point:=p.bezier_interpolate(p+dz1*arm_a,q-dz2*arm_b,q,t)
	var guide:=(p+dy1).bezier_interpolate(p+dy1+dz1*guide_arm*float(a[3]),q+dy2-dz2*guide_arm*float(b[3]),q+dy2,t)
	var forward:=(curve.sample_baked(offset+.5,true)-curve.sample_baked(offset-.5,true)).normalized()
	var expected:=(point-guide).slide(forward).normalized()
	if not expected.is_finite() or expected.length_squared()<.99 or point.distance_to(sample)>.03:return {}
	return {"t":t,"axis":expected,"point":point,"sample":sample,"p":p,"q":q,"forward":forward}

func array3(x:Vector3)->Array:
	return [x.x,x.y,x.z]

func signed_check(label:String,k:Vector2i,witness:Dictionary,measured:Dictionary)->bool:
	if witness.is_empty():
		print("FAIL native curve ",label," car and loop ",k)
		return false
	var expected:Vector3=witness.axis
	var car_dir:Vector3=measured.forward
	if measured.guide.is_empty():return false
	var basis:=Basis.looking_at(measured.chord,-measured.guide.axis)
	var car_axis:Vector3=measured.axis
	var rail_axis:Vector3=measured.rail
	var corner:Vector3=measured.corner
	var hull_expected:float=(basis*corner).y
	var rail_dot:=expected.dot(rail_axis)
	var car_dot:=-basis.y.dot(car_axis)
	var gap:float=absf(hull_expected-measured.hull)
	var travel_dot:=car_dir.dot(measured.chord)
	var position_error:float=witness.point.distance_to(witness.sample)
	var good:bool=rail_dot>.9999 and car_dot>.999 and travel_dot>.9999 and gap<.15 and measured.centre_error<.03
	var row:={"name":label,"loop":k.y,"car":k.x,"t":witness.t,"car_t":measured.guide.t,"p":array3(witness.p),"q":array3(witness.q),"curve":array3(witness.point),"ring":array3(witness.sample),"expected":array3(expected),"rail":array3(rail_axis),"car_axis":array3(car_axis),"direction":array3(car_dir),"chord":array3(measured.chord),"car_offset":measured.x,"corner":array3(corner),"expected_hull":hull_expected,"hull":measured.hull,"rail_dot":rail_dot,"car_dot":car_dot,"travel_dot":travel_dot,"position_error":position_error,"ok":good}
	print("SUSPENDED_GEOMETRY ",JSON.stringify(row,"",true,true))
	if not good:print("FAIL crown geometry ",label," car and loop ",k)
	return good
