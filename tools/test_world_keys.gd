# World, fresh profile. Only input events change the park and the wallet.
# route: validate the build before World progression has been installed.
# first: earn and spend the first ticket. earn: complete a group of three.
# cold: verify the earned key on the next launch using the same profile.
extends "res://tools/test_campaign_replay.gd"

const JUNGLE := [[1100,500],[1101,2000],[1102,750],[1104,2500]]
const HALLOW := [[2116,750],[2103,2000],[2111,1750],[2112,1500]]
const ROAD := 24
var branch := ""
var cursor
var park_visitors

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["route","first","earn","cold"]:
		quit(2)
		return
	branch = args[0]
	out = args[1]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if branch == "cold":
		if loader.WorldKeys != 2 or loader.WorldTickets != 2: return stop("two keys, two unspent tickets after cold launch")
		if not await verify_lobby(2): return
		if not await enter_park("hallow"): return
		if loader.WorldKeys != 2: return stop("key retained after Halloween gate")
		print("WORLD_KEY_COLD_OK ",loader.WorldKeys," ",loader.WorldTickets)
		quit(0)
		return
	if branch != "route" and (loader.WorldKeys != 1 or loader.WorldTickets != 0): return stop("fresh World profile")
	if not await verify_lobby(1): return
	if not await enter_park("jungle"): return
	if not await grow(JUNGLE): return
	if branch == "route":
		if not await until(func():return park_visitors.OnFootCount > 0,4500,"first walkers"): return
		print("WORLD_ROUTE_OK ",park_visitors.Describe())
		quit(0)
		return
	if not await first_ticket(0): return
	if not await reveal(): return
	if not await save_checkpoint("J"): return
	if branch == "first":
		print("WORLD_FIRST_OK ",loader.WorldAdmissions," ",loader.WorldLocalTickets," ",loader.WorldTickets," ",loader.WorldKeys)
		quit(0)
		return
	if not await return_to_islands(): return
	if loader.WorldKeys != 1 or loader.WorldTickets != 0: return stop("first purchase retained in lobby")
	if not await enter_park("hallow"): return
	if not await grow(HALLOW): return
	if not await first_ticket(1): return
	if not await set_ride_prices(): return
	if not await save_checkpoint("H"): return
	if not await earn_third(): return
	if not await save_checkpoint("K"): return
	if not await return_to_islands(): return
	if not await verify_lobby(2): return
	print("WORLD_KEY_OK ",loader.WorldKeys," ",loader.WorldTickets)
	quit(0)

func lobby() -> bool:
	await frames(24)
	if not await use(control("tile0"),"campaign"): return false
	if not await use(control("tile0"),"World"): return false
	if not await until(func():return loader.CurrentLevel == "lobby",360,"islands"): return false
	await frames(70)
	return control("WorldLobbyHud") != null or stop("World UI")

func return_to_islands() -> bool:
	await key(KEY_ESCAPE)
	if not await use(label_button(["Main menu","Menu principal"]),"home"): return false
	if not await until(func():return loader.CurrentLevel == "menu",360,"title"): return false
	return await lobby()

func verify_lobby(balance:int) -> bool:
	var island = loader.get_node("LobbyController")
	var label: Label = control("KeysOwned")
	if not label or label.text != str(balance)+" x": return stop("visible key count "+str(balance))
	shot("islands_"+str(balance))
	await key(KEY_RIGHT)
	await frames(30)
	var panel = control("WorldLobbyHud").find_child("IslandLobby",true,false)
	if island.SelectedPark != "fantasy" or not panel.get_node("s_X1_7").visible: return stop("Fantasy costs three")
	await key(KEY_ENTER)
	if island.Phase != "Orbit" or label.text != str(balance)+" x": return stop("Fantasy refused without loss")
	await key(KEY_LEFT)
	await frames(30)
	return island.SelectedPark == "jungle" or stop("Jungle selected")

func enter_park(level:String) -> bool:
	var island = loader.get_node("LobbyController")
	for i in 4:
		if island.SelectedPark == level: break
		await key(KEY_RIGHT)
		await frames(30)
	if island.SelectedPark != level: return stop("island "+level)
	await key(KEY_ENTER)
	if not await until(func():return loader.CurrentLevel == level,1500,level): return false
	await frames(130)
	park_visitors = loader.get_node_or_null("visitors")
	var controllers = root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))
	if not park_visitors or controllers.size() != 1: return stop("park simulation and builder")
	cursor = controllers[0]
	shot(level+"_start")
	return true

func open_gate(price_value:int) -> bool:
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"gates"): return false
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return stop("price")
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	for digit in str(price_value): await key(KEY_0 + int(digit), 48 + int(digit))
	await key(KEY_ENTER)
	if price.value != price_value: return stop("actual admission")
	if not await use(control("OpenPark"),"open"): return false
	await key(KEY_ESCAPE)
	return await until(func():return park_visitors.GatesOpen,180,"gate opens")

func world_tile(point:Vector2i) -> bool:
	var goal: Vector3 = loader.MapTileCentre(Vector2i(point.y,point.x)+loader.ParkShadeOrigin)
	var cam := root.get_camera_3d()
	var dx:float = point.x - cam.global_position.x / 10
	var dy:float = point.y + cam.global_position.z / 10 - 6
	if not Rect2(85,85,1750,815).has_point(cam.unproject_position(goal)):
		if absf(dx)>2: await pan(KEY_D if dx>0 else KEY_Q,roundi(absf(dx)*3/3.8667))
		if absf(dy)>2: await pan(KEY_Z if dy>0 else KEY_S,roundi(absf(dy)*3/3.8667))
	return await tile(point)

func offer(cost:int, tickets:bool) -> bool:
	if not await use(control("giz_attract"),"attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"): return false
	await frames(8)
	var trees = root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1: return stop("one catalogue")
	var tree:Tree=trees[0]
	var wanted:TreeItem
	var rows := []
	for row in tree.get_root().get_children():
		var price:String=row.get_text(1)
		rows.append([row.get_text(0),price])
		if ("ticket" in price) != tickets: continue
		var amount:=0
		for ch in price:
			if ch.is_valid_int(): amount=amount*10+int(ch)
		if amount==cost: wanted=row
	print("WORLD_CATALOG ",rows)
	if not wanted: return stop("catalogue offer "+str(cost))
	return await choose_row(tree,wanted)

func add_ride(id:int, cost:int, x:int) -> bool:
	if not await offer(cost,false): return false
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy "+str(id)): return stop("purchase")
	if not await world_tile(Vector2i(x,30)): return false
	await frames(8)
	var placed = JSON.parse_string(loader.CapturePark()).Objects.filter(func(o):return o.TypeId==id)
	print("WORLD_PLACED ",id," ",placed)
	if placed.size()!=1 or placed[0].Queue.is_empty(): return stop("built ride "+str(id))
	var qx:=int(placed[0].Queue[0].Y)-int(loader.ParkShadeOrigin.y)
	for row in [ROAD+1,ROAD]:
		if cursor.get("_tool")==5 and not await world_tile(Vector2i(qx,row)): return false
	if cursor.get("_tool")==6:
		var end:Vector2i=cursor.ExitPathEnd()-loader.ParkShadeOrigin
		var via:int=x+3 if end.x>30 else end.y
		for pt in [Vector2i(via,end.x),Vector2i(via,ROAD)]:
			if cursor.get("_tool")==6 and not await world_tile(pt): return false
	if cursor.get("_tool")!=0: return stop("connected ride "+str(id))
	await frames(10)
	print("WORLD_CONNECTED ",id," ",park_visitors.Describe())
	return true

func grow(rides:Array) -> bool:
	if branch!="route" and (loader.WorldAdmissions!=0 or loader.WorldLocalTickets!=0): return stop("fresh island")
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"path"): return false
	for point in [Vector2i(47,21),Vector2i(47,ROAD),Vector2i(47,ROAD),Vector2i(36,ROAD),Vector2i(47,ROAD),Vector2i(59,ROAD)]:
		if not await world_tile(point): return false
	if not await use(label_button(["Select","Sélection"]),"select"): return false
	shot(loader.CurrentLevel+"_path")
	for i in rides.size():
		if not await add_ride(rides[i][0],rides[i][1],37+6*i): return false
	if park_visitors.Score<=0: return stop("open attractions contribute to attendance")
	shot(loader.CurrentLevel+"_rides")
	if not await open_gate(0 if loader.CurrentLevel=="jungle" else 20): return false
	return true

func first_ticket(spent:int) -> bool:
	var first_eligible := -1
	var before:int = loader.WorldTickets
	if before!=0: return stop("empty pocket on entry")
	while loader.ParkTurn < 17000:
		await frames(1)
		var count:int=loader.WorldAdmissions
		var mask:int=loader.WorldLocalTickets
		if count>100 and first_eligible==-1: first_eligible=loader.ParkTurn
		if (mask & 1) != 0:
			print("WORLD_FIRST ",loader.CurrentLevel," ",count," first eligible ",first_eligible," awarded ",loader.ParkTurn," mask ",mask," keys ",loader.WorldKeys," tickets ",loader.WorldTickets)
			if count<=100 or loader.ParkTurn%100!=0 or first_eligible<0 or loader.ParkTurn-first_eligible>100:
				return stop("101 admissions and first 100-turn review")
			if loader.WorldTickets!=1 or loader.WorldKeys!=1 or mask!=1: return stop("one local admission ticket")
			shot(loader.CurrentLevel+"_ticket_"+str(spent))
			return true
		if loader.WorldTickets!=before or mask!=0: return stop("no earlier ticket")
		if frame%1200==0: report()
	report()
	return stop("admission ticket timeout")

func reveal() -> bool:
	if not await offer(1,true): return false
	var button: Button=control("RevealRide")
	if not button or button.disabled: return stop("one-ticket mystery available")
	shot("jungle_earned")
	if not await use(button,"reveal Jurassic Tours"): return false
	await frames(8)
	var tree: Tree
	var visible_trees = root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if visible_trees.size()==1: tree=visible_trees[0]
	if not tree or not tree.get_selected() or "ticket" in tree.get_selected().get_text(1):
		return stop("revealed attraction priced in cash")
	if loader.WorldKeys!=1 or loader.WorldTickets!=0 or loader.WorldLocalTickets!=1: return stop("spend one ticket without losing the achievement")
	print("WORLD_REVEAL ",tree.get_selected().get_text(0)," ",tree.get_selected().get_text(1))
	shot("jungle_revealed")
	await key(KEY_ESCAPE)
	return true

# Use the live ride window and its next/previous buttons, as in test_science_profit.
# Keep the gate at 20 in Halloween. Count only actually collected fares.
func set_ride_prices() -> bool:
	for centre in [Vector2i(49,30),Vector2i(55,30),Vector2i(43,30),Vector2i(37,30)]:
		if not await world_tile(centre): return false
		await frames(12)
		if control("Ride"): break
	for i in 4:
		var dialog=control("Ride")
		if not dialog: return stop("ride pricing dialog")
		var slider: HSlider = dialog.find_child("Price",true,false)
		if not slider: return stop("ride price control")
		var rect:=slider.get_global_rect()
		await click(Vector2(rect.end.x-2,rect.get_center().y))
		if slider.value!=100: return stop("ride price 100")
		print("WORLD_PRICE ",i," ",slider.value)
		if i<3 and not await use(dialog.find_child("next",true,false),"next ride"): return false
	shot("hallow_prices")
	return await use(control("Done"),"done")

func report():
	var state=JSON.parse_string(loader.CapturePark())
	print("WORLD_STATUS ",loader.CurrentLevel," turn ",loader.ParkTurn," admissions ",loader.WorldAdmissions," foot ",park_visitors.OnFootCount," profit ",state.Account.ProfitThisYear," mask ",loader.WorldLocalTickets," keys ",loader.WorldKeys," tickets ",loader.WorldTickets," ",park_visitors.Describe().left(230))

func earn_third() -> bool:
	while loader.ParkTurn<26000:
		await frames(1)
		if loader.WorldKeys==2:
			report()
			if loader.WorldTickets!=2 or loader.WorldLocalTickets==1: return stop("third earned ticket includes spent first ticket")
			if loader.ParkTurn%100!=0: return stop("key awarded on a native review")
			if (loader.WorldLocalTickets & 16) != 0:
				var paid = JSON.parse_string(loader.CapturePark())
				if paid.Account.ProfitThisYear<=15000 or paid.VisitorState.Sales<=0:
					return stop("annual profit from collected fares")
			shot("hallow_key")
			return true
		if frame%1200==0: report()
	report()
	return stop("third ticket timeout")
