# World, Fantasy A. The same Candy Coaster loop, one loft level apart at its summit.
# Reviewed by the park every 100 turns. Never writes the park or the profile directly.
extends "res://tools/test_world_area_ticket.gd"

const HEIGHT_RIDE := 4190
const HEIGHT_LOT := [1,31,25,79]
const HEIGHT_SUPPORTS := [[20,31,0],[22,37,1],[21,43,2],[19,49,3],[13,51,3],[7,49,2],[5,43,1],[6,36,0]]

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["limit","build","cold"]:
		quit(2)
		return
	var cold:=args[0]=="cold"
	var high:=args[0]!="limit"
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if not await resume_world("fantasy","H" if cold else "A"):return
	baseline=book()
	frozen=park_data()
	var tickets:=int(loader.WorldTickets)
	if (int(baseline.Global)&1)!=int(cold):return stop("expected height ticket at start")
	print("WORLD_HEIGHT_BASE ",args[0]," ",loader.ParkTurn," cash ",loader.ParkBalance," ",JSON.stringify(baseline))
	if cold:
		var disk=JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/fantasy/New saveH.otpsave"))
		if not disk or height_ride(disk)!=height_ride(frozen):return stop("restored track, entrance, queue, exit and station")
	else:
		if frozen.Paths.size()!=87 or frozen.Objects.size()!=6 or not frozen.get("LandPurchases",[]).is_empty():
			return stop("original Fantasy A with six rides")
		if not quoted(HEIGHT_LOT):return stop("west extension from Fantasy A")
		if not await acquire(HEIGHT_LOT,101200):return
		if not await height_build(high):return
	if not height_check(high):return
	var next_review:=int(loader.ParkTurn/100)*100+100
	if not await until(func():return loader.ParkTurn>=next_review,450,"height review"):return
	var win:=high and not cold
	var expected:=baseline.duplicate(true)
	if win:expected.Global=float(int(baseline.Global)|1)
	if book()!=expected or loader.WorldTickets!=tickets+int(win):return stop("only the new global height flag")
	if not await until(func():return loader.ParkTurn>=next_review+100,450,"second height review"):return
	if book()!=expected or loader.WorldTickets!=tickets+int(win):return stop("no repeated credit")
	if not height_check(high):return
	var trains:=loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("track_height") and not n.is_queued_for_deletion())
	var train:Node3D=trains[0]
	var curve:Curve3D=train.get_meta("debug_rail_curve")
	var route:=curve.get_baked_points()
	var bounds:=AABB(train.to_global(route[0]),Vector3.ZERO)
	for point in route:bounds=bounds.expand(train.to_global(point))
	print("WORLD_HEIGHT_RAIL ",bounds," cars ",train.get_child_count()," length ",curve.get_baked_length())
	if train.get_child_count()==0 or bounds.size.y<60:return stop("cars and track after placement or reload")
	var camera:=Camera3D.new()
	root.add_child(camera)
	camera.current=true
	camera.far=1600
	var focus:=bounds.get_center()
	camera.look_at_from_position(focus+Vector3(-195,135,180),focus)
	await frames(2)
	shot("03_checked")
	var low:=preload("res://tools/coaster_floor_triangles.gd").measure(loader,train.get_parent())
	if low.is_empty() or low.buried>0 or low.minimum<=0:return stop("rail above visible World terrain")
	camera.look_at_from_position(low.lowest+Vector3(32,12,23),low.lowest+Vector3.UP*2)
	await frames(2)
	shot("04_lowest")
	camera.queue_free()
	await frames(2)
	if win:
		if not await save_checkpoint("H"):return
		var disk=JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/fantasy/New saveH.otpsave"))
		if not disk or height_ride(disk)!=height_ride(park_data()):return stop("track survives the save")
	print("WORLD_HEIGHT_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",JSON.stringify(book()))
	quit(1 if failed else 0)

func height_ride(data:Dictionary)->Dictionary:
	var stations:Array=data.Objects.filter(func(o):return o.TypeId==HEIGHT_RIDE)
	return stations[0] if stations.size()==1 else {}

func height_check(high:bool)->bool:
	var data:=park_data()
	var station:=height_ride(data)
	if station.is_empty() or not station.Track or not station.Track.Closed or station.QueueOpen:return stop("closed rail and connected queue")
	var trains:=loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("track_height") and not n.is_queued_for_deletion())
	if trains.size()!=1:return stop("one completed track with a real train")
	var peak:=float(trains[0].get_meta("track_height"))
	var count:=0
	var peak_level:=3 if high else 2
	for p in station.Track.Pylons:
		if p.Level==peak_level:count+=1
		if p.Level>peak_level:return stop("maximum requested pylon level")
	print("WORLD_HEIGHT_MEASURE ",data.Turn," peak ",peak," level ",peak_level," count ",count," pylons ",station.Track.Pylons.size()," ",JSON.stringify(book()))
	if count<2 or peak<70 or (int(peak)>105)!=high:return stop("height on the expected side of 105")
	if not data.VisitorState.Rides.any(func(r):return r.TypeId==HEIGHT_RIDE):return stop("connected coaster controller")
	if not frozen.Paths.all(func(t):return t in data.Paths):return stop("original paths preserved")
	for obj in frozen.Objects:
		if obj.TypeId!=HEIGHT_RIDE and obj not in data.Objects:return stop("existing attractions preserved")
	return true

func height_build(high:bool)->bool:
	if not await use(label_button(["Path","Chemin"]),"western approach"):return false
	for tile_at in [Vector2i(30,ROAD),Vector2i(10,ROAD)]:
		if not await world_tile(tile_at):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	if not park_data().Paths.any(func(p):return p.X==ROAD+4 and p.Y==13):return stop("western road at y=24")
	wanted_title="Candy Coaster"
	if not await offer(12500,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Candy Coaster"):return stop("Candy Coaster purchase")
	var before:=int(loader.ParkBalance)
	if not await world_tile(Vector2i(13,30)):return false
	await frames(5)
	var draft=root.find_child("CoasterBuilder",true,false)
	var station:=height_ride(park_data())
	print("WORLD_HEIGHT_DRAFT ",loader.ParkTurn," ",before," -> ",loader.ParkBalance," ",station," editor ",draft)
	if not draft or station.is_empty() or station.Queue.is_empty():return stop("Candy Coaster free construction")
	print("WORLD_HEIGHT_STATION ",draft.StartTile," to ",draft.EndTile," origin ",loader.ParkShadeOrigin)
	shot("01_station")
	var current:=0
	for spec in HEIGHT_SUPPORTS:
		var target:=Vector2i(spec[0],spec[1])
		var level:=mini(spec[2],3 if high else 2)
		while current!=level:
			await key(KEY_PAGEUP if current<level else KEY_PAGEDOWN)
			current+=signi(level-current)
		var grid:=grid_at(target.x,target.y)
		var legal:Array=draft.ValidTiles()
		if grid not in legal:
			print("WORLD_HEIGHT_BLOCKED ",target," grid ",grid," from ",draft.EndTile," legal ",legal)
			return stop("editor allows requested pylon")
		await frame_block(Vector2(target))
		var pos:=root.get_camera_3d().unproject_position(loader.MapTileCentre(grid))
		print("WORLD_HEIGHT_SUPPORT ",target," level ",level," point ",pos," ground ",loader.MapTileCentre(grid).y)
		if not Rect2(205,105,1630,780).has_point(pos):return stop("visible build tile away from toolbar")
		var index:=int(draft.PylonCount)
		await click(pos)
		if not is_instance_valid(draft) or draft.PylonCount!=index+1 or draft.EndTile!=grid or draft.LevelAt(index)!=level:
			return stop("one paid-plan support at expected level "+str(target))
	if not draft.CanLink():return stop("return span reaches start")
	if book()!=baseline:return stop("no credit on open draft")
	shot("02_plan")
	await key(KEY_ENTER)
	await frames(5)
	var completed:=height_ride(park_data())
	print("WORLD_HEIGHT_LINK ",loader.ParkTurn," ",cursor.get("_tool")," ",completed)
	if not completed.get("Track") or not completed.Track.Closed:return stop("closed track after Enter")
	var qx:=int(completed.Queue[0].Y)-int(loader.ParkShadeOrigin.y)
	for row in [ROAD+1,ROAD]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(qx,row)):return false
	if cursor.get("_tool")==6:
		var exit_end:Vector2i=cursor.ExitPathEnd()-loader.ParkShadeOrigin
		if not await world_tile(Vector2i(exit_end.y,ROAD)):return false
	if cursor.get("_tool")!=0:return stop("finish station queue and exit")
	await frames(10)
	return true
