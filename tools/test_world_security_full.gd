# Fantasy A, original perimeter. Only the controls can purchase land, place a
# camera or save. The layout describes player inputs and checked quotes.
extends "res://tools/test_world_area_ticket.gd"

const CAMERA_ITEM:=4414

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=3 or args[0] not in ["build","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var layout:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(args[1]))
	if FileAccess.get_sha256("user://saves/OpenTP/fantasy/New saveA.otpsave")!=layout.sha256:
		print("FAIL wrong Fantasy A")
		quit(2)
		return
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var cold:=args[0]=="cold"
	baseline=book()
	if (int(baseline.Secret)&1)!=int(cold):return stop("security starting bit")
	if not await resume_world("fantasy","S" if cold else "A"):return
	frozen=park_data()
	if not cold:
		if frozen.Objects.size()!=6 or frozen.Paths.size()!=87 or frozen.get("LandPurchases",[]).size()!=0 or loader.LandCellPrice!=100:
			return stop("Fantasy A without additional land")
		if loader.ParkBalance<142950:return stop("land and cameras budget")
		for i in layout.rects.size():
			var rect:Array=layout.rects[i]
			if not quoted(rect):return stop("land quote "+str(i)+" "+str(rect))
			if not await buy_strip(rect,i):return
		shot("01_perimeter")
		if not await place_cameras(layout.cameras):return
	var data:=park_data()
	if data.Objects.filter(func(o):return o.TypeId==CAMERA_ITEM).size()!=layout.cameras.size() or data.get("LandPurchases",[]).size()!=layout.rects.size():
		return stop("all cameras and rectangles")
	if not cold and (data.Paths!=frozen.Paths or data.Objects.filter(func(o):return o.TypeId!=CAMERA_ITEM)!=frozen.Objects):
		return stop("paths and six original rides intact")
	var after:int=(int(loader.ParkTurn/100)+2)*100+1
	if not await until(func():return loader.ParkTurn>=after,650,"two complete reviews"):return
	var expected:=baseline.duplicate(true)
	expected.Secret=float(int(expected.Secret)|1)
	if book()!=expected:return stop("exactly one new security flag across reviews "+JSON.stringify(book()))
	shot("03_covered")
	if not cold and not await save_checkpoint("S"):return
	print("WORLD_SECURITY_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.ParkBalance," ",JSON.stringify(book()))
	quit(1 if failed else 0)

func buy_strip(rect:Array,index:int)->bool:
	if not await select_feature("land",100):return false
	var a:=Vector2i(int(rect[0])+1,int(rect[1])+1)
	var b:=Vector2i(int(rect[2]),int(rect[3]))
	if not await world_tile(a) or not await world_tile(b):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var all_purchases=park_data().get("LandPurchases",[])
	print("WORLD_SECURITY_LAND ",index," ",rect," bought=",all_purchases.size()," balance=",loader.ParkBalance)
	if all_purchases.size()!=index+1:return stop("purchase "+str(index))
	var p=all_purchases[-1]
	if [p.FirstColumn,p.FirstRow,p.LastColumn,p.LastRow]!=rect:return stop("wrong rectangle "+JSON.stringify(p))
	return true

func place_cameras(plan:Array)->bool:
	if not await select_feature("security camera",250):return false
	if not cursor.get("_repeatPlacement"):
		for down in [true,false]:
			var button:=InputEventJoypadButton.new()
			button.button_index=JOY_BUTTON_X
			button.pressed=down
			root.push_input(button,true)
			await frames(3)
	if not cursor.get("_repeatPlacement"):return stop("repeat cameras via controller X")
	for i in plan.size():
		var at:=Vector2i(int(plan[i][0]),int(plan[i][1]))
		if i==plan.size()-1:
			var review:int=(int(loader.ParkTurn/100)+1)*100+1
			if not await until(func():return loader.ParkTurn>=review,350,"one camera short"):return false
			if int(book().Secret)&1:return stop("premature security award")
			shot("02_short")
		if loader.ParkShadeAt(grid_at(at.x,at.y))<1:return stop("locked camera cell "+str(at))
		if not await world_tile(at):return false
		var data:=park_data()
		var placed:Array=data.Objects.filter(func(o):return o.TypeId==CAMERA_ITEM)
		var grid:=grid_at(at.x,at.y)
		print("WORLD_SECURITY_CAMERA ",i+1," ",at," count=",placed.size()," cash=",loader.ParkBalance," turn=",loader.ParkTurn)
		if placed.size()!=i+1 or not placed.any(func(o):return o.TopLeft.X==grid.x and o.TopLeft.Y==grid.y):
			return stop("camera "+str(i+1)+" at "+str(at))
	return await use(label_button(["Select","Sélection"]),"select")
