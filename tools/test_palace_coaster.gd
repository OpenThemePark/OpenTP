# Inc mission 17. Start with only inc17bx/A or this test's B as Arabian.otpsave.
# The inherited menu route compares the entire loaded simulation before the first tick.
extends "res://tools/test_coaster_crew.gd"

func build(m,park):
	if not ready_for_track(park) or m.Awards!=4:return stop("qualified palace crew and four awards")
	var site=loader.get_node("rides/apcoast")
	var cells=site.get_meta("special_footprint",[])
	if cells.size()!=12 or cells.any(func(t):return loader.ParkShadeAt(t)<1.0):return stop("palace site unlocked")
	print("PALACE site ",site.global_position," ",cells," origin ",loader.ParkShadeOrigin," tickets ",m.GoldenTickets)
	if park.Objects.any(func(o):return o.TypeId==3180):
		if not check_palace(site,m,park):return
		await frames(120)
		if not check_palace(site,m,JSON.parse_string(loader.CapturePark())):return
		print("PALACE restored ",loader.ParkTurn," ",m.GoldenTickets)
		quit(1 if failed else 0)
		return
	if m.GoldenTickets!=2:return stop("two tickets at the start of A")
	await centre_palace(Vector2(80,28))
	if not await open_palace(site):return
	var draft=root.find_child("CoasterBuilder",true,false)
	if not draft or m.GoldenTickets!=2:return stop("editor before charging")
	print("PALACE markers ",site.get_meta("apcoast_station",[])," ",draft.StartTile," ",draft.EndTile)
	await key(KEY_ENTER)
	await frames(6)
	if not root.find_child("CoasterBuilder",true,false) or m.GoldenTickets!=2:return stop("reject an empty circuit")
	await key(KEY_ESCAPE)
	await frames(12)
	if m.GoldenTickets!=2 or site.has_meta("footprint") or root.find_child("CoasterBuilder",true,false):return stop("cancel without buying")
	shot("197_cancelled")
	if not await open_palace(site):return
	draft=root.find_child("CoasterBuilder",true,false)
	if not draft:return stop("second opening")
	# World x/y are the same coordinates used by tile() and stroke().
	# Follow the open end east, turn north, then return west above the station.
	if not await use(control("cb_prefabloop"),"prefabricated loops"):return
	for goal in [Vector2i(88,31),Vector2i(80,36),Vector2i(80,40)]:
		if not await support_click(draft,goal,true):return
	if not await use(control("cb_track"),"regular supports"):return
	for goal in [Vector2i(74,35),Vector2i(72,30)]:
		if not await support_click(draft,goal,false):return
	if not draft.CanLink():return stop("close from the west")
	await centre_palace(Vector2(80,32))
	shot("198_three_loops")
	if not await use(control("Finish"),"close palace coaster"):return
	await frames(12)
	if root.find_child("CoasterBuilder",true,false) or m.GoldenTickets!=1 or not loader.TrainOf(site):return stop("closed train for one ticket")
	var sales=JSON.parse_string(loader.CapturePark()).Objects.filter(func(o):return o.TypeId==3180)
	if sales.size()!=1 or sales[0].Queue.is_empty():return stop("palace entrance")
	print("PALACE paid ",loader.ParkTurn," ",sales[0])
	var head=Vector2i(sales[0].Queue[0].Y,sales[0].Queue[0].X-4)
	if head!=Vector2i(79,26):return stop("palace head "+str(head))
	# Leave the queue tool, extend the southern park road through the breach, then
	# select the orphan queue head to resume the ordinary two-sided connection.
	await key(KEY_ESCAPE)
	if not await use(label_button(["Path","Chemin"]),"path"):return
	# Mission 15 clears cliff.sam at (53,33). Its four central rows are
	# dots in AfterShape. Cross on y=36, away from both rows of X cells.
	# Stay west and south of the supports at (72,30) and (74,35).
	for leg in [[55,32,55,36],[55,36,64,36],[64,36,67,36],[67,36,67,30],[67,30,67,24],[67,24,75,24],[75,24,80,24]]:
		if not await stroke(leg):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	await centre_palace(Vector2(80,26))
	if not await tile(head):return
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	if cursor.get("_tool")!=5:return stop("resume unfinished palace queue at "+str(head))
	for row in [25,24]:
		if cursor.get("_tool")==5 and not await tile(Vector2i(head.x,row)):return
	print("PALACE queue ",cursor.get("_tool")," ",cursor.ExitPathEnd())
	if cursor.get("_tool")==6:
		var stub:Vector2i=cursor.ExitPathEnd()
		if not await tile(Vector2i(stub.y,24)):return
	if cursor.get("_tool")!=0:return stop("palace exit connected")
	await frames(36)
	if not check_palace(site,m,JSON.parse_string(loader.CapturePark())):return
	shot("199_connected")
	if not await save_checkpoint("B"):return
	print("PALACE saved ",loader.ParkTurn," ",m.GoldenTickets)
	quit(1 if failed else 0)

func check_palace(site,m,park) -> bool:
	var records=park.Objects.filter(func(o):return o.TypeId==3180)
	if records.size()!=1 or not loader.TrainOf(site) or m.GoldenTickets!=1:return stop("one purchased palace train")
	var track=records[0].Track
	if not track or not track.Closed:return stop("palace track closed")
	var loops=track.Pylons.filter(func(p):return p.Loop!=0).map(func(p):return int(p.Loop))
	if loops!=[1,2,1,2,1,2]:return stop("three loop pairs "+str(loops))
	var rides=park.VisitorState.Rides.filter(func(r):return r.TypeId==3180)
	if records[0].Queue.is_empty() or rides.size()!=1:return stop("palace available to guests")
	print("PALACE connected ",park.Turn," ",records[0].Queue," loops ",loops," customers ",rides[0].Ride.Customers," challenge ",m.ChallengeStage(29)," ",m.ChallengeValue(29))
	return true

func centre_palace(point:Vector2):
	var cam=root.get_camera_3d()
	var dx=point.x-cam.global_position.x/10
	var dy=point.y+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))

func open_palace(site,command:=101) -> bool:
	var at=root.get_camera_3d().unproject_position(site.global_position)
	print("PALACE camera ",root.get_camera_3d().global_position," ",at)
	if not Rect2(40,40,1840,910).has_point(at):return stop("palace visible")
	root.warp_mouse(at)
	var motion:=InputEventMouseMotion.new()
	motion.position=at
	root.push_input(motion,true)
	await frames(3)
	for down in [true,false]:
		var mouse:=InputEventMouseButton.new()
		mouse.button_index=MOUSE_BUTTON_RIGHT
		mouse.pressed=down
		mouse.position=at
		mouse.global_position=at
		root.push_input(mouse,true)
		await frames(3)
	var popup:PopupMenu=root.find_child("ObjectMenu",true,false)
	if not popup or not popup.visible:return stop("palace menu")
	var row:=popup.get_item_index(command)
	if row<0 or popup.is_item_disabled(row):return stop("palace opening enabled")
	print("PALACE open ",popup.get_item_text(row))
	await click(Vector2(popup.position)+Vector2(popup.size.x/2.0,popup.size.y*(1.5+row)/(popup.item_count+1)))
	await frames(20)
	return true

func support_click(draft,goal:Vector2i,loop:bool) -> bool:
	var origin:Vector2i=loader.ParkShadeOrigin
	var target=Vector2i(goal.y,goal.x)+origin
	var legal:Array=draft.ValidTiles()
	legal.sort_custom(func(a,b):return a.distance_squared_to(target)<b.distance_squared_to(target))
	var last:Vector2i=draft.EndTile
	await centre_palace(Vector2(goal))
	for point in legal:
		if point.distance_squared_to(target)>9:break
		var expected:Vector2i=Vector2i(Vector2(point)+4.0*Vector2(last-point).normalized()) if loop else point
		var at:=root.get_camera_3d().unproject_position(loader.MapTileCentre(point))
		if not Rect2(210,110,1620,770).has_point(at):continue
		await click(at)
		if draft.EndTile==last:continue
		print("PALACE support ",point," end ",draft.EndTile," expected ",expected)
		return draft.EndTile==expected or stop("support reached expected end")
	print("PALACE blocked ",goal," from ",last," legal ",legal.slice(0,12))
	return stop("build support at "+str(goal))
