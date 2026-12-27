# Optional twelfth attraction for a build including World Jungle circuits.
# Q may come from the parent test with just the three new non-track rides.
extends "res://tools/test_world_jungle_recent.gd"

const CIRCUIT:=[[39,19,4],[39,21,5],[29,21,10],[29,19,11],[31,19,12]]
var kart_paid:=false

func expand_jungle(original:Dictionary) -> bool:
	if not await super.expand_jungle(original):return false
	return await add_dino()

func add_dino() -> bool:
	var start:=read_jungle()
	if not park_visitors.ResearchDone(1150):return stop("complete Dino Karts research first")
	if not await use(label_button(["Path","Chemin"]),"western access"):return false
	for p in [Vector2i(31,24),Vector2i(28,24),Vector2i(28,24),Vector2i(28,15),Vector2i(28,15),Vector2i(35,15)]:
		if not await world_tile(p):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var access=read_jungle().Paths
	if not access.any(func(p):return int(p.Y)==35 and int(p.X)==19):return stop("western access missing")
	wanted_title="Dino Karts"
	if not await offer(6500,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Dino Karts"):return stop("Dino Karts purchase")
	if not await world_tile(Vector2i(34,19)):return false
	var draft=root.find_child("KartBuilder",true,false)
	if not draft or draft.LastSection!=Vector2i(35,19) or draft.SectionCount!=2:return stop("west station at zero degrees")
	for spec in CIRCUIT:
		var goal:=Vector2i(spec[0],spec[1])
		if not await world_tile(goal):return false
		print("JUNGLE_KART_STROKE ",goal," count ",draft.SectionCount," cost ",draft.Price)
		if draft.SectionCount!=spec[2] or draft.LastSection!=goal:return stop("kart stroke "+str(goal))
	if not draft.Complete or draft.Price!=10500:return stop("12 sections, station plus 10 external sections")
	shot("02_kart_preview")
	if not await use(control("TrackBuild"),"build closed Dino Karts"):return false
	if cursor.get("_tool")!=5:return stop("Dino queue")
	if not await world_tile(Vector2i(34,15)):return false
	if cursor.get("_tool")==6:
		if not await world_tile(Vector2i(35,15)):return false
	if cursor.get("_tool")!=0:return stop("Dino queue and exit")
	await frames(24)
	var state:=read_jungle()
	for p in start.Paths:
		if not state.Paths.has(p):return stop("no lost path after kart placement")
	if not valid_circuit(state):return false
	if not await paid_rides(12):return false
	shot("02_kart_built")
	return book()==pre_award or stop("unexpected award while building karts")

func valid_circuit(state:Dictionary) -> bool:
	var objects=state.Objects.filter(func(o):return o.TypeId==1150)
	var rides=state.VisitorState.Rides.filter(func(r):return r.TypeId==1150)
	if state.Objects.size()!=12 or state.VisitorState.Rides.size()!=12 or rides.size()!=1 or objects.size()!=1:return stop("twelve active controllers")
	var site=objects[0]
	if site.Angle!=0 or site.get("Circuit",[]).size()!=12 or site.Queue.size()!=2 or site.QueueOpen:return stop("closed kart on map")
	var pool=state.VisitorState.get("Bumpers")
	if not pool:return stop("no BUMP arena")
	var bindings=pool.Bindings.filter(func(b):return b.TypeId==1150 and b.VisitorRide==rides[0].Ride.Id)
	if bindings.size()!=1:return stop("ride and active arena")
	var arena=pool.World.Rides.filter(func(r):return r.Index==bindings[0].Index and r.Type==-4)
	if arena.size()!=1 or arena[0].Track.Path!=site.Circuit:return stop("circuit agrees with BUMP")
	print("JUNGLE_KART_OK ",loader.ParkTurn," sections ",site.Circuit.size()," score ",park_visitors.Score)
	return true

func paid_additions(v:Dictionary) -> bool:
	var live=v.Rides.filter(func(r):return r.TypeId==1150)
	if live.size()!=1:return false
	if live[0].Ride.Customers>0 and live[0].Ride.Takings>0:
		if not kart_paid:print("JUNGLE_PAID ",loader.ParkTurn," id 1150 customers ",live[0].Ride.Customers," receipts ",live[0].Ride.Takings)
		kart_paid=true
	return super.paid_additions(v) and kart_paid

func check_reloaded(expected:Dictionary,won:bool) -> bool:
	var now:=read_jungle()
	if book()!=expected:return stop("preserved wallet on reload")
	if not won and now.Objects.size()==11:return await add_dino()
	if not valid_circuit(now):return false
	if not won:return true
	if not paid_additions(now.VisitorState):return stop("paid customers on all additions after reload")
	var review:int=loader.ParkTurn+210
	if not await until(func():return loader.ParkTurn>=review,670,"two later scans"):return false
	return book()==expected or stop("no second award on reload")
