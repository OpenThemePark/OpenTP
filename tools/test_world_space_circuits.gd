# Space. Coasters each contribute independently (World 004c830e..004c8391).
# The score is observed, never forced. Only a paid review and a cold load prove a ticket.
extends "res://tools/test_world_space_growth.gd"

# Cursor x, y, arrival road row, footprint depth behind the station, street strokes.
const CIRCUITS:=[
 [20,39,33,4,[[25,32,25,33],[25,33,20,33]]],
 [20,51,44,5,[[24,33,24,44],[24,44,20,44]]],
 [36,49,44,3,[[40,33,40,35],[40,35,29,35],[29,35,29,44],[29,44,37,44]]],
 [60,20,15,3,[[59,24,68,24],[68,24,68,15],[68,15,60,15]]]
]
var latest_peak:=-1
func circuit_steps(height:int)->Array:
	return [[6,0],[6,height],[2,height],[-2,height],[-5,height]]
func sample_space(reason:String):
	super.sample_space(reason)
	var data=state()
	var v=data.VisitorState
	var n:=window_size(v)
	latest_peak=maxi(latest_peak,n)
	var mask:=int(loader.WorldLocalTickets)
	if reason.begins_with("award "):
		var fresh:=reason.get_slice(" ",1).to_int()
		if (fresh&1)!=0 and v.WorldAdmissions<=3000:bad_review="strict 3000 admissions"
		if (fresh&32)!=0 and (n<=500 or loader.ParkTurn*3750<7*30*86400):bad_review="strict 500 admissions over six months"
	print("SPACE_FLOW ",loader.ParkTurn," mask ",mask," admitted ",v.WorldAdmissions," recent ",n," recent_peak ",latest_peak,
		" total ",v.Visitors.People.size()," score ",park_visitors.Score," depart ",v.Arrival.LastDeparture," queue ",v.Rides.map(func(r):return [int(r.TypeId),int(r.Status),r.Ride.Queue.size(),int(r.Ride.Customers)]))

func window_size(v:Dictionary)->int:
	var months=v.get("WorldAdmissionMonths",[])
	return int(v.WorldAdmissions-months[-7]) if months.size()>=7 else -1

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=4 or args[0] not in ["west","pair","trio","all","watch","clients","cold"]:
		quit(2)
		return
	var stage:=args[0]
	var slot:=args[1]
	var dest:=args[2]
	var file:="user://saves/OpenTP/space/New save"+slot+".otpsave"
	out=args[-1]
	player="OpenTP"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	start_book=book().duplicate(true)
	if loader.WorldKeys<5:return stop("Space earned")
	if not await resume_world("space",slot):return
	var disk=JSON.parse_string(FileAccess.get_file_as_string(file))
	var live=state()
	if not park_visitors.GatesOpen or book()!=start_book or disk.Objects!=live.Objects or disk.Paths!=live.Paths or live.VisitorState.WorldAdmissions<disk.VisitorState.WorldAdmissions:
		return stop("open Space, preserved layout, admissions and profile")
	if not live.Objects.any(func(o):return o.TypeId==3112 and o.Exit!=null and o.Exit.X==34 and o.Exit.Y==50):
		return stop("the corrected east-facing Rock 'n Roll exit is required")
	seen_mask=int(loader.WorldLocalTickets)
	previous_wallet=int(loader.WorldTickets)
	sample_space("start")
	if (seen_mask&2)==0:return stop("population ticket expected on the source profile")
	var total:=count_circuits(live)
	for i in total:
		if i>=CIRCUITS.size() or not check_circuit(live,i,false):return stop("existing circuit "+str(i))
	var target:int={"west":1,"pair":2,"trio":3,"all":4,"clients":total,"watch":total,"cold":total}[stage]
	if stage=="cold":
		if (seen_mask&32)==0:return stop("recent ticket on disk")
		var review:int=loader.ParkTurn+210
		if not await until(func():return loader.ParkTurn>=review,1500,"two reviews after reload"):return
		if start_book!=book():return stop("cold review without new award")
	else:
		if stage=="clients" and not await verify_clients(disk):return
		if stage not in ["watch","clients"] and target<=total:return stop("new circuit needed")
		for i in range(total,target):
			if not await add_circuit(i):return
			sample_space("circuit "+str(i+1))
		if stage=="watch" and not await watch_recent():return
	if not bad_review.is_empty():return stop(bad_review)
	var expected:=start_book.duplicate(true)
	expected.Space=float(seen_mask)
	if expected!=book():return stop("only new Space tickets")
	var final_data=state()
	if count_circuits(final_data)!=target or not disk.Paths.all(func(t):return t in final_data.Paths):
		return stop("circuit total and original streets")
	for old in disk.Objects:
		if old not in final_data.Objects:return stop("existing structures")
	for i in target:
		if not check_circuit(final_data,i,false):return stop("circuit preserved "+str(i))
	sample_space("finish")
	if stage!="cold":
		if not await save_checkpoint(dest):return
		if expected!=book():return stop("profile preserved while saving")
	shot("space_circuits_"+stage)
	print("SPACE_PASS ",stage," ",slot," -> ",dest," ",JSON.stringify(book())," tracks ",target," recent_peak ",latest_peak," recent_ticket ",(seen_mask&32)!=0)
	quit(1 if failed else 0)

func count_circuits(d:Dictionary)->int:
	return d.Objects.filter(func(o):return o.TypeId==3190).size()

func station_at(d:Dictionary,x:int,y:int)->Array:
	return d.Objects.filter(func(o):return o.TypeId==3190 and o.TopLeft.X==y-1+loader.ParkShadeOrigin.x and o.TopLeft.Y==x-1+loader.ParkShadeOrigin.y)

func seat_of(d:Dictionary,x:int,y:int)->Array:
	return d.VisitorState.Rides.filter(func(r):return r.TypeId==3190 and r.Entrance.X==x and r.Entrance.Y==y-1)

func has_road(d:Dictionary,x:int,y:int)->bool:
	return d.Paths.any(func(p):return p.X==y+loader.ParkShadeOrigin.x and p.Y==x+loader.ParkShadeOrigin.y)

func check_circuit(d:Dictionary,index:int,newly_open:bool)->bool:
	var plan:Array=CIRCUITS[index]
	var x:int=plan[0]
	var y:int=plan[1]
	var street:int=plan[2]
	var found:=station_at(d,x,y)
	var seats:=seat_of(d,x,y)
	print("SPACE_ACCESS ",index," tool ",cursor.get("_tool")," station ",found," controllers ",seats.map(func(r):return [r.Entrance,r.Path,r.Status,r.Train!=null,r.Ride.Price,r.Ride.Customers,r.Ride.Takings]))
	if found.size()!=1 or seats.size()!=1:return false
	var o=found[0]
	var r=seats[0]
	if not o.Track or not o.Track.Closed or o.QueueOpen or o.Queue.size()!=y-2-street:return false
	if not o.Exit or o.Exit.X!=y-1+loader.ParkShadeOrigin.x or o.Exit.Y!=x+1+loader.ParkShadeOrigin.y:return false
	for j in o.Queue.size():
		if o.Queue[j].X!=y-2-j+loader.ParkShadeOrigin.x or o.Queue[j].Y!=x+loader.ParkShadeOrigin.y:return false
	if not has_road(d,x,street):return false
	if not r.Train or r.Path.X!=x or r.Path.Y!=street or (newly_open and r.Status!=0):return false
	for row in range(street,y-1):
		if not has_road(d,x+1,row):return false
	return true

func new_streets(lines:Array)->bool:
	if not await use(label_button(["Path","Chemin"]),"link circuit to park"):return false
	for line in lines:
		var data=state()
		if not has_road(data,line[0],line[1]):return stop("start road "+str(line))
		var a:=Vector2i(line[0],line[1])
		var b:=Vector2i(line[2],line[3])
		var step:=(b-a).sign()
		var p:=a
		# Do not repurchase a street from an earlier expansion.
		while p!=b and has_road(data,p.x+step.x,p.y+step.y):p+=step
		if p==b:continue
		if not await world_tile(p) or not await world_tile(b):return false
		await frames(4)
		data=state()
		while p!=b:
			p+=step
			if not has_road(data,p.x,p.y):return stop("continuous street at "+str(p))
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	return true

func add_circuit(index:int)->bool:
	var plan:Array=CIRCUITS[index]
	var x:int=plan[0]
	var y:int=plan[1]
	var street:int=plan[2]
	if not await new_streets(plan[4]):return false
	await frame_block(Vector2(x,y))
	wanted_title="Escape Velocity"
	if not await offer(12500,false):return false
	wanted_title=""
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy Escape Velocity"):return stop("Escape Velocity catalogue")
	if not await world_tile(Vector2i(x,y)):return false
	await frames(6)
	var draft=root.find_child("CoasterBuilder",true,false)
	var station:=station_at(state(),x,y)
	print("SPACE_DRAFT ",index," ",station," editor ",draft," balance ",loader.ParkBalance)
	if not draft or station.size()!=1 or station[0].Queue.is_empty():return stop("3190 placement "+str(index))
	if draft.StartTile!=grid_at(x-5,y) or draft.EndTile!=grid_at(x+3,y):return stop("station direction "+str([draft.StartTile,draft.EndTile]))
	for spec in circuit_steps(plan[3]):
		var target:=Vector2i(x+spec[0],y+spec[1])
		var grid:=grid_at(target.x,target.y)
		var legal:Array=draft.ValidTiles()
		if grid not in legal:
			print("SPACE_BLOCKED ",target," grid ",grid," from ",draft.EndTile," legal ",legal)
			return stop("reachable pylon "+str(target))
		await frame_block(Vector2(target))
		var pos:=root.get_camera_3d().unproject_position(loader.MapTileCentre(grid))
		if not Rect2(205,105,1630,780).has_point(pos):return stop("visible pylon "+str([target,pos]))
		var n:=int(draft.PylonCount)
		await click(pos)
		if not is_instance_valid(draft) or draft.PylonCount!=n+1 or draft.EndTile!=grid or draft.LevelAt(n)!=0:
			return stop("single level-zero pylon at "+str(target))
	if not draft.CanLink():return stop("return span reaches start")
	shot("draft_"+str(index))
	await key(KEY_ENTER)
	await frames(6)
	var built:=station_at(state(),x,y)
	print("SPACE_CLOSED ",index," tool ",cursor.get("_tool")," balance ",loader.ParkBalance," station ",built)
	if built.size()!=1 or not built[0].Track or not built[0].Track.Closed:return stop("closed 3190 after Enter")
	await frame_block(Vector2(x,y-2))
	for row in [street+1,street]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(x,row)):return false
	if cursor.get("_tool")==6:
		var exit_end:Vector2i=cursor.ExitPathEnd()-loader.ParkShadeOrigin
		if exit_end!=Vector2i(y-2,x+1):return stop("3190 exit "+str(exit_end))
		if not await world_tile(Vector2i(x+1,street)):return false
	await frames(12)
	if not check_circuit(state(),index,true) or cursor.get("_tool")!=0:return stop("active train and connected doors "+str(index))
	shot("connected_"+str(index))
	return true

func watch_recent()->bool:
	var deadline:int=loader.ParkTurn+7300
	var last:=-1
	while loader.ParkTurn<deadline and Time.get_ticks_msec()<430000 and (seen_mask&32)==0:
		await frames(1)
		if not bad_review.is_empty():return stop(bad_review)
		if loader.ParkTurn==last or loader.ParkTurn%100!=0:continue
		last=loader.ParkTurn
		if last%500==0:sample_space("running")
		else:latest_peak=maxi(latest_peak,window_size(state().VisitorState))
	return true

func grid_at(x:int,y:int)->Vector2i:
	return loader.ParkShadeOrigin+Vector2i(y,x)

func frame_block(mid:Vector2):
	var cam:=root.get_camera_3d()
	var dx:float=mid.x-cam.global_position.x/10.0
	var dy:float=mid.y+cam.global_position.z/10.0-6
	if absf(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
	if absf(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))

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

# Independent of the six-month ticket. After a cold restart each of the
# four distinct stations must record a new customer, even when rides are free.
func verify_clients(disk:Dictionary)->bool:
	if count_circuits(disk)!=4:return stop("four saved Escape Velocity stations")
	var baseline:=[]
	for p in CIRCUITS:
		var old:=seat_of(disk,p[0],p[1])
		if old.size()!=1 or not old[0].Train:return stop("saved train for "+str(p))
		baseline.append(int(old[0].Ride.Customers))
	var deadline:int=loader.ParkTurn+5600
	var next:int=loader.ParkTurn
	while loader.ParkTurn<deadline and Time.get_ticks_msec()<470000:
		await frames(24)
		if not bad_review.is_empty():return stop(bad_review)
		if loader.ParkTurn<next:continue
		next=int(loader.ParkTurn)+120
		var d:Dictionary=state()
		var gained:=[]
		for i in CIRCUITS.size():
			var p:Array=CIRCUITS[i]
			var seats:=seat_of(d,p[0],p[1])
			if seats.size()!=1 or not seats[0].Train:return stop("live train for "+str(i))
			var delta:=int(seats[0].Ride.Customers)-int(baseline[i])
			if delta<0:return stop("preserved customer count "+str(i))
			gained.append(delta)
		print("SPACE_CLIENTS T",loader.ParkTurn," baseline=",baseline," gained=",gained)
		if gained.all(func(n):return n>0):return true
	return stop("at least one new customer on every reloaded train")
