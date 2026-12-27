extends "res://tools/test_polar_resume.gd"

func play_expanded(m,park):
	await frames(120)
	if m.Number!=14 or m.GoldenTickets!=3 or not m.Here:return stop("spout ticket after reload")
	var whale=park.Objects.filter(func(o):return o.TypeId==2195)
	if whale.size()!=1 or whale[0].Queue.size()!=3:return stop("Whale queue")
	if not park.VisitorState.Rides.any(func(r):return r.TypeId==2195):return stop("Whale controller")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Q,18)
	await pan(KEY_Z,33)
	shot("108_spout")
	log_step("whale",str([m.ChallengeStage(24),m.ChallengeValue(24)]),loader.get_node("visitors").Describe())
	if not await use(label_button(["Path","Chemin"]),"path"):return
	for line in [[28,56,14,56],[14,56,14,50],[14,43,14,34],[14,34,14,24],[14,24,13,24],[13,24,13,14],[13,14,25,14],[25,14,39,14],[39,14,39,20],[39,20,39,26],[39,26,40,26]]:
		if not await stroke(line):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	if not await save_checkpoint("F"):return
	print("WHALE_RETURN paths")
	quit(0)

func stroke(line:Array) -> bool:
	var start=Vector2i(line[0],line[1])
	var end=Vector2i(line[2],line[3])
	var cam=root.get_camera_3d()
	var middle=(Vector2(start)+Vector2(end))/2
	var dx=middle.x-cam.global_position.x/10
	var dy=middle.y+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))
	if not await tile(start) or not await tile(end):return false
	var paths=JSON.parse_string(loader.CapturePark()).Paths.map(func(o):return Vector2i(o.Y,o.X-4))
	for i in range(1,1+maxi(abs(end.x-start.x),abs(end.y-start.y))):
		if start+i*(end-start).sign() not in paths:
			log_step("path missing",str(line),str(paths))
			shot("109_block")
			return stop("missing path "+str(line))
	return true
