extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var scene=load("res://scenes/main.tscn").instantiate()
	var loader=scene.get_node("LevelLoader")
	loader.LevelName="science"
	root.add_child(scene)
	for i in 12: await process_frame
	var cam=scene.get_node("Camera")
	Input.action_release("ui_up")
	for i in 440:
		if i in [3,20,45,63,100,111]:
			var event=InputEventKey.new()
			event.keycode=KEY_Z if i<40 else (KEY_DOWN if i<90 else KEY_D)
			event.pressed=i in [3,45,100]
			Input.parse_input_event(event)
		await process_frame
		var t:Transform3D=cam.global_transform
		if not t.is_finite() or t.origin.length()>5000 or absf(t.basis.determinant()-1)>0.001:
			print("CAMERA_FAIL ",i," ",t)
			quit(1)
			return
	print("CAMERA_FINITE_OK ",loader.CurrentLevel," ",loader.ParkTurn," ",cam.global_position)
	quit(0)
