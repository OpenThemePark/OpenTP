# World, continuation of test_world_fantasy_volume, profile marathon77a.
# The static plan describes click coordinates only. Nothing writes to the
# park or wallet outside the game's own controls.
extends "res://tools/test_world_fantasy_volume.gd"

const AREA_ITEM:=4417
const AREA_TARGET:=212
var frozen:Dictionary
var planted:=0
var bought:=0
var proven_below:=false
var baseline:Dictionary

func park_data() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2:
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var layout:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(args[0]))
	var source:="user://saves/OpenTP/fantasy/New saveA.otpsave"
	if FileAccess.get_sha256(source)!=layout.sha256:
		print("FAIL wrong Fantasy A")
		quit(2)
		return
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not wallet(4,10,23,23,22): return
	baseline=book()
	if baseline.Global!=0 or baseline.Secret!=0: return stop("no global/secret awards yet")
	if not await resume_world("fantasy","A"): return
	frozen=park_data()
	if frozen.Paths.size()!=87 or frozen.Objects.size()!=6 or frozen.get("LandPurchases",[]).size()!=0 or loader.LandCellPrice!=100: return stop("six rides and the original Fantasy fence")
	print("AREA_BASE ",loader.ParkTurn," cash ",loader.ParkBalance," origin ",loader.ParkShadeOrigin," masks ",JSON.stringify(baseline))
	if not await fountain_research():return
	var selected:Dictionary={}
	for p in layout.plans:
		if quoted(p.rect):
			selected=p
			break
	if selected.is_empty():return stop("no valid west rectangle")
	if not await acquire(selected.rect,int(selected.cost)):return
	if not await fill_blocks(selected.groups):return
	if planted<AREA_TARGET:
		var extension:=[69,13,89,33]
		if not quoted(extension):return stop("east reserve unavailable")
		if not await acquire(extension,32400):return
		if not await fill_blocks(selected.extra):return
	if planted!=AREA_TARGET or not proven_below:return stop("insufficient usable cells "+str(planted))
	var expected:=baseline.duplicate()
	expected.Global=8.0
	if not await until(func():return loader.WorldKeys==5,360,"global area ticket"):return
	if book()!=expected or not wallet(5,11,23,23,22):return stop("credit exactly one global flag 8")
	print("AREA_CROSS ",loader.ParkTurn," fountains ",planted," cells ",98+9*planted," ",JSON.stringify(book()))
	shot("03_area")
	var recheck:int=loader.ParkTurn+210
	if not await until(func():return loader.ParkTurn>=recheck,700,"two additional checks"):return
	if not intact() or book()!=expected or loader.WorldTickets!=11:return stop("no duplicate award, original park intact")
	if not await save_checkpoint("C"):return
	if not await return_to_islands():return
	if book()!=expected:return stop("preserve global on return")
	if not await verify_space():return
	print("WORLD_AREA_OK ",JSON.stringify(book())," keys ",loader.WorldKeys," tickets ",loader.WorldTickets," placed ",planted," cost ",bought+planted*200)
	quit(0)

func fountain_research() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"):return false
	for i in 20:
		var board=park_data().VisitorState.Research.World
		var idx:=int(board.Selected[3])
		if idx<0:return stop("no pending features")
		if board.Pending[idx].ObjectId==AREA_ITEM:break
		if not await use(control("WorldNext3"),"next feature"):return false
	var selected=park_data().VisitorState.Research.World
	if selected.Pending[int(selected.Selected[3])].ObjectId!=AREA_ITEM:return stop("Fountain project")
	for i in [0,1,2,4,3]:
		var slider:HSlider=control("WorldEffort"+str(i))
		if not slider:return stop("World research allocation")
		var bounds:=slider.get_global_rect()
		await click(Vector2(bounds.end.x-1 if i==3 else bounds.position.x+1,bounds.get_center().y))
	var live=park_data().VisitorState.Research.World
	if live.Effort!=[0.0,0.0,0.0,100.0,0.0]:return stop("100 percent Features")
	print("AREA_PROJECT ",JSON.stringify(live.Pending[int(live.Selected[3])])," ",live.Effort)
	shot("01_research")
	if not await use(control("ResearchDone"),"research done"):return false
	if not await until(func():return park_visitors.ResearchDone(AREA_ITEM),9500,"research Fountain 4417"):return false
	print("AREA_READY ",loader.ParkTurn," cash ",loader.ParkBalance)
	return book()==baseline or stop("unexpected ticket while researching")

func grid_at(x:int,y:int)->Vector2i:
	return loader.ParkShadeOrigin+Vector2i(y,x)

func quoted(rect:Array) -> bool:
	var a:=grid_at(int(rect[0]),int(rect[1]))
	var b:=grid_at(int(rect[2]),int(rect[3]))
	var accepted:bool=loader.CanBuyLand(a,b)
	print("AREA_QUOTE ",rect," ",accepted," tiles ",loader.LandRectangle(a,b).size())
	return accepted

func acquire(rect:Array,cost:int) -> bool:
	if loader.ParkBalance<cost+200*(AREA_TARGET-planted):return stop("funds for the entire transaction")
	var prior:int=park_data().get("LandPurchases",[]).size()
	if not await select_feature("land",100):return false
	# Both cells of each cursor snap to its odd anchor. Keep the west
	# boundary click one cell away from the screen edge at x=1.
	if not await world_tile(Vector2i(int(rect[0])+1,int(rect[1]))):return false
	if not await world_tile(Vector2i(int(rect[2]),int(rect[3]))):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var purchases=park_data().get("LandPurchases",[])
	print("AREA_PURCHASE ",JSON.stringify(purchases)," cash ",loader.ParkBalance," expected price ",cost)
	if purchases.size()!=prior+1:return stop("UI confirmed a new purchase")
	var p=purchases[-1]
	if [int(p.FirstColumn),int(p.FirstRow),int(p.LastColumn),int(p.LastRow)]!=[int(rect[0]),int(rect[1]),int(rect[2]),int(rect[3])]:return stop("saved rectangle matches quote")
	bought+=cost
	shot("02_land_"+str(prior))
	return intact()

func select_feature(want:String,cost:int) -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return false
	if not await use(control("Features"),"features"):return false
	await frames(8)
	var trees=root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1:return stop("features tree")
	var tree:Tree=trees[0]
	var selected:TreeItem
	for row in tree.get_root().get_children():
		var title:String=row.get_text(0).to_lower()
		print("AREA_OFFER ",title," ",row.get_text(1))
		if want in title and row.get_text(1).replace(",","").to_int()==cost:selected=row
	if not selected:return stop(want+" "+str(cost))
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1:return stop("one place control")
	return await use(buy[0],want)

func intact() -> bool:
	var state:=park_data()
	if state.Paths!=frozen.Paths:return stop("original paths changed")
	var old=state.Objects.filter(func(o):return o.TypeId!=AREA_ITEM)
	if old!=frozen.Objects:return stop("original ride, queue or exit changed")
	if state.VisitorState.Rides.size()!=frozen.VisitorState.Rides.size():return stop("ride controllers changed")
	for r in frozen.VisitorState.Rides:
		if not state.VisitorState.Rides.any(func(v):return v.TypeId==r.TypeId and v.Ride.Id==r.Ride.Id):return stop("missing original controller")
	planted=state.Objects.size()-old.size()
	print("AREA_PROGRESS ",loader.ParkTurn," count ",planted," cells ",98+9*planted," cash ",loader.ParkBalance," keys ",loader.WorldKeys)
	return true

func below_limit() -> bool:
	if not intact() or planted!=211:return stop("211 before last placement")
	var next_review:int=(int(loader.ParkTurn/100)+1)*100+1
	if not await until(func():return loader.ParkTurn>=next_review,350,"1997 review"):return false
	if book()!=baseline or loader.WorldKeys!=4:return stop("no global at 1997")
	print("AREA_BELOW ",loader.ParkTurn," ",planted," ",JSON.stringify(book()))
	proven_below=true
	return true

func frame_block(mid:Vector2):
	var cam:=root.get_camera_3d()
	var dx:float=mid.x-cam.global_position.x/10.0
	var dy:float=mid.y+cam.global_position.z/10.0-6
	if absf(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
	if absf(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))

func fill_blocks(groups:Array) -> bool:
	if not await select_feature("fountain",200):return false
	if not cursor.get("_repeatPlacement"):
		for down in [true,false]:
			var button:=InputEventJoypadButton.new()
			button.button_index=JOY_BUTTON_X
			button.pressed=down
			root.push_input(button,true)
			await frames(3)
	if not cursor.get("_repeatPlacement"):return stop("repeat placement via controller X")
	for group in groups:
		var mid:=Vector2.ZERO
		for coord in group:mid+=Vector2(coord[0],coord[1])
		await frame_block(mid/group.size())
		var pending:=0
		for coord in group:
			var x:=int(coord[0])
			var y:=int(coord[1])
			var grid:=grid_at(x,y)
			if loader.ParkShadeAt(grid)<1:continue
			var screen:=root.get_camera_3d().unproject_position(loader.MapTileCentre(grid))
			if not Rect2(70,80,1780,850).has_point(screen):continue
			if planted+pending>=211:
				if not intact():return false
				pending=0
				if planted==211 and not proven_below:
					if not await below_limit():return false
				if planted>=AREA_TARGET:break
			await click(screen)
			pending+=1
			if not cursor.get("_repeatPlacement"):return stop("repeat still active")
		if not intact():return false
		if planted==AREA_TARGET:break
	return await use(label_button(["Select","Sélection"]),"select")
