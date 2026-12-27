# Debug executable. Resume the three-loop Inc-17Records park and measure the actual mesh.
extends "res://tools/test_palace_coaster.gd"

func build(m, park):
	var site = loader.get_node("rides/apcoast")
	var train = loader.TrainOf(site)
	if not train or m.Number!=17 or train.get_meta("track_loops",0)!=3: return stop("three Palace loops")
	if not preload("res://tools/coaster_clearance.gd").station_axis(train,site,"apcoast_station"):
		return stop("station entry and departure must face the next marker")
	var holder = train.get_parent()
	if not holder.has_meta("track"):return stop("retained Palace track")
	var info := preload("res://tools/coaster_clearance.gd").measure(loader,holder)
	if info.is_empty():return stop("swept rail triangles and matching terrain")
	var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,holder)
	if real.is_empty(): return stop("visible floor triangles")
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.current=true
	var lowest: Vector3 = real.lowest
	cam.look_at_from_position(lowest+Vector3(28,5,21),lowest)
	await frames(2)
	shot("actual_low_a")
	cam.look_at_from_position(lowest+Vector3(-23,6,26),lowest)
	await frames(2)
	shot("actual_low_b")
	if real.buried != 0: return stop("swept rail below rendered terrain")
	var focus := Vector3(854.9696,15,-377.6271)
	cam.look_at_from_position(focus+Vector3(26,35,-86),focus)
	await frames(2)
	shot("252_palace_dip")
	cam.look_at_from_position(Vector3(820,104,-470),Vector3(820,27,-350))
	await frames(2)
	shot("253_palace_side")
	print("PALACE rail ",park.Turn," speed ",train.get_meta("track_speed",0)," height ",train.get_meta("track_height",0))
	if OS.get_environment("OPENTPI_MEASURE_BASELINE")!="1" and info.buried!=0:
		return stop("Palace track under the terrain")
	quit(1 if failed else 0)
