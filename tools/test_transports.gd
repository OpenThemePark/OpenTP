# Godot .NET --headless --fixed-fps 30 --script res://tools/test_transports.gd -- water
# Follows each transport through two full arrival/stop/departure cycles.
extends SceneTree

func _initialize():
	start.call_deferred()

# World-space centre of the visible geometry, rebuilt from the animated vertices.
func centre(item):
	var box = AABB()
	var first = true
	for mesh in item.find_children("*","MeshInstance3D",true,false):
		if not mesh.is_visible_in_tree() or mesh.mesh == null: continue
		for i in mesh.mesh.get_surface_count():
			for v in mesh.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX]:
				var w = mesh.global_transform * v
				if first:
					box = AABB(w, Vector3.ZERO)
					first = false
				else: box = box.expand(w)
	return box.get_center()

func start():
	var scene = load("res://scenes/main.tscn").instantiate()
	var loader = scene.get_node("LevelLoader")
	loader.LevelName = OS.get_cmdline_user_args()[0]
	# The dispatcher only calls vehicles for visitors; this follows the scripts alone.
	loader.TransportAnimationTest = true
	root.add_child(scene)
	for i in 4: await process_frame
	var tracks = {}
	for name in ["bus","heli","mono","seaplane","ferry"]:
		var item = loader.get_node_or_null("features/" + name)
		if item == null: continue
		var vm = item.get_node_or_null(name + "_rse")
		if vm == null:
			print("MISSING_VM ", name)
			continue
		var loop = vm.get_node_or_null("TransportTestLoop")
		if loop: loop.StopSeconds = 1.0
		tracks[name] = {"item": item, "vm": vm, "status": -1, "cycles": 0, "since": 0, "travel": 0.0, "last": centre(item)}
	var ok = not tracks.is_empty()
	for frame in 30 * 240:
		await process_frame
		var done = true
		for name in tracks:
			var t = tracks[name]
			var status = t.vm.GetVar(1)
			if frame % 6 == 0:
				var now = centre(t.item)
				t.travel += now.distance_to(t.last)
				t.last = now
			if status != t.status:
				if t.status == 6: t.cycles += 1
				print("PHASE ", loader.LevelName, " ", name, " t=", snappedf(frame / 30.0, 0.1), " status=", status,
					" after=", snappedf((frame - t.since) / 30.0, 0.1), "s travel=", int(t.travel), " at=", Vector3i(t.last),
					" clip=", t.vm.get_meta("dbg_rse_last_trigger", "").get_slice("|", 0), "/", t.vm.get_meta("dbg_rse_last_trigger", "").get_slice("|", 1))
				t.status = status
				t.since = frame
				t.travel = 0.0
			if t.cycles < 2: done = false
		if done: break
	for name in tracks:
		print("TRANSPORT ", loader.LevelName, " ", name, " cycles=", tracks[name].cycles)
		ok = ok and tracks[name].cycles >= 2
	print("TRANSPORT_TEST ", loader.LevelName, " passed=", ok)
	quit(0 if ok else 1)
