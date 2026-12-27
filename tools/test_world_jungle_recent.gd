# W04. Load Jungle D under the current common wallet. Q is a genuine
# pre-award checkpoint, R is saved only after the native bit 32 is observed.
extends "res://tools/test_world_crowd.gd"

const NORTH:=7
const NEW_RIDES:=[
	[1112,2500,74,"Eruption",77],
	[1140,2000,84,"The Hot Pot",87],
	[1110,3250,79,"Inca Totem",81],
]
var pre_award:Dictionary
var high_water:=-1
var high_turn:=-1
var last_departure:=-1
var paid_types:={}

func read_jungle() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["build","play","continue","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	var stage:=args[0]
	if loader.WorldKeys<5 or (int(original.Global)&8)==0:return stop("full profile after Fantasy area ticket")
	if stage=="cold":
		if int(original.Jungle)!=55:return stop("previous Jungle award")
		if not await resume_world("jungle","R"):return
		if not await check_reloaded(original,true):return
		print("JUNGLE_RECENT_COLD_OK ",loader.ParkTurn," ",JSON.stringify(original))
		quit(0)
		return
	if original.Jungle!=23:return stop("Jungle 23 before recent admissions")
	if not await resume_world("jungle","Q" if stage=="continue" else "D"):return
	if stage!="continue":
		if not await expand_jungle(original):return
		if not await save_checkpoint("Q"):return
		if stage=="build":
			if not await return_to_islands():return
			if pre_award!=book():return stop("profile after construction")
			print("JUNGLE_RECENT_BUILD_OK ",JSON.stringify(book()))
			quit(0)
			return
	else:
		pre_award=book()
		if not await check_reloaded(pre_award,false):return
	if not await observe_window():return
	var earned:Dictionary=book()
	if not await save_checkpoint("R"):return
	if not await return_to_islands():return
	if book()!=earned:return stop("profile after returning to lobby")
	if not await resume_world("jungle","R"):return
	if not await check_reloaded(earned,true):return
	print("JUNGLE_RECENT_OK ",JSON.stringify(earned)," peak ",high_water," review ",high_turn)
	quit(0)

func expand_jungle(original:Dictionary) -> bool:
	var start:=read_jungle()
	if start.Objects.size()!=8 or start.VisitorState.Rides.size()!=8 or start.VisitorState.WorldAdmissions<188:return stop("eight working rides in D")
	if not await admission_free():return false
	if not await paid_rides(8):return false
	# All traffic uses a continuous north-east branch of the original path.
	if not await use(label_button(["Path","Chemin"]),"new branch"):return false
	for pt in [Vector2i(71,ROAD),Vector2i(71,NORTH),Vector2i(71,NORTH),Vector2i(87,NORTH)]:
		if not await world_tile(pt):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var paths=read_jungle().Paths
	for x in range(71,88):
		if not paths.any(func(p):return int(p.Y)==x+loader.ParkShadeOrigin.y and int(p.X)==NORTH+loader.ParkShadeOrigin.x):return stop("missing cross street "+str(x))
	for y in range(NORTH,ROAD+1):
		if not paths.any(func(p):return int(p.Y)==71+loader.ParkShadeOrigin.y and int(p.X)==y+loader.ParkShadeOrigin.x):return stop("missing link "+str(y))
	shot("01_branch")
	if loader.WorldTickets<3:return stop("three tickets for Eruption")
	if not await reveal_eruption():return false
	pre_award=original.duplicate()
	pre_award.Spent=original.Spent+3.0
	if book()!=pre_award:return stop("only three mystery tickets spent")
	for item in NEW_RIDES:
		# Group 3 and then 4 open as the six researchers finish lower groups.
		# Leave the active base project running instead of skipping requirements.
		if item[0] in [1140,1110]:
			var deadline:int=loader.ParkTurn+5600
			while not park_visitors.ResearchDone(item[0]) and loader.ParkTurn<deadline:
				await frames(32)
			if not park_visitors.ResearchDone(item[0]):return stop("research "+str(item[0]))
		if not await north_ride(item):return false
		if item[0]==1112:
			if not await staff_at("Mechanic",Vector2i(79,NORTH),true):return false
	if not await paid_rides(11):return false
	var complete:=read_jungle()
	if complete.Objects.size()!=11 or complete.VisitorState.Rides.size()!=11:return stop("eleven independent working ride controllers")
	for o in start.Objects:
		if not complete.Objects.any(func(item):return item.TypeId==o.TypeId and item.TopLeft==o.TopLeft and item.Queue==o.Queue):return stop("original ride and queue retained "+str(o.TypeId))
	for p in start.Paths:
		if not complete.Paths.has(p):return stop("original path retained "+str(p))
	if book()!=pre_award:return stop("no early ticket")
	survey()
	shot("02_connected")
	return true

func admission_free() -> bool:
	if not await use(control("giz_park"),"park"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"gates"):return false
	var price:SpinBox=control("Price")
	if not price or not await use(price.get_line_edit(),"admission"):return stop("gate price")
	await key(KEY_HOME)
	for i in 3:await key(KEY_DELETE)
	await key(KEY_0,48)
	await key(KEY_ENTER)
	if price.value!=0:return stop("free gate")
	await key(KEY_ESCAPE)
	return park_visitors.GatesOpen or stop("gate still open")

func paid_rides(count:int) -> bool:
	for centre in [Vector2i(49,30),Vector2i(55,30),Vector2i(43,30),Vector2i(37,30)]:
		if not await world_tile(centre):return false
		await frames(12)
		if control("Ride"):break
	for i in count:
		var dialog=control("Ride")
		if not dialog:return stop("ride pricing "+str(i))
		var slider:HSlider=dialog.find_child("Price",true,false)
		if not slider:return stop("ride price control")
		if slider.value<100:
			var bounds:=slider.get_global_rect()
			await click(Vector2(bounds.end.x-2,bounds.get_center().y))
		if slider.value<100:return stop("paid ride "+str(i))
		if i<count-1 and not await use(dialog.find_child("next",true,false),"next ride"):return false
	if not await use(control("Done"),"done"):return false
	var rides=read_jungle().VisitorState.Rides
	print("JUNGLE_FARES ",rides.map(func(r):return [r.TypeId,r.Ride.Price,r.Status]))
	return rides.size()==count and rides.all(func(r):return r.Ride.Price!=null and r.Ride.Price>=100) or stop("fares of all connected rides")

func reveal_eruption() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return false
	await frames(8)
	var trees=root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1:return stop("one catalogue for Eruption")
	var tree:Tree=trees[0]
	var selected:TreeItem
	for row in tree.get_root().get_children():
		if row.get_text(1)=="3 tickets":selected=row
	if not selected:return stop("unrevealed 3-ticket ride")
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	if not await use(control("RevealRide"),"reveal Eruption"):return false
	await frames(8)
	await key(KEY_ESCAPE)
	return true

func north_ride(item:Array) -> bool:
	var id:=int(item[0])
	var x:=int(item[2])
	wanted_title=item[3]
	if not await offer(item[1],false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy "+str(id)):return stop("purchase")
	if not await world_tile(Vector2i(x,16)):return false
	await frames(8)
	var placed=read_jungle().Objects.filter(func(o):return o.TypeId==id)
	print("JUNGLE_PLACED ",id," ",placed)
	if placed.size()!=1 or placed[0].Queue.is_empty():return stop("built ride "+str(id))
	var qx:=int(placed[0].Queue[0].Y)-int(loader.ParkShadeOrigin.y)
	for row in [NORTH+1,NORTH]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(qx,row)):return false
	if cursor.get("_tool")==6:
		var end:Vector2i=cursor.ExitPathEnd()-loader.ParkShadeOrigin
		for point in [Vector2i(item[4],end.x),Vector2i(item[4],NORTH)]:
			if cursor.get("_tool")==6 and not await world_tile(point):return false
	await frames(12)
	var live=read_jungle().VisitorState.Rides.filter(func(r):return r.TypeId==id)
	print("JUNGLE_CONNECTED ",id," tool ",cursor.get("_tool")," controllers ",live.size()," score ",park_visitors.Score," turn ",loader.ParkTurn)
	if cursor.get("_tool")!=0 or live.size()!=1:return stop("real queue and exit "+str(id))
	return true

# A score increase is not evidence that a guest could actually buy a ride.
func paid_additions(v:Dictionary) -> bool:
	for item in NEW_RIDES:
		var id:=int(item[0])
		var entries=v.Rides.filter(func(r):return int(r.TypeId)==id)
		if entries.size()!=1:return false
		var r=entries[0].Ride
		if r.Customers>0 and r.Takings>0:
			if not paid_types.has(id):print("JUNGLE_PAID ",loader.ParkTurn," id ",id," customers ",r.Customers," receipts ",r.Takings)
			paid_types[id]=true
	return paid_types.size()==NEW_RIDES.size()

func recent_window(v:Dictionary) -> int:
	var totals=v.get("WorldAdmissionMonths",[])
	return int(v.WorldAdmissions-totals[-7]) if totals.size()>=7 else -1

func observe_window() -> bool:
	var deadline:int=loader.ParkTurn+13000
	var start:int=loader.WorldAdmissions
	var before:int=loader.WorldTickets
	var turn:=-1
	while loader.ParkTurn<deadline and Time.get_ticks_msec()<505000:
		await frames(1)
		if loader.ParkTurn==turn:continue
		turn=loader.ParkTurn
		var changed:bool=loader.WorldTickets!=before
		if turn%100!=0:
			if changed:return stop("award outside hundred-turn review")
			continue
		var state:=read_jungle()
		var v=state.VisitorState
		var delta:=recent_window(v)
		var charges:=paid_additions(v)
		var contacts=v.Rides.map(func(r):return [int(r.TypeId),int(r.Status),r.Ride.Queue.size(),int(r.Ride.Customers)])
		if delta>high_water:
			high_water=delta
			high_turn=turn
		if v.Arrival.LastDeparture!=last_departure or turn%500==0 or changed:
			last_departure=int(v.Arrival.LastDeparture)
			print("JUNGLE_WINDOW ",turn," admissions ",v.WorldAdmissions," delta ",delta," peak ",high_water," months ",v.WorldAdmissionMonths.slice(-7)," score ",park_visitors.Score," vehicle ",v.Arrival," rides ",contacts," cash ",state.Account.Balance)
		if changed:
			var expected:=pre_award.duplicate()
			expected.Jungle=55.0
			if loader.WorldTickets!=before+1 or book()!=expected or delta<=350 or turn*3750<7*30*86400:return stop("unique ticket for strict >350 after six months")
			if not charges:return stop("one or more new rides without a paid customer "+str(paid_types.keys()))
			print("JUNGLE_REVIEW ",turn," admissions ",v.WorldAdmissions," old ",v.WorldAdmissionMonths[-7]," delta ",delta," gained ",loader.WorldAdmissions-start," wallet ",JSON.stringify(book()))
			shot("03_recent")
			return true
		if delta>350 and turn*3750>=7*30*86400:return stop("eligible review without a ticket")
	survey()
	return stop("window peak "+str(high_water)+" at T"+str(high_turn))

func check_reloaded(expected:Dictionary,won:bool) -> bool:
	var now:=read_jungle()
	if now.Objects.size()!=11 or now.VisitorState.Rides.size()!=11 or book()!=expected:return stop("reload rides and wallet")
	if not won:return true
	if not paid_additions(now.VisitorState):return stop("cash register evidence lost on reload")
	var review:int=loader.ParkTurn+210
	if not await until(func():return loader.ParkTurn>=review,670,"two later scans"):return false
	if book()!=expected:return stop("no double award on reload")
	shot("04_restored")
	return true
