extends "res://tools/test_polar_expansion.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	var park=JSON.parse_string(loader.CapturePark())
	if m.Number!=10 or m.GoldenTickets!=5 or park.Account.AdmissionFee!=38 or park.VisitorState.Rides.filter(func(r):return r.Ride.Price==100).size()!=3:return stop("tariffs restore")
	await frames(120)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,8)
	await pan(KEY_D,16)
	shot("94_east")
	if not await use(label_button(["Path", "Chemin"]), "path"): return false
	for point in [Vector2i(58,27),Vector2i(65,27)]:
		if not await tile(point): return false
	if not await use(label_button(["Select", "Sélection"]), "select"): return false
	var cursor = root.find_children("*", "Node", true, false).filter(func(n): return n.has_method("ExitPathEnd"))[0]
	if not await polar_buy(cursor,"Rides",["sim","tv"],1104,27,[60],[31]):return false
	await pan(KEY_Q,16)
	if not await use(label_button(["Demolish","Démolir"]),"demolish"):return false
	for i in 2:
		if not await tile(Vector2i(42,35)):return false
	await frames(14)
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var live = JSON.parse_string(loader.CapturePark()).VisitorState
	if live.Rides.any(func(r):return r.TypeId==1140):return stop("old bumpers removed")
	for id in [26,28]:
		if not live.Visitors.People.any(func(p):return p.Id==id and p.RideId!=3):return stop("released rider")
	if not await polar_buy(cursor,"Rides",["hover bumpers"],1140,27,[42],[35]):return false
	shot("95_capacity")
	if not await save_checkpoint("M"):return false
	for i in 100:
		await frames(40)
		if i%10==0:log_step("capacity",str(m.AwaitingStart),loader.get_node("visitors").Describe())
		var state=JSON.parse_string(loader.CapturePark()).VisitorState
		if state.Rides.any(func(r):return r.TypeId==1140 and r.Ride.Customers>0) and state.Rides.any(func(r):return r.TypeId==1104 and r.Ride.Customers>0):break
	if not await save_checkpoint("N"):return false
	print("SCIENCE_CAPACITY east")
	return true

func choose_row(tree: Tree, row: TreeItem) -> bool:
	for i in 60:
		var rect := tree.get_item_area_rect(row,0)
		if rect.end.y<tree.size.y-5:break
		var point := tree.get_global_rect().get_center()
		var move := InputEventMouseMotion.new()
		move.position = point
		root.push_input(move,true)
		for down in [true,false]:
			var wheel := InputEventMouseButton.new()
			wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
			wheel.position = point
			wheel.pressed = down
			root.push_input(wheel,true)
			await frames(2)
	return await super.choose_row(tree,row)

func polar_connect(cursor, item: Dictionary, path_y: int) -> bool:
	if item.TypeId==1140:return await super.polar_connect(cursor,item,path_y)
	var start := Vector2i(item.Queue[0].Y, item.Queue[0].X-4)
	for point in [Vector2i(start.x,path_y+1),Vector2i(start.x,path_y)]:
		if cursor.get("_tool")==5 and not await tile(point): return false
	if cursor.get("_tool")==6:
		var cell: Vector2i = cursor.ExitPathEnd()
		log_step("exit",str(item.TypeId),str(cell))
		if item.TypeId==1104:
			if not await tile(Vector2i(cell.y,path_y)):return false
		else:
			if not await tile(Vector2i(58,cell.x-4)):return false
	return cursor.get("_tool")==0 or stop("east exit")
