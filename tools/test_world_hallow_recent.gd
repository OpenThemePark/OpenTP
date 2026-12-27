# World, Halloween branch of the shared wallet. Input only, including
# construction, prices, mystery reveal, saves and reloads. No debug grants.
extends "res://tools/test_world_jungle_recent.gd"

const WEST_RIDES:=[
	[2120,2500,5,"Thrill Grill",8],
	[2140,1500,11,"Pumpkin Castle",14],
]
const SPIDER:=[2102,2750,17,"Spooky Spider",20]
const HALLOW_DIR:="user://saves/OpenTP/hallow/"
var with_spider:=false

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["play","thrifty","build","continue","cold"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var stage:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	var original:Dictionary=book()
	var cold:=stage=="cold"
	if int(original.Hallow)!=(55 if cold else 23) or (int(original.Global)&8)==0 or loader.WorldKeys<5:
		return stop("shared wallet with expected Halloween flags")
	var slot:="R" if cold else ("Q" if stage=="continue" else "O")
	if not await resume_world("hallow",slot):return
	if book()!=original:return stop("no wallet change loading Halloween "+slot)
	print("HALLOW_START ",slot," ",JSON.stringify(original)," cash=",loader.ParkBalance," turn=",loader.ParkTurn)
	pre_award=original.duplicate(true)
	if slot=="O":
		with_spider=stage!="thrifty"
		if not await build_west():return
		if not await save_checkpoint("Q"):return
		if stage=="build":
			print("HALLOW_RECENT_BUILD_OK ",loader.ParkTurn," ",JSON.stringify(book()))
			quit(1 if failed else 0)
			return
	else:
		var disk=JSON.parse_string(FileAccess.get_file_as_string(HALLOW_DIR+"New save"+slot+".otpsave"))
		with_spider=disk.Objects.any(func(o):return o.TypeId==2102)
		if not verify_west(disk):return
		var live:=read_jungle()
		if live.Objects!=disk.Objects or live.Paths!=disk.Paths or live.VisitorState.WorldAdmissions<disk.VisitorState.WorldAdmissions:
			return stop("preserve layout and admissions at restart")
		if cold:
			if recent_window(disk.VisitorState)<=350:return stop("recorded winning window in R")
			if not await no_duplicate(original):return
			print("HALLOW_RECENT_COLD_OK ",loader.ParkTurn," ",JSON.stringify(book()))
			quit(1 if failed else 0)
			return
	if not await wait_hallow():return
	var earned:Dictionary=book()
	if not await save_checkpoint("R"):return
	if not await no_duplicate(earned):return
	print("HALLOW_RECENT_OK ",JSON.stringify(earned)," peak=",high_water," review=",high_turn)
	quit(1 if failed else 0)

func build_west()->bool:
	var start:=read_jungle()
	if start.Objects.size()!=9 or start.VisitorState.Rides.size()!=9 or start.VisitorState.WorldAdmissions<422:
		return stop("nine working controllers in Halloween O")
	for item in WEST_RIDES:
		if not park_visitors.ResearchDone(item[0]):return stop("existing research "+str(item[0]))
	if not await admission_free():return false
	if not await paid_rides(9):return false
	if not await use(label_button(["Path","Chemin"]),"western street"):return false
	for p in [Vector2i(8,24),Vector2i(8,7),Vector2i(8,7),Vector2i(4,7),Vector2i(8,7),Vector2i(20,7)]:
		if not await world_tile(p):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var paths=read_jungle().Paths
	for x in range(4,21):
		if not paths.any(func(p):return p.Y==x and p.X==11):return stop("missing cross street "+str(x))
	for y in range(7,25):
		if not paths.any(func(p):return p.Y==8 and p.X==y+4):return stop("missing connector "+str(y))
	shot("01_branch")
	for item in WEST_RIDES:
		if not await north_ride(item):return false
	if with_spider:
		# The inherited action selects the unique three-ticket mystery in
		# the current catalogue. In Halloween this is Spooky Spider.
		if loader.WorldTickets<3:return stop("three tickets required for Spooky Spider")
		if not await reveal_eruption():return false
		pre_award.Spent+=3.0
		if book()!=pre_award:return stop("only three tickets spent on Spooky Spider")
		if not await north_ride(SPIDER):return false
	if not await paid_rides(12 if with_spider else 11):return false
	if not await staff_at("Mechanic",Vector2i(8,NORTH),true):return false
	var complete:=read_jungle()
	for o in start.Objects:
		if not complete.Objects.any(func(v):return v.TypeId==o.TypeId and v.TopLeft==o.TopLeft and v.Queue==o.Queue):
			return stop("retain original ride "+str(o.TypeId))
	for p in start.Paths:
		if not complete.Paths.has(p):return stop("retain original paths")
	if not verify_west(complete):return false
	shot("02_connected")
	return book()==pre_award or stop("unexpected ticket while building")

func verify_west(data:Dictionary)->bool:
	var n:=12 if with_spider else 11
	if data.Account.AdmissionFee!=0 or data.Objects.size()!=n or data.VisitorState.Rides.size()!=n:
		return stop("free gate and complete Halloween layout")
	if not data.VisitorState.Rides.all(func(r):return r.Ride.Price!=null and r.Ride.Price>=100):
		return stop("all ride fares preserved")
	for item in (WEST_RIDES+[SPIDER] if with_spider else WEST_RIDES):
		var objects=data.Objects.filter(func(o):return o.TypeId==item[0])
		if objects.size()!=1 or objects[0].QueueOpen or objects[0].Queue.size()<2 or not objects[0].Exit:
			return stop("queue and exit connected "+str(item[0]))
	print("HALLOW_READY ",data.Turn," fares=",n," score=",park_visitors.Score," admissions=",data.VisitorState.WorldAdmissions," delta=",recent_window(data.VisitorState))
	return true

func no_duplicate(expected:Dictionary)->bool:
	var until_turn:int=loader.ParkTurn+210
	if not await until(func():return loader.ParkTurn>=until_turn,650,"two later reviews"):return false
	if book()!=expected:return stop("no repeated review payment")
	if not verify_west(read_jungle()):return false
	shot("04_checked")
	return true

# tp.exe 004d7b40 and 004d4dc6..004d4e18. Observe every review, even
# between two monthly closes. The latest minus six closes is index -7.
func wait_hallow()->bool:
	var deadline:int=loader.ParkTurn+8400
	var before:int=loader.WorldTickets
	var turn:=-1
	while loader.ParkTurn<deadline and Time.get_ticks_msec()<490000:
		await frames(1)
		if loader.ParkTurn==turn:continue
		turn=loader.ParkTurn
		var changed:bool=loader.WorldTickets!=before
		if turn%100!=0:
			if changed:return stop("ticket outside hundred-turn review")
			continue
		var data:=read_jungle()
		var v=data.VisitorState
		var delta:=recent_window(v)
		if delta>high_water:
			high_water=delta
			high_turn=turn
		if v.Arrival.LastDeparture!=last_departure or turn%500==0 or changed:
			last_departure=int(v.Arrival.LastDeparture)
			var contacts=v.Rides.map(func(r):return [int(r.TypeId),int(r.Status),r.Ride.Queue.size(),int(r.Ride.Customers),int(r.Ride.Takings)])
			print("HALLOW_WINDOW ",turn," admissions ",v.WorldAdmissions," delta ",delta," peak ",high_water," months ",v.WorldAdmissionMonths.slice(-7)," score ",park_visitors.Score," transport ",v.Arrival," cash ",data.Account.Balance," rides ",contacts)
		if changed:
			var expected:=pre_award.duplicate(true)
			expected.Hallow=55.0
			if loader.WorldTickets!=before+1 or book()!=expected or delta<=350 or turn*3750<7*30*86400:
				return stop("one ticket only above 350 after six months")
			print("HALLOW_REVIEW ",turn," admissions ",v.WorldAdmissions," earlier ",v.WorldAdmissionMonths[-7]," delta ",delta," profile ",JSON.stringify(book()))
			shot("03_recent")
			return true
		if delta>350 and turn*3750>=7*30*86400:return stop("eligible review without a ticket")
	survey()
	return stop("window peak "+str(high_water)+" at T"+str(high_turn))

# Reopening the catalogue keeps the previous selection in view. A mystery
# can then be above the header. Scroll up with the pointer inside the tree.
func scroll_to_challenge(tree:Tree,selected:TreeItem):
	for step in 48:
		var rect:=tree.get_item_area_rect(selected,0)
		if rect.position.y>=rect.size.y:break
		var point:=tree.get_global_rect().get_center()
		var move:=InputEventMouseMotion.new()
		move.position=point
		root.push_input(move,true)
		var before:=tree.get_scroll()
		for down in [true,false]:
			var wheel:=InputEventMouseButton.new()
			wheel.button_index=MOUSE_BUTTON_WHEEL_UP
			wheel.position=point
			wheel.pressed=down
			root.push_input(wheel,true)
			await frames(2)
		if tree.get_scroll()==before:break
	await super.scroll_to_challenge(tree,selected)
