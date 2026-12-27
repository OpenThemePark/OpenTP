# Godot .NET --fixed-fps 30 --script res://tools/test_staff_animation.gd -- /absolute/Inc-14V.otpsave [shots]
# Use an Inc save with a cleaner or mechanic at work and colleagues on patrol.
# Read the selected mesh texture, not just the sprite's intended animation.
extends SceneTree

var failures := 0

func _initialize():
	run.call_deferred()

func check(ok: bool, what: String):
	print(("ok   " if ok else "FAIL ") + what)
	if not ok:
		failures += 1

func run():
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0]):
		print("FAIL expected a park save with employees on duty")
		quit(1)
		return
	var raw := FileAccess.get_file_as_string(args[0])
	var saved: Dictionary = JSON.parse_string(raw)
	var scene := load("res://scenes/main.tscn").instantiate() as Node
	var loader: Node = scene.get_node("LevelLoader")
	loader.LevelName = saved.Level
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().size / 2)
	for i in 30:
		await process_frame
	loader.LoadPark(raw)
	var holder: Node = loader.get_node_or_null("park_staff")
	if not holder or holder.get_child_count() != saved.Staff.size():
		print("FAIL the saved roster did not return")
		quit(1)
		return

	# The native Inc ESP walk ranges are different on each sheet.
	var first := {"Handyman":65, "Mechanic":85, "Gardener":85, "Researcher":60, "Guard":185, "Entertainer":85}
	var walks := {}
	var jobs := {}
	var parked := {}
	var first_turn: int = loader.ParkTurn
	var on_call:bool= saved.Staff.any(func(a):return a.Role=="Mechanic" and a.get("Duty")!=null and int(a.Duty.State)==2)
	var max_turns := 240 if on_call else 14
	var invalid := 0
	var last_texture := {}
	var work_index := -1
	var indoor_index := -1
	for i in holder.get_child_count():
		var member: Dictionary = saved.Staff[i]
		var duty = member.get("Duty")
		if duty != null and int(duty.State) == 3:
			if member.Role in ["Handyman", "Mechanic"]:
				work_index = i
			elif member.Role == "Researcher":
				indoor_index = i
	if work_index >= 0:
		var camera = scene.get_node_or_null("Camera")
		if camera and camera.has_method("FocusOn"):
			camera.FocusOn(holder.get_child(work_index).global_position)
			camera.set("_zoom", 0.5)

	for tick in (max_turns * 10 + 40):
		await process_frame
		if tick == 4 and indoor_index >= 0:
			check(not holder.get_child(indoor_index).is_visible_in_tree(), "researcher and shadow are indoors")
		for i in holder.get_child_count():
			var employee = holder.get_child(i)
			if not employee.is_visible_in_tree():
				continue
			var role: String = saved.Staff[i].Role
			var clip: int = employee.AnimationId
			var frame: int = employee.FrameIndex
			if not first.has(role) or clip not in [1, 4]:
				continue
			var mesh: MeshInstance3D = employee.get_child(0)
			var texture: Texture2D = mesh.material_override.albedo_texture
			if not texture or frame < 0 or frame >= employee.FrameCount:
				invalid += 1
				continue
			if last_texture.get(i) == texture:
				continue
			last_texture[i] = texture
			var start: int = first[role] if clip == 1 else 0
			var length := 4 if clip == 4 and role == "Handyman" else 8
			if frame < start or frame >= start + length * 5:
				invalid += 1
				continue
			# Group by person AND direction. Turning alone cannot satisfy the test.
			var key := "%s#%d/%d" % [role, i, floori(float(frame - start) / length)]
			var samples := walks if clip == 1 else jobs
			if not samples.has(key):
				samples[key] = {}
			samples[key][hash(texture.get_image().get_data())] = true
			if clip == 4:
				if not parked.has(key):
					parked[key] = employee.global_position
				if parked[key].distance_to(employee.global_position) > 0.01:
					invalid += 1
		if tick in [12, 21] and args.size() > 1:
			RenderingServer.force_draw()
			root.get_texture().get_image().save_png(args[1].path_join("staff_%d.png" % tick))
		if on_call and jobs.keys().any(func(k):return k.begins_with("Mechanic") and jobs[k].size()==8):
			break
		if loader.ParkTurn >= first_turn + max_turns:
			break

	var moving := {}
	var working := {}
	for key in walks:
		if walks[key].size() >= 3:
			moving[key] = walks[key].size()
	for key in jobs:
		if jobs[key].size() >= 3:
			working[key] = jobs[key].size()
	print("STAFF_ANIMATION walk=", moving, " work=", working, " invalid=", invalid, " turns=", loader.ParkTurn - first_turn)
	check(loader.ParkTurn > first_turn, "park time advanced")
	check(invalid == 0, "sheet bounds, work positions and textures are valid")
	check(not moving.is_empty(), "a walking employee displays three distinct poses in one direction")
	check(not working.is_empty(), "a stationary employee displays three distinct work poses")
	if on_call:check(working.keys().any(func(k):return k.begins_with("Mechanic") and working[k]==8),"eight repair frames at the same ride")
	print("FAILURES ", failures)
	quit(1 if failures else 0)
