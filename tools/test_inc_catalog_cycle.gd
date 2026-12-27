# One real fixture. All park edits after loading go through actual controls.
extends "res://tools/test_campaign_replay.gd"

var level_id := ""
var row_no := {}
var completed := 0
var measures: Array = []
var road := 27
var current := {}

func snapshot() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=4: return stop("level, save, manifest, output")
	level_id=args[0]
	out=args[3]
	var raw:=FileAccess.get_file_as_string(args[1])
	var initial:Dictionary=JSON.parse_string(raw)
	var plan:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(args[2]))
	if initial.Level!=level_id or plan.level!=level_id or FileAccess.get_sha256(args[1])!=plan.sha256: return stop("fixture identity")
	road=27 if level_id=="science" else 26
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	loader.LevelName=level_id
	loader.PreloadCatalog=true
	root.add_child(scene)
	root.warp_mouse(root.get_visible_rect().get_center())
	await frames(120)
	loader.LoadPark(raw)
	var restored=snapshot()
	if restored.Turn!=initial.Turn or restored.Level!=level_id or restored.Account.Balance!=initial.Account.Balance or restored.Objects.size()!=initial.Objects.size():
		return stop("load with original time, balance and object count")
	print("F01_START ",level_id," ",plan.sha256," objects ",restored.Objects.size()," planned ",plan.plan.size())
	await frames(120)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,6)
	if not control("giz_attract"): return stop("Inc toolbar after resume")
	shot("00_park")
	for entry in plan.plan:
		current=entry.duplicate(true)
		current["result"]="pending"
		current["turn0"]=loader.ParkTurn
		print("F01_BEGIN ",JSON.stringify(current))
		if not await inspect(entry): return
		current["turn1"]=loader.ParkTurn
		print("F01_ROW ",JSON.stringify(current))
		measures.append(current)
		if current.result=="passed": completed+=1
	print("F01_END ",level_id," passed ",completed," attempted ",measures.size()," excluded ",plan.excluded.size())
	quit(0 if completed>0 and not failed else 1)

func screen_point(cell:Vector2i) -> Vector2:
	var target:Vector3=loader.MapTileCentre(Vector2i(cell.y,cell.x)+loader.ParkShadeOrigin)
	return root.get_camera_3d().unproject_position(target)

# Sample the synchronous cost on each input edge. Do not mix in park payroll,
# maintenance or other guest receipts from frames between mouse down and up.
func paid_click(point:Vector2) -> int:
	root.warp_mouse(point)
	var move:=InputEventMouseMotion.new()
	move.position=point
	move.global_position=point
	root.push_input(move,true)
	await frames(2)
	var delta_cash:=0
	for down in [true,false]:
		var button:=InputEventMouseButton.new()
		button.button_index=MOUSE_BUTTON_LEFT
		button.position=point
		button.global_position=point
		button.pressed=down
		var amount:int=loader.ParkBalance
		root.push_input(button,true)
		delta_cash+=int(loader.ParkBalance)-amount
		await frames(1)
	await frames(4)
	return delta_cash

func open_catalogue(entry:Dictionary) -> bool:
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"): return false
	await frames(8)
	var tabs=root.find_children(entry.tab,"Button",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text==entry.tab)
	if tabs.is_empty(): return skip("no tab "+entry.tab)
	if not await use(tabs[0],entry.tab): return false
	await frames(8)
	var trees=root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1: return stop("single visible catalogue tree")
	var tree:Tree=trees[0]
	var rows:=[]
	var labels:=[]
	for row in tree.get_root().get_children():
		var title:String=row.get_text(0)
		var price:String=row.get_text(1)
		labels.append([title,price])
		if title.strip_edges().to_lower()==entry.title.strip_edges().to_lower() and price.replace(",","").to_int()==entry.cost:
			rows.append(row)
	print("F01_OFFER ",entry.tab," ",JSON.stringify(labels))
	var key_name:String=entry.tab+"|"+entry.title+"|"+str(entry.cost)
	var index:int=row_no.get(key_name,0)
	row_no[key_name]=index+1
	if index>=rows.size(): return skip("no exact title and price in the displayed catalogue")
	var wanted:TreeItem=rows[index]
	await scroll_to_challenge(tree,wanted)
	if not await choose_row(tree,wanted): return false
	var buy=root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1: return stop("unique placement control")
	if not await use(buy[0],"buy "+entry.archive): return false
	await frames(5)
	return true

func skip(reason:String) -> bool:
	current["result"]="not_observed"
	current["reason"]=reason
	return true

func path_cells(state:Dictionary) -> Dictionary:
	var cells:={}
	for p in state.Paths: cells[Vector2i(int(p.X),int(p.Y))]=true
	return cells

func check_paths(first:Dictionary,last:Dictionary,phase:String) -> bool:
	var original:=path_cells(first)
	var fresh:=path_cells(last)
	var missing:=original.keys().filter(func(pos):return not fresh.has(pos))
	var added:=fresh.keys().filter(func(pos):return not original.has(pos))
	var identical:bool=missing.is_empty() and added.is_empty() and first.Paths.size()==last.Paths.size()
	current["paths_"+phase]=identical
	if not identical:
		print("F01_PATH_DIFF ",JSON.stringify({"phase":phase,"id":current.id,"missing":missing,"added":added,"turn0":first.Turn,"turn1":last.Turn}))
	return identical

func candidates(entry:Dictionary) -> Array:
	var result:=[]
	var xs:Array=[47,45,49,51,43,55,53,57,59,61,41,39]
	if level_id=="water": xs=[49,50,51,47,45,43,57,58,60,61,38,39]
	if level_id=="arabian": xs=[47,46,48,44,43,41,50,52,54,55,56]
	var rows:Array=[road+2,road+1,road+3,road+4,road-2,road-3] if entry.group!="service" else ([road+2,road+1] if "toilet" in entry.archive.to_lower() else [road+1,road+2])
	if level_id=="arabian": rows.append_array([33,34])
	var paths:=path_cells(snapshot())
	var origin:Vector2i=loader.ParkShadeOrigin
	for n in range(38,63):
		if n not in xs: xs.append(n)
	for y in rows:
		for x in xs:
			var cursor:=origin+Vector2i(y,x)
			if entry.body.any(func(offset):return paths.has(cursor+Vector2i(int(offset[0]),int(offset[1])))): continue
			if entry.links.any(func(offset):return not paths.has(cursor+Vector2i(int(offset[0]),int(offset[1])))): continue
			var point:=Vector2i(x,y)
			if Rect2(85,85,1750,835).has_point(screen_point(point)): result.append(point)
	return result

func fingerprint(obj:Dictionary) -> String:
	return "%d@%d,%d"%[int(obj.TypeId),int(obj.TopLeft.Y),int(obj.TopLeft.X)]

func identities(state:Dictionary) -> Array:
	var result:=[]
	for obj in state.Objects: result.append(fingerprint(obj))
	result.sort()
	return result

func view_ids() -> Dictionary:
	var ids:={}
	for node in loader.find_children("*","Node3D",true,false):
		if node.has_meta("dbg_catalog_id"): ids[node.get_instance_id()]=true
	return ids

func render_new(old:Dictionary) -> int:
	var count:=0
	for node in loader.find_children("*","Node3D",true,false):
		if not node.has_meta("dbg_catalog_id") or old.has(node.get_instance_id()) or not node.is_visible_in_tree(): continue
		var drawn:=0
		for mesh in node.find_children("*","MeshInstance3D",true,false):
			if mesh.mesh and mesh.is_visible_in_tree():
				for surface in mesh.mesh.get_surface_count():
					var a=mesh.mesh.surface_get_arrays(surface)
					var indices=a[Mesh.ARRAY_INDEX]
					if indices==null:
						drawn+=int(a[Mesh.ARRAY_VERTEX].size()/3)
					else:
						for k in range(0,indices.size()-2,3):
							if indices[k]!=indices[k+1] and indices[k]!=indices[k+2] and indices[k+1]!=indices[k+2]: drawn+=1
		if drawn>0:
			current["catalog_id"]=str(node.get_meta("dbg_catalog_id"))
			count+=drawn
	return count

func inspect(entry:Dictionary) -> bool:
	var original=snapshot()
	var identity=identities(original)
	var old_nodes=view_ids()
	if not await open_catalogue(entry): return false
	if current.result=="not_observed":
		await key(KEY_ESCAPE)
		return true
	var cell:=Vector2i.ZERO
	var after:Dictionary
	var extra:=[]
	var attempts:=0
	for candidate in candidates(entry):
		attempts+=1
		var balance:int=loader.ParkBalance
		var amount:int=await paid_click(screen_point(candidate))
		if amount==0 and loader.ParkBalance==balance and entry.cost!=0: continue
		after=snapshot()
		extra=after.Objects.filter(func(o):return fingerprint(o) not in identity)
		if extra.is_empty():
			if amount!=0: return stop("unexpected debit on rejected placement")
			continue
		if extra.size()!=1 or after.Objects.size()!=original.Objects.size()+1: return stop("exactly one new object")
		current["charged"]=-amount
		current["balance_change"]=balance-int(loader.ParkBalance)
		current["cell"]=[candidate.x,candidate.y]
		current["placed_id"]=int(extra[0].TypeId)
		current["key"]=fingerprint(extra[0])
		current["attempts"]=attempts
		cell=candidate
		break
	if extra.is_empty():
		await key(KEY_ESCAPE)
		current["attempts"]=attempts
		return skip("no placement among visible candidate cells")
	if not check_paths(original,after,"placement"): return stop("path changed during placement "+JSON.stringify(current))
	if current.placed_id!=entry.id and "toilet" not in entry.archive.to_lower(): return stop("wrong purchased id "+JSON.stringify(current))
	if current.charged!=entry.cost: return stop("catalogue debit "+JSON.stringify(current))
	await frames(22)
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	await frames(4)
	current["triangles"]=render_new(old_nodes)
	if completed==0: shot("01_new_"+str(current.placed_id))
	var served:=false
	if entry.group=="service":
		if not await service(entry,cell,original): return false
		served=current.get("clients",0)>0 and current.get("closed",false)
	else:
		current["usage"]="render" if entry.group=="decor" else "placement only, facility effect not tested"
		current["closure"]="not a queue or sales counter"
		served=entry.group=="decor"
	if not await use(label_button(["Demolish","Démolir"]),"demolish"): return false
	var point=screen_point(cell)
	await click(point)
	var before=snapshot()
	if current.key not in identities(before): return stop("demolition preview removed object")
	var refund:int=await paid_click(point)
	await frames(12)
	var final=snapshot()
	current["refund"]=refund
	current["removed"]=identities(final)==identity
	current["paths_preserved"]=check_paths(original,final,"preserved")
	if not current.removed or not current.paths_preserved: return stop("demolition boundary "+JSON.stringify(current))
	if current.has("runtime_id") and final.VisitorState.Rides.any(func(r):return int(r.Ride.Id)==current.runtime_id):
		return stop("runtime counter survives demolition")
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	if current.placed_id!=entry.id: current["reason"]="shared toilet label, purchased alternate ID"
	current["result"]="passed" if served and current.triangles>0 and current.placed_id==entry.id else "partial"
	return true

func service(entry:Dictionary,cell:Vector2i,original:Dictionary) -> bool:
	var known=original.VisitorState.Rides.map(func(s):return int(s.Ride.Id))
	var sites=snapshot().VisitorState.Rides.filter(func(s):return int(s.TypeId)==current.placed_id and int(s.Ride.Id) not in known)
	if sites.size()!=1:
		current["usage"]="no connected counter"
		return true
	var site=sites[0]
	var rid:=int(site.Ride.Id)
	current["runtime_id"]=rid
	current["open"]=site.Status==0
	current["starting_clients"]=int(site.Ride.Customers)
	var limit:int=loader.ParkTurn+int(OS.get_environment("F01_TURNS") if OS.has_environment("F01_TURNS") else "400")
	while site.Status==0 and site.Ride.Customers==0 and loader.ParkTurn<limit:
		await frames(32)
		var live=snapshot().VisitorState.Rides.filter(func(s):return int(s.Ride.Id)==rid)
		if live.size()!=1: return stop("counter disappeared")
		site=live[0]
	current["clients"]=int(site.Ride.Customers)
	current["takings"]=int(site.Ride.Takings)
	if site.Status!=0:
		current["usage"]="counter not open"
		return true
	if not await tile(cell): return false
	await frames(10)
	var panel=control("Ride")
	if not panel:
		current["usage"]="counter window not observed"
		return true
	if not await use(panel.find_child("Open",true,false),"close "+entry.archive): return false
	var closed=snapshot().VisitorState.Rides.filter(func(s):return int(s.Ride.Id)==rid)
	current["closed"]=closed.size()==1 and closed[0].Status==1
	if not current.closed: return stop("wrong counter or failed closure")
	if not await use(panel.find_child("Done",true,false),"done"): return false
	return true
