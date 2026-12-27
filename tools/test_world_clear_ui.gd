# World only. Fresh profile then same XDG_DATA_HOME, OPENTPI_INC empty.
# --fixed-fps 10 --script res://tools/test_world_clear_ui.gd -- <shots>
# Second process with -- cold <shots> verifies the saved age, then clears the same area.
extends "res://tools/test_world_land_ui.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.is_empty() or args.size()>2 or (args.size()==2 and args[0]!="cold"):
		quit(2)
		return
	var cold := args.size()==2
	out = args[-1]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"), "campaign"): return
	if not await use(control("tile0"), "World"): return
	if not await until(func():return loader.CurrentLevel=="lobby",360,"lobby"): return
	await frames(70)
	var lobby = loader.get_node("LobbyController")
	if lobby.SelectedPark!="jungle": return stop("Jungle selected")
	await key(KEY_ENTER)
	if not await until(func():return loader.CurrentLevel=="jungle",1500,"Jungle"): return
	await frames(130)
	if loader.ParkBalance!=50000 or loader.LandCellPrice!=100: return stop("Jungle prices and cash")
	for i in 4: await key(KEY_DOWN)
	await centre_land(Vector2i(67,43))
	if cold:
		await resume_clear()
		return
	if not await choose_land() or not await tile(Vector2i(63,39)) or not await tile(Vector2i(71,47)):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	if loader.ParkBalance!=46400 or fence().size()!=115:return stop("land purchase")
	if not await choose_feature("round fountain","150") or not await tile(Vector2i(67,43)):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	await frames(10)
	var placed=JSON.parse_string(loader.CapturePark())
	if placed.Objects.size()!=1 or placed.Objects[0].TypeId!=1403 or not placed.Objects[0].has("WorldBuiltAtTicks"):
		print(placed.Objects)
		return stop("dated World fountain")
	if loader.ParkBalance!=46250:return stop("paid 150")
	shot("01_fountain")
	if not await choose_feature("clear land","0"):return
	if not await tile(Vector2i(67,43)) or not await tile(Vector2i(67,43)):return
	var partial=JSON.parse_string(loader.CapturePark())
	if partial.Objects!=placed.Objects or loader.ParkBalance!=46250:return stop("partial selection leaves 3x3 intact")
	if not await use(label_button(["Select","Sélection"]),"select"):return
	if not await save_checkpoint("C"):return
	var disk=land_save("C")
	if disk==null or disk.Objects!=placed.Objects:return stop("saved construction time")
	print("WORLD_CLEAR_PARTIAL_OK ",disk.Objects[0].WorldBuiltAtTicks," ",disk.Account.Balance)
	await finish_clear()

func resume_clear():
	var disk=land_save("C")
	if disk==null or disk.Objects.size()!=1 or not disk.Objects[0].has("WorldBuiltAtTicks"):return stop("checkpoint C")
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]):await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load"):return
	await frames(8)
	var list:Tree=control("Saves")
	if not list or list.get_root().get_child_count()!=1:return stop("one campaign park to reload")
	var row:TreeItem=list.get_root().get_first_child()
	if "Jungle" not in row.get_text(0) or not await choose_row(list,row):return stop("Jungle row")
	if not await use(control("Okay"),"confirm load"):return
	if not await until(func():return loader.CurrentLevel=="jungle" and fence().size()==115,360,"restored fence"):return
	var live=JSON.parse_string(loader.CapturePark())
	if live.Objects!=disk.Objects or live.Account.Balance!=46250:return stop("preserved age, no refund on load")
	for i in 4:await key(KEY_DOWN)
	await centre_land(Vector2i(67,43))
	print("WORLD_CLEAR_COLD_OK ",live.Objects[0].WorldBuiltAtTicks)
	await finish_clear()

func finish_clear():
	if not await choose_feature("clear land","0"):return
	var a:=Vector2i(66,42)
	var b:=Vector2i(68,44)
	if not await tile(b) or not await tile(a):return
	await frames(12)
	var cleared=JSON.parse_string(loader.CapturePark())
	if not cleared.Objects.is_empty() or loader.ParkBalance!=46400:return stop("full selection refunds 150 once")
	if not await tile(a) or not await tile(b):return
	if loader.ParkBalance!=46400:return stop("empty selection does not refund again")
	if not await use(label_button(["Select","Sélection"]),"select"):return
	if not await path_check(true):return
	var paths=JSON.parse_string(loader.CapturePark()).Paths
	var cash:int=loader.ParkBalance
	if not await choose_feature("clear land","0"):return
	if not await tile(Vector2i(66,44)) or not await tile(Vector2i(66,43)):return
	var final_state=JSON.parse_string(loader.CapturePark())
	if paths.size()!=2 or not final_state.Paths.is_empty() or loader.ParkBalance!=cash:return stop("two paths removed without refund")
	if fence().size()!=115 or final_state.LandPurchases.size()!=1:return stop("land and fence retained")
	shot("02_cleared")
	print("WORLD_CLEAR_OK 150 ",paths.size()," ",cash)
	quit(0)

func choose_feature(want:String, cost:String)->bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return false
	if not await use(control("Features"),"features"):return false
	await frames(8)
	var trees = root.find_children("*","Tree",true,false).filter(func(t):return t.is_visible_in_tree())
	if trees.size()!=1:return stop("features tree")
	var tree:Tree=trees[0]
	var selected:TreeItem
	for row in tree.get_root().get_children():
		var title:String=row.get_text(0).to_lower()
		print("WORLD_CLEAR row ",title," ",row.get_text(1))
		if title==want and row.get_text(1)==cost:selected=row
	if not selected:return stop(want+" "+cost)
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],want):return stop("place selected")
	return true
