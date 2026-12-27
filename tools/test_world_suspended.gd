# World, disposable geometry checks for jungle and space, or a read-only
# in-game reload of the real Jungle U station via Load (cold).
extends "res://tools/test_world_crowd.gd"

const WC_BOUNDS := {
	1190:[4,"ape.md2",Vector3(-1.785714,-6.760880,-1.119089),Vector3(1.785714,.415590,1.994712)],
	3180:[3,"car.md2",Vector3(-3.003555,-8.674506,-5.286775),Vector3(3.003600,.020088,4.290496)]}
# Source cells (map row, column) with four unequal heights and a unique
# midpoint of their extrema, from native_world_coaster_foot.py.
const WC_GROUND := {"jungle":[54,71,19.503003],"space":[63,68,20.503008],
	"hallow":[78,49,1.499831],"fantasy":[54,71,19.503009]}

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or (args[0]!="cold" and not WC_GROUND.has(args[0])):
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	var cold:=args[0]=="cold"
	var level:String="jungle" if cold else args[0]
	if not cold:
		loader.LevelName=level
		loader.PreloadCatalog=true
	root.add_child(scene)
	if cold:
		if not await lobby():return
		if not await resume_world("jungle","U"):return
	else:
		await frames(12)
	var entry:Array=WC_GROUND[level]
	var tile:Vector2i=loader.ParkShadeOrigin+Vector2i(entry[0],entry[1])
	var expected:=float(entry[2])
	var actual:float=loader.DebugCoasterFootY(tile)
	var average:float=loader.to_local(loader.MapTileCentre(tile)).y
	print("WORLD_FOOT ",level," ",tile," actual ",actual," expected ",expected," average ",average)
	if absf(actual-expected)>.0001 or absf(actual-average)<.24:return stop("native midpoint on an asymmetric cell")
	if level in ["hallow","fantasy"]:
		print("WORLD_FOOT_OK ",level)
		quit(0)
		return
	var camera:=Camera3D.new()
	root.add_child(camera)
	camera.current=true
	var id:=1190 if level=="jungle" else 3180
	if cold:
		var sites:=loader.find_children("*","Node3D",true,false).filter(func(n):
			return n.has_meta("footprint") and str(n.get_meta("dbg_catalog_id","")).to_lower()=="rides/coaster3" and not n.is_queued_for_deletion())
		print("WORLD_STATIONS ",sites.map(func(n):return str(n.name)))
		if sites.size()!=1:return stop("restored Gorilla Thrilla")
		var train=loader.TrainOf(sites[0])
		if not train or train.Looping:return stop("restored operational train")
		if not inspect_world_cars(train,id):return
		await show_car(camera,train,"cold")
		print("WORLD_SUSPENDED_COLD_OK ",loader.ParkTurn)
	else:
		for turn in 4:
			var draft=loader.DebugWorldSuspendedDraft(id,turn,Vector2i(44,40))
			if not draft:return stop("World station and return")
			var train=draft.get_node_or_null("train")
			if not train or not train.Looping:return stop("World draft train")
			if not inspect_world_cars(train,id):return
			var start:Vector3=train.get_child(0).global_position
			await show_car(camera,train,str(id)+"_"+str(turn))
			await frames(24)
			if train.get_child(0).global_position.distance_to(start)<.01:return stop("moving suspended car")
			if not inspect_world_cars(train,id):return
			var station=draft.get_meta("audit_station")
			loader.ClearTrackDraft()
			station.free()
			await frames(1)
		print("WORLD_SUSPENDED_DRAFT_OK ",level)
	quit(1 if failed else 0)

func show_car(camera:Camera3D,train:Node3D,label:String):
	var car:Node3D=train.get_child(0)
	var focus:=car.global_position-car.global_basis.y*3
	camera.look_at_from_position(focus+car.global_basis.x*23+Vector3.UP*2,focus)
	await frames(2)
	shot(label)

func inspect_world_cars(train,id:int)->bool:
	var spec:Array=WC_BOUNDS[id]
	if train.get_child_count()!=spec[0]:return stop("exact body count")
	var curve:Curve3D=train.get_meta("debug_rail_curve")
	# native_world_spacing.py reads the header box and steps the PC train.
	var spacing:=4.11380231 if id==1190 else 11.57727051
	for i in train.get_child_count():
		var at:=fposmod(float(train.Travelled)-i*spacing,curve.get_baked_length())
		var car:Node3D=train.get_child(i)
		if car.position.distance_to(curve.sample_baked(at,true))>.001:return stop("native car spacing at "+str(i))
	var worst:=0.0
	for car:Node3D in train.get_children():
		var seen:=false
		var lo:=Vector3.INF
		var hi:=-Vector3.INF
		for part:MeshInstance3D in car.find_children("*","MeshInstance3D",true,false):
			if str(part.get_meta("dbg_model","")).to_lower()!=spec[1]:continue
			if not part.is_visible_in_tree() or not part.mesh:return stop("visible car body")
			for v:Vector3 in part.mesh.get_faces():
				var p:=car.to_local(part.to_global(v))
				lo=lo.min(p)
				hi=hi.max(p)
				seen=true
		if not seen:return stop("rendered car mesh")
		worst=maxf(worst,maxf(lo.distance_to(spec[2]),hi.distance_to(spec[3])))
		if worst>.002:
			print("WORLD_CAR_BOUNDS_FAIL ",id," ",lo," ",hi)
			return stop("car geometry relative to the MD2 root")
	print("WORLD_CAR_BOUNDS ",id," cars ",train.get_child_count()," max_error ",worst)
	return true
