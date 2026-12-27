# Debug build, test_campaign_replay.gd -- resume Astra <shots>.
# Use the Science save with Log Mill built on the eastern slope.
extends "res://tools/test_science_wateride.gd"

func check_promotion() -> bool:
	var park = JSON.parse_string(loader.CapturePark())
	var mills: Array = park.Objects.filter(func(o): return o.TypeId == 1180 and o.Track != null)
	if mills.size() != 1 or not mills[0].Track.Closed: return stop("one completed Log Mill")
	var site = loader.get_node("rides/logmill")
	var train = loader.TrainOf(site)
	if not train: return stop("train on the saved Log Mill")
	if not preload("res://tools/coaster_clearance.gd").station_axis(train,site,"logmill_station"):
		return stop("station entry and departure must face the next marker")
	var holder = train.get_parent()
	if not holder.has_meta("track"): return stop("preserved track")
	var info := preload("res://tools/coaster_clearance.gd").measure(loader,holder)
	if info.is_empty(): return stop("swept rail triangles and matching terrain")
	var bounds:AABB = info.bounds
	var below:int = info.buried
	var real := preload("res://tools/coaster_floor_triangles.gd").measure(loader,holder)
	if real.is_empty(): return stop("visible floor triangles")
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.current = true
	var lowest: Vector3 = real.lowest
	cam.look_at_from_position(lowest+Vector3(28,5,21),lowest)
	await frames(2)
	shot("actual_low_a")
	cam.look_at_from_position(lowest+Vector3(-23,6,26),lowest)
	await frames(2)
	shot("actual_low_b")
	if real.buried != 0: return stop("swept rail below rendered terrain")
	var centre := bounds.get_center()
	var span := bounds.size.length()
	cam.look_at_from_position(centre + Vector3(0.52,0.65,0.6)*span, centre)
	await frames(2)
	shot("241_mill")
	var hollow := Vector3(695.5827, -8.420899, -772.4702)
	cam.look_at_from_position(hollow + Vector3(46,27,42), hollow)
	await frames(2)
	shot("242_rail")
	if OS.get_environment("OPENTPI_MEASURE_BASELINE") != "1" and below != 0:
		return stop("rail above the terrain")
	return true
