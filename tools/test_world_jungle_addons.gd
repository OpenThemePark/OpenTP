# Jungle W from test_world_water. Run with "buy" then "cold" on the same
# isolated profile. All changes go through UI events, including the save.
extends "res://tools/test_world_crowd.gd"

const JUNGLE_EXTRAS := [
	[1500,1150,750,Vector2i(34,19),Vector2i(37,19),2],
	[1501,1150,900,Vector2i(34,19),Vector2i(35,21),5],
	[1502,1160,750,Vector2i(82,27),Vector2i(84,21),6],
]

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["buy","cold","ready","remove"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	var cold := args[0] in ["cold","remove"]
	if not await resume_world("jungle","X" if cold else ("V" if args[0]=="ready" else "W")): return
	if cold:
		if not check_extras(3): return
		shot("90_cold")
		if args[0]=="remove" and not await inspect_removal():return
		print("WORLD_JUNGLE_EXTRAS_COLD_OK ",loader.ParkTurn)
		quit(0)
		return
	if not check_extras(0): return
	if args[0]=="buy":
		if not await research_extras(): return
		if not await save_checkpoint("V"):return
	else:
		for r in JUNGLE_EXTRAS:
			if not park_visitors.ResearchDone(r[0]):return stop("ready research")
	for i in JUNGLE_EXTRAS.size():
		if not await buy_extra(JUNGLE_EXTRAS[i],i): return
	if not await save_checkpoint("X"): return
	print("WORLD_JUNGLE_EXTRAS_OK ",loader.ParkTurn)
	quit(0)

func check_extras(count:int) -> bool:
	var state=JSON.parse_string(loader.CapturePark())
	if state.Objects.any(func(o):return int(o.TypeId) in [1500,1501,1502]):
		return stop("no independent Jungle track extra")
	for ride_id in [1150,1160]:
		var parents=state.Objects.filter(func(o):return o.TypeId==ride_id)
		if parents.size()!=1 or parents[0].get("Circuit",[]).size()!=(12 if ride_id==1150 else 52):
			return stop("original Jungle circuit "+str(ride_id))
		var expected := []
		for i in count:
			var r=JUNGLE_EXTRAS[i]
			if r[1]==ride_id: expected.append({"TypeId":float(r[0]),"Section":float(r[5])})
		var items=parents[0].get("TrackAddons",[])
		print("WORLD_ATTACHED ",ride_id," ",items)
		if items!=expected:return stop("Jungle track attachments "+str(expected))
		var length:int=parents[0].Circuit.size()-2
		var routes=loader.find_children("Circuit","Node3D",true,false).filter(func(node):return node.get_child_count()==length)
		if routes.size()!=1:return stop("one visible route per Jungle fixture "+str(ride_id))
		var hidden:=[]
		for extra in items:
			hidden.append(int(extra.Section))
			if extra.TypeId!=1500:hidden.append(int(extra.Section)+1)
		for j in length:
			if routes[0].get_child(j).visible==hidden.has(j+2):
				return stop("only the ordinary meshes replaced by an add-on must be hidden "+str([ride_id,j+2]))
		print("WORLD_REPLACED ",ride_id," ",hidden)
	return true

func research_extras() -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"research"):return false
	for c in [4,0]:
		var slider:HSlider=control("WorldEffort"+str(c))
		if not slider: return stop("World effort "+str(c))
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.end.x-1 if c==4 else rect.position.x+1,rect.get_center().y))
	for item in JUNGLE_EXTRAS:
		var id:int=item[0]
		if park_visitors.ResearchDone(id): continue
		var reached:=false
		for i in 64:
			var board=JSON.parse_string(loader.CapturePark()).VisitorState.Research.World
			var index:=int(board.Selected[4])
			if index<0: return stop("no eligible project")
			if board.Pending[index].ObjectId==id:
				reached=true
				break
			if not await use(control("WorldNext4"),"select "+str(id)):return false
		if not reached:return stop("unreachable track add-on "+str(id))
		shot(str(id)+"_research")
		if not await until(func():return park_visitors.ResearchDone(id),16000,"research "+str(id)):return false
		print("WORLD_EXTRA_DONE ",id," ",loader.ParkTurn)
	return await use(control("ResearchDone"),"leave research")

func check_wall_paths(expected:bool) -> bool:
	var state=JSON.parse_string(loader.CapturePark())
	for x in [36,37]:
		var tile:Vector2i=loader.ParkShadeOrigin+Vector2i(23,x)
		if state.Paths.any(func(t):return t.X==tile.x and t.Y==tile.y)!=expected:
			return stop("Jungle tunnel wall on ordinary path "+str([tile,expected]))
	print("WORLD_TRACK_WALL_PATHS ",expected)
	return true

func buy_extra(row:Array,index:int) -> bool:
	var paths:bool=row[0]==1501 and OS.get_environment("WORLD_ADDON_PATH")=="1"
	if paths:
		if not await use(label_button(["Path","Chemin"]),"lay test path"):return false
		for x in [36,37]:
			if not await world_tile(Vector2i(x,23)):return false
		if not await use(label_button(["Select","Sélection"]),"select"):return false
		if not check_wall_paths(true):return false
	var site:Vector2i=row[3]
	for shift in [Vector2i.ZERO,Vector2i.LEFT,Vector2i.RIGHT]:
		if not await world_tile(site+shift):return false
		await frames(8)
		if control("Ride"):break
	var buy:Button=control("RideAddon"+str(row[0]))
	if not buy or buy.disabled or not str(row[2]) in buy.text:return stop("offer "+str(row[0]))
	shot(str(row[0])+"_offer")
	if not await use(buy,"begin track attachment"):return false
	if not await extra_click(site,0):return false
	if not check_extras(index):return false
	if row[0]==1502:
		for y in [20,23,28,31]:
			var shades:=[]
			for x in range(84,90):shades.append(loader.ParkShadeAt(loader.ParkShadeOrigin+Vector2i(y,x)))
			print("WORLD_EXTRA_LAND ",y," ",shades)
	if not await extra_click(row[4],row[2]):return false
	if paths and not check_wall_paths(false):return false
	if not check_extras(index+1):return false
	await frames(35)
	shot(str(row[0])+"_built")
	return true

func extra_click(point:Vector2i,cost:int) -> bool:
	var target:Vector3=loader.MapTileCentre(Vector2i(point.y,point.x)+loader.ParkShadeOrigin)
	var at:=root.get_camera_3d().unproject_position(target)
	if not Rect2(40,40,1840,910).has_point(at):return stop("attachment visible "+str(point))
	root.warp_mouse(at)
	var move:=InputEventMouseMotion.new()
	move.position=at
	move.global_position=at
	root.push_input(move,true)
	await frames(4)
	print("EXTRA_AT ",point," projected ",at," origin ",loader.ParkShadeOrigin," tool ",cursor.get("_tool")," hover ",root.gui_get_hovered_control())
	shot("target_"+str(point.x)+"_"+str(point.y))
	var before:=int(loader.ParkBalance)
	# Synchronous events isolate the purchase from gate and ride income.
	for down in [true,false]:
		var mouse:=InputEventMouseButton.new()
		mouse.button_index=MOUSE_BUTTON_LEFT
		mouse.pressed=down
		mouse.position=at
		mouse.global_position=at
		root.push_input(mouse,true)
	var paid:=before-int(loader.ParkBalance)
	print("WORLD_EXTRA_CLICK ",point," paid=",paid," expected=",cost)
	if paid!=cost:return stop("single purchase payment at "+str(point))
	await frames(4)
	return true

# Reload the genuine purchases. Click the visible accessory itself, then
# remove its parent from the same land. The other circuit must not change.
func inspect_removal() -> bool:
	var before:=read_jungle_state()
	var models=loader.find_children("*","Node3D",true,false).filter(func(n):return n.has_meta("world_track_addon"))
	if models.size()!=3:return stop("three accessory models")
	for item in JUNGLE_EXTRAS:
		var id:int=item[0]
		var matches=models.filter(func(n):return n.get_meta("world_track_addon")==id)
		if matches.size()!=1:return stop("one accessory "+str(id))
		var model:Node3D=matches[0]
		if not model.is_visible_in_tree() or not model.get_parent().has_node("Circuit"):return stop("visible model on circuit")
		var cam:=root.get_camera_3d()
		var centre:=Vector3.ZERO
		var bounds:=AABB()
		var count:=0
		for part in model.find_children("*","MeshInstance3D",true,false):
			if not part.is_visible_in_tree() or not part.mesh:continue
			var box:AABB=part.global_transform*part.mesh.get_aabb()
			bounds=box if count==0 else bounds.merge(box)
			count+=1
		if count==0:return stop("visible attachment meshes")
		centre=bounds.get_center()
		print("EXTRA_MODEL ",id," parent ",model.get_parent().name," meshes ",count," bounds ",bounds," transform ",model.global_transform)
		var pos:Vector2=cam.unproject_position(centre)
		if not Rect2(100,140,1720,680).has_point(pos):
			var dx:float=centre.x/10.0-cam.global_position.x/10.0
			var dy:float=-centre.z/10.0+cam.global_position.z/10.0-6
			if absf(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
			if absf(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))
			pos=cam.unproject_position(centre)
		if not Rect2(40,40,1840,910).has_point(pos):return stop("model in view "+str(id))
		shot(str(id)+"_model")
		await click(pos)
		await frames(9)
		if not control("RideAddon"+str(id)):return stop("attachment selects owning ride "+str(id))
		if control("RideAddon"+str(1500 if id==1502 else 1502)):return stop("offer from wrong parent")
		await key(KEY_ESCAPE)
		await frames(8)
		if control("Ride") or paused:return stop("close owner panel")
	if not await use(label_button(["Demolish","Démolir"]),"demolish parent"):return false
	var hit:=Vector2i(84,20)
	if not await world_tile(hit):return false
	if not check_extras(3):return false
	if not await world_tile(hit):return false
	await frames(15)
	var current:=read_jungle_state()
	if current.Objects.size()!=before.Objects.size()-1 or current.Objects.any(func(o):return o.TypeId==1160):return stop("remove water parent by its tunnel wall")
	if current.VisitorState.Rides.any(func(r):return r.TypeId==1160):return stop("removed ride controller")
	for o in before.Objects:
		if o.TypeId!=1160 and not current.Objects.has(o):return stop("changed another building "+str(o.TypeId))
	if loader.find_children("*","Node3D",true,false).any(func(n):return n.get_meta("world_track_addon",0)==1502):return stop("orphaned water tunnel")
	if not await use(label_button(["Path","Chemin"]),"build across former tunnel"):return false
	for p in [hit,Vector2i(84,23)]:
		if not await world_tile(p):return false
	await frames(8)
	var end:=read_jungle_state()
	for y in range(20,24):
		if not end.Paths.any(func(p):return p.X==y+loader.ParkShadeOrigin.x and p.Y==84+loader.ParkShadeOrigin.y):return stop("free wall and circuit at "+str(y))
	shot("demolished")
	print("WORLD_JUNGLE_REMOVED_OK ",loader.ParkTurn," retained ",end.Objects.size()," wall and track freed")
	return true

func read_jungle_state()->Dictionary:
	return JSON.parse_string(loader.CapturePark())
