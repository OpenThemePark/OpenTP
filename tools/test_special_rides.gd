# Godot .NET --fixed-fps 30 --script res://tools/test_special_rides.gd -- science /absolute/save.otpsave [shots]
# A fresh level must still have closed sites. Reload an actual working campaign,
# through the same restoration path as test_coaster_save.gd. Never open a site by force.
extends SceneTree

const RIDES = {
	"water": {"dbdrop":2103, "husky":2102, "slghswg":2194, "wspout":2195},
	"arabian": {"apcoast":3180, "g-spnr":3109, "gokarts":3150, "scorps":3140},
	"science": {"logmill":1180, "tourride":1170, "vict_hs":1110, "wateride":1160},
}
const TOGGLE_ID := 101 # ObjectInteractor.MenuOpenCloseId, independent of language and price label.
var loader: Node3D
var failures := 0
var out := ""
var fixed := {}

func _initialize():
	start.call_deferred()

func check(ok: bool, label: String) -> bool:
	if not ok:
		print("FAIL ", label)
		failures += 1
	return ok

func frames(n: int):
	for i in n: await process_frame

# Exclude the hoarding. Its triangles cannot stand in for the ride itself.
func drawn(item: Node3D) -> Array:
	var count := 0
	var box := AABB()
	var wall := item.get_node_or_null("hoarding")
	for mesh in item.find_children("*", "MeshInstance3D", true, false):
		if not mesh.is_visible_in_tree() or mesh.mesh == null or (wall and wall.is_ancestor_of(mesh)): continue
		for i in mesh.mesh.get_surface_count():
			if mesh.mesh is ArrayMesh and mesh.mesh.surface_get_primitive_type(i) != Mesh.PRIMITIVE_TRIANGLES: continue
			var arrays = mesh.mesh.surface_get_arrays(i)
			var v = arrays[Mesh.ARRAY_VERTEX]
			var idx = arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX] != null else range(v.size())
			for t in range(0, idx.size() - 2, 3):
				if idx[t] == idx[t+1] or idx[t] == idx[t+2] or idx[t+1] == idx[t+2]: continue
				if count == 0: box = AABB(mesh.global_transform * v[idx[t]], Vector3.ZERO)
				count += 1
				for k in 3: box = box.expand(mesh.global_transform * v[idx[t+k]])
	return [count, box]

func shot(box: AABB, suffix: String):
	if out == "" or box.size.length() <= 0.0: return
	var original := root.get_camera_3d()
	var camera := Camera3D.new()
	camera.far = 5000.0
	root.add_child(camera)
	camera.global_position = box.get_center() + Vector3(0.7,0.8,1.0).normalized() * maxf(box.size.length(),40.0) * 1.3
	camera.look_at(box.get_center())
	var layers := root.find_children("*", "CanvasLayer", true, false).filter(func(n): return n.visible)
	for layer in layers: layer.visible = false
	camera.make_current()
	if OS.get_environment("OPENTPI_SPECIAL_FORCE_DRAW") == "1":
		RenderingServer.force_draw(false)
	else:
		await RenderingServer.frame_post_draw
	check(root.get_texture().get_image().save_png(out.path_join(suffix + ".png")) == OK, "capture " + suffix)
	if original: original.make_current()
	camera.queue_free()
	for layer in layers: layer.visible = true

func closed_land_menu(item: Node3D) -> bool:
	# Inspect the actual menu without emitting a disabled action.
	for child in item.get_children():
		if not child.has_method("ShowContextMenu"): continue
		child.ShowContextMenu(Vector2(50,50))
		for menu in root.find_children("*", "PopupMenu", true, false):
			if not menu.visible: continue
			var i: int = menu.get_item_index(TOGGLE_ID)
			var locked: bool = i >= 0 and menu.is_item_disabled(i)
			menu.hide()
			if i >= 0: return locked
	return false

func validate_wall(item: Node3D, cells: Array, opened: bool) -> int:
	var wall := item.get_node_or_null("hoarding")
	if not check(wall != null, str(item.name) + " hoarding"): return -1
	var expected := 0
	for cell in cells:
		for step in [Vector2i.LEFT,Vector2i.RIGHT,Vector2i.UP,Vector2i.DOWN]:
			if not cells.has(cell + step): expected += 1
	var panels: int = wall.PanelCount()
	check(panels == expected and panels >= 4, "%s perimeter %d/%d" % [item.name,panels,expected])
	var bad := 0
	for i in panels:
		# RideHoarding.PanelRise. The final panels never quite reach 1.
		var target := 0.0 if opened else clampf(4.0 - 3.2 * i / panels,0,1) * (1.0 if i%2 == 0 else 0.8)
		if absf(wall.PanelRise(i) - target) > 0.001: bad += 1
	check(bad == 0, "%s bad panels %d open=%s" % [item.name,bad,opened])
	return panels

func inspect_site(level: String, name_id: String, opened: bool):
	var item := loader.get_node_or_null("rides/" + name_id) as Node3D
	if not check(item != null, name_id + " fixed model"): return
	var vm := item.get_node_or_null(name_id + "_rse")
	if not check(vm != null, name_id + " RSE"): return
	var special: int = vm.GetVar("VAR_SPECIAL",-1)
	check(special == int(opened) and item.has_meta("footprint") == opened, name_id + " VAR_SPECIAL and registration")
	var cells: Array = item.get_meta("special_footprint",[])
	if not check(not cells.is_empty() and item.has_meta("plate_points"), name_id + " foundation data"): return
	var plate: PackedVector3Array = item.get_meta("plate_points")
	var base_ok := plate.size()%3 == 0 and item.global_position.is_finite()
	for p in plate:
		if not p.is_finite(): base_ok = false
	check(base_ok, name_id + " finite ground plate")
	var locked := cells.any(func(t): return loader.ParkShadeAt(t) < 1.0)
	var panels := validate_wall(item,cells,opened)
	var geometry := drawn(item)
	var box: AABB = geometry[1]
	check(geometry[0] > 0 and box.is_finite() and box.has_volume(), name_id + " visible model")
	if not opened:
		if locked: check(closed_land_menu(item), name_id + " disabled action on closed land")
		fixed[name_id] = [item.global_transform,cells.duplicate(),plate,box]
	else:
		if not check(fixed.has(name_id),name_id + " original site"): return
		var base: Array = fixed[name_id]
		check(item.global_transform.is_equal_approx(base[0]) and cells == base[1] and plate == base[2],name_id + " same position, footprint and ground plate")
		check(item.get_meta("ride_status",-1) == 0 and not locked,name_id + " open on cleared land")
		for flag in ["VAR_RIDECLOSED","VAR_BREAKSTAT","VAR_BROKEN"]:
			if vm.HasVar(flag): check(vm.GetVar(flag,-1) == 0,name_id + " " + flag)
		# Keep the station in the same framing even if a restored track spans the whole park.
		box = base[3]
	print("SITE ",level," ",name_id," special=",special," locked=",locked," panels=",panels," plate=",plate.size()," triangles=",geometry[0])
	await shot(box,"%s_%s_%s" % [level,name_id,"open" if opened else "closed"])

func unique(rows: Array, id: int) -> Dictionary:
	var matches := rows.filter(func(r): return int(r.TypeId) == id)
	if not check(matches.size() == 1,"one record for %d, saw %d" % [id,matches.size()]): return {}
	return matches[0]

func aboard(data: Dictionary, ride_id: int) -> Array:
	var people: Array = data.VisitorState.Visitors.People
	var ids := people.filter(func(p): return p.State == 20 and p.RideId == ride_id).map(func(p): return int(p.Id))
	ids.sort()
	return ids

func compare_at_load(saved: Dictionary, restored: Dictionary, name_id: String, id: int):
	var before := unique(saved.VisitorState.Rides,id)
	var now := unique(restored.VisitorState.Rides,id)
	var obj := unique(saved.Objects,id)
	var built := unique(restored.Objects,id)
	if before.is_empty() or now.is_empty() or obj.is_empty() or built.is_empty(): return
	check(obj.TopLeft == built.TopLeft and obj.Entrance == built.Entrance and obj.Exit == built.Exit and obj.Queue == built.Queue and not built.Queue.is_empty(), name_id + " site, entrance, exit and queue")
	check(before.Ride.Id == now.Ride.Id and before.Status == 0 and now.Status == 0 and now.Built == before.Built and now.Speed == before.Speed, name_id + " open, same ride, build date and speed")
	check(before.Ride.Customers > 0 and before.Ride.Takings > 0 and now.Ride.Customers == before.Ride.Customers and now.Ride.Takings == before.Ride.Takings, name_id + " paying customers and takings restored")
	var seated := aboard(saved,int(before.Ride.Id))
	check(aboard(restored,int(before.Ride.Id)) == seated and now.Ride.Queue == before.Ride.Queue, name_id + " same aboard and queued guests")
	var count := 0
	if id in [1180,3180]:
		if not check(before.Train != null and now.Train != null and built.Track != null and built.Track.Closed, name_id + " closed circuit and train"): return
		count = before.Train.Variables.size()
		check(count > 0 and now.Train.Variables == before.Train.Variables and now.Train.Riders == before.Train.Riders and now.Train.Train.Running == before.Train.Train.Running, name_id + " all train variables, riders and movement state")
	else:
		if not check(before.Script != null and now.Script != null, name_id + " script present"): return
		var a: Dictionary = before.Script.Machine
		var b: Dictionary = now.Script.Machine
		count = a.Variables.size()
		check(count > 0 and a.ProgramId == b.ProgramId and a.Variables == b.Variables and a.InstructionPointer == b.InstructionPointer and a.ElapsedMilliseconds == b.ElapsedMilliseconds, name_id + " all RSE variables, program and clock")
		check(a.Walkers == b.Walkers and a.Bouncing == b.Bouncing, name_id + " passenger motion restored")
	print("RESUME ",id," ",name_id," variables=",count," clients=",now.Ride.Customers," receipts=",now.Ride.Takings," aboard=",seated)

func activity(initial: Dictionary, later: Dictionary, name_id: String, id: int):
	var a := unique(initial.VisitorState.Rides,id)
	var b := unique(later.VisitorState.Rides,id)
	var site := loader.get_node_or_null("rides/" + name_id)
	if a.is_empty() or b.is_empty() or not site: return
	var vm := site.get_node_or_null(name_id + "_rse")
	if not vm: return
	var trigger := str(vm.get_meta("dbg_rse_last_trigger",""))
	var looping := str(vm.get_meta("dbg_rse_last_loop",""))
	var delta_ms := 0.0
	if id in [1180,3180]:
		# The coaster has a separate station presentation and a train controller.
		# Both supplied trains are waiting for riders at the saved turn.
		check(loader.TrainOf(site) != null and b.Train != null and b.Train.Variables.VAR_CAPACITY > 0,name_id + " live train")
		check((trigger != "" and not trigger.begins_with("11|")) or (looping != "" and not looping.begins_with("11|")),name_id + " opened station script")
	elif a.Script and b.Script:
		delta_ms = b.Script.Machine.ElapsedMilliseconds - a.Script.Machine.ElapsedMilliseconds
		check(b.Script.Machine.IsRunning and delta_ms > 0 and b.Script.Host.Requested and not b.Script.Host.Clips.is_empty(),name_id + " RSE advancing with bound animation")
	else: check(false,name_id + " missing runtime script")
	print("ACTIVE ",id," ",name_id," elapsed_ms=",delta_ms," trigger=",trigger.get_slice("|",0)," loop=",looping.get_slice("|",0)," clients=",b.Ride.Customers)

func start():
	var args := OS.get_cmdline_user_args()
	if args.size() < 2 or not RIDES.has(args[0]) or not FileAccess.file_exists(args[1]):
		print("FAIL expected a supported Inc park and a real save file")
		quit(1)
		return
	var level := args[0]
	var raw := FileAccess.get_file_as_string(args[1])
	var saved: Dictionary = JSON.parse_string(raw)
	if not check(saved.Level == level,"matching save"):
		quit(1)
		return
	if args.size() >= 3: out = args[2]
	var scene := load("res://scenes/main.tscn").instantiate() as Node
	loader = scene.get_node("LevelLoader")
	loader.LevelName = level
	loader.PreloadCatalog = true
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().size / 2)
	await frames(120)
	var sites: Dictionary = RIDES[level]
	for name_id in sites: await inspect_site(level,name_id,false)
	if failures:
		quit(1)
		return
	loader.LoadPark(raw)
	# No game frame may elapse before this readback.
	var restored: Dictionary = JSON.parse_string(loader.CapturePark())
	check(restored.Level == level and restored.Turn == saved.Turn and loader.ParkTurn == int(saved.Turn),"restored at same turn")
	check(loader.ParkBalance == int(saved.Account.Balance) and restored.Account.Balance == saved.Account.Balance and restored.Account.Loans == saved.Account.Loans,"no reconstruction charge or new loan")
	print("RESTORE ",level," turn=",restored.Turn," balance=",restored.Account.Balance," original=",saved.Account.Balance)
	for name_id in sites: compare_at_load(saved,restored,name_id,sites[name_id])
	# Wait past the 0.3/s lowering of the wall and the construction clip of fixed stations.
	await frames(450)
	var later: Dictionary = JSON.parse_string(loader.CapturePark())
	check(later.Turn > restored.Turn, "simulation resumed")
	for name_id in sites:
		await inspect_site(level,name_id,true)
		activity(restored,later,name_id,sites[name_id])
	print("SPECIAL_RIDES ",level," passed=",failures == 0," failures=",failures)
	quit(1 if failures else 0)
