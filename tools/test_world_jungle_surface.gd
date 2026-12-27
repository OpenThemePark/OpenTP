# Load actual Jungle V (plain) or X (extras) from test_world_jungle_addons.
# Watch the moving models in the scene. Nothing is injected into the park.
extends "res://tools/test_world_jungle_addons.gd"

var measured:={}
var surfaces:={}

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["plain","extras"]:
		quit(2)
		return
	var extras:bool=args[0]=="extras"
	out=args[-1]
	player="OpenTP"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	if not await resume_world("jungle","X" if extras else "V"):return
	if not check_extras(3 if extras else 0):return
	var routes=loader.find_children("Circuit","Node3D",true,false)
	for item in JUNGLE_EXTRAS:
		var id:int=item[0]
		var count:=50 if id==1502 else 10
		var route:Node3D=routes.filter(func(n):return n.get_child_count()==count)[0]
		if extras:
			var addons=route.get_parent().get_children().filter(func(n):return n.get_meta("world_track_addon",0)==id)
			if addons.size()!=1:return stop("unique surface "+str(id))
			surfaces[id]=addons[0].global_position.y
		else:
			var section:=2 if id==1500 else 6
			surfaces[id]=route.get_child(section-2).global_position.y
	print("WORLD_TRACK_BASES ",surfaces)
	var pool:=loader.get_node_or_null("bumpers") as Node3D
	if not pool:return stop("Jungle BUMP")
	var deadline:=int(loader.ParkTurn)+3600
	while loader.ParkTurn<deadline:
		await process_frame
		for model in pool.get_children():
			if not model is Node3D or model.get_child_count()==0 or not model.is_visible_in_tree():continue
			var file:=str(model.get_child(0).get_meta("dbg_model","")).to_lower()
			var p:Vector3=model.global_position
			if not p.is_finite():return stop("finite model transform "+file)
			if file.begins_with("gk_"):
				# At the centre, all four radius samples are on the deck.
				if absf(p.x-380)<2 and absf(p.z+200)<2.9:
					if not sample_road(1500,model,5.118 if extras else 3.1):return
				if absf(p.x-(370 if extras else 360))<(6 if extras else 5) and absf(p.z+220)<2.9:
					if not sample_road(1501,model,-4.731 if extras else 3.1):return
				if extras and absf(p.z+220)<2.9 and (absf(p.x-355)<1.9 or absf(p.x-385)<1.9):
					if absf(model.global_basis.y.x)>0.25 and not measured.has("slope"):
						measured["slope"]=true
						print("WORLD_TRACK_SLOPE ",model.name," ",p," up ",model.global_basis.y)
			elif file=="wr_ring.md2" and absf(p.x-(860 if extras else 850))<(16 if extras else 6) and absf(p.z+220)<3.5:
				if not sample_road(1502,model,3.254):return
		if measured.size()==(4 if extras else 3):
			print("WORLD_TRACK_SURFACES_OK ",args[0]," turn ",loader.ParkTurn)
			quit(0)
			return
	stop("not all moving surfaces seen "+str(measured))

func sample_road(id:int,model:Node3D,expected:float) -> bool:
	var relative:float=model.global_position.y-surfaces[id]
	if absf(relative-expected)>0.04:return stop("driving surface "+str([id,model.name,model.global_position,relative,expected]))
	if not measured.has(id):
		measured[id]=true
		print("WORLD_TRACK_SAMPLE ",id," ",model.name," ",model.global_position," local height ",relative)
	return true
