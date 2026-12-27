# World only. Use a fresh profile and an empty OPENTPI_INC.
# Xvfb --fixed-fps 10 --script res://tools/test_world_land_ui.gd -- <shots>
# Cold process, same XDG_DATA_HOME. Append -- cold <shots> in place of -- <shots>.
extends "res://tools/test_campaign_replay.gd"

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
	var old_fence = fence()
	if old_fence.size()!=107: return stop("107 Jungle fence pieces")
	var expected := old_fence.duplicate()
	for x in [65,67,69]:
		expected.erase("39,"+str(x))
		expected["47,"+str(x)]=true
	for y in [41,43,45,47]:
		for x in [63,71]:expected[str(y)+","+str(x)]=true
	if expected.size()!=115:return stop("reference Jungle contour")
	if cold:
		await resume_land(expected)
		return
	shot("01_before_purchase")
	if not await path_check(false): return
	# 00531a50 and 00532303 price the 6 x 6 interior. The two cursors are 2 x 2.
	var a := Vector2i(63,39)
	var b := Vector2i(71,47)
	if not await choose_land(): return
	var old_cash: int = loader.ParkBalance
	if not await tile(a) or not await tile(b): return
	await frames(8)
	var new_fence = fence()
	var cost: int = old_cash-loader.ParkBalance
	print("WORLD_LAND result ", cost, " pieces ", old_fence.size(), " -> ", new_fence.size())
	shot("02_after_purchase")
	if cost!=3600: return stop("native charge 36 x 100")
	if new_fence!=expected or new_fence.has("loose"): return stop("new closed perimeter")
	if not new_fence.has("17,43") or not new_fence.has("17,51"): return stop("gate left intact")
	if not await use(label_button(["Select","Sélection"]),"select"): return
	if not await path_check(true): return
	shot("03_path")
	if not await save_checkpoint("L"):return
	var disk=land_save("L")
	if disk==null or disk.get("LandPurchases",[]).size()!=1 or disk.Account.Balance!=loader.ParkBalance:return stop("one saved transfer")
	var area=disk.LandPurchases[0]
	if [int(area.FirstColumn),int(area.FirstRow),int(area.LastColumn),int(area.LastRow)]!=[63,39,71,47]:return stop("saved rectangle")
	print("WORLD_LAND_OK ", cost, " ", new_fence.size(), " ", loader.ParkBalance)
	quit(0)

func centre_land(cell:Vector2i):
	var cam:=root.get_camera_3d()
	var dx:float=cell.x-cam.global_position.x/10.0
	var dy:float=cell.y+cam.global_position.z/10.0-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))

func path_check(after:bool)->bool:
	var paths = JSON.parse_string(loader.CapturePark()).Paths
	var balance:int=loader.ParkBalance
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	if not await tile(Vector2i(66,43)) or not await tile(Vector2i(66,44)):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	var now = JSON.parse_string(loader.CapturePark()).Paths
	print("WORLD_LAND path ", after, " ", paths.size(), " -> ", now.size(), " delta ",balance-loader.ParkBalance)
	if after:
		if now.size()<=paths.size() or balance-loader.ParkBalance!=20*(now.size()-paths.size()):return stop("build after purchase at 20 per tile")
	elif paths!=now or balance!=loader.ParkBalance:return stop("no construction before purchase")
	return true

func fence()->Dictionary:
	var found:={}
	for node in loader.find_children("*","Node3D",true,false):
		if not node.has_meta("dbg_hoarding_anchor") or node.is_queued_for_deletion():continue
		found[str(node.get_meta("dbg_hoarding_anchor"))]=true
		if str(node.get_meta("dbg_hoarding_variant")).begins_with("ho_end"):found["loose"]=true
	return found

func choose_land()->bool:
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
		print("WORLD_LAND row ",title," ",row.get_text(1))
		if ("land" in title or "terrain" in title or "terrains" in title) and row.get_text(1)=="100":selected=row
	if not selected:return stop("Buy Land 100")
	await scroll_to_challenge(tree,selected)
	if not await choose_row(tree,selected):return false
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await use(buy[0],"buy land"):return stop("place selected")
	return true

func land_save(slot:String):
	var folder:="user://saves/OpenTP/jungle/"
	for name in DirAccess.get_files_at(folder):
		if name.ends_with(slot+".otpsave"):
			return JSON.parse_string(FileAccess.get_file_as_string(folder+name))
	return null

func resume_land(expected:Dictionary):
	var disk=land_save("L")
	if disk==null or disk.get("LandPurchases",[]).size()!=1:return stop("saved World perimeter in profile")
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
	for field in ["LandPurchases","Paths","Objects","Account"]:
		if live.get(field)!=disk.get(field):
			print("WORLD_LAND difference ",field," ",disk.get(field)," ",live.get(field))
			return stop("restored "+field)
	if fence()!=expected or loader.ParkBalance!=disk.Account.Balance:return stop("same perimeter without second payment")
	for i in 4:await key(KEY_DOWN)
	await centre_land(Vector2i(67,43))
	shot("04_cold")
	var cash:int=loader.ParkBalance
	if not await use(label_button(["Path","Chemin"]),"new path on restored land"):return
	if not await tile(Vector2i(66,44)) or not await tile(Vector2i(66,45)):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	var more=JSON.parse_string(loader.CapturePark())
	var delta:int=more.Paths.size()-disk.Paths.size()
	if delta<=0 or cash-loader.ParkBalance!=20*delta:return stop("new path without land charge")
	if not await save_checkpoint("M"):return
	var saved_again=land_save("M")
	if saved_again==null or saved_again.LandPurchases!=disk.LandPurchases:return stop("no duplicate acquisition")
	print("WORLD_LAND_COLD_OK ",disk.Turn," ",disk.Account.Balance," ",fence().size()," ",delta," ",loader.ParkBalance)
	quit(0)
