# Cold load of the old Halloween H, then B produced from the same queue.
extends "res://tools/test_world_keys.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["H","B"]:
		quit(2)
		return
	var suffix := args[0]
	out = args[1]
	player = "OpenTP"
	var folder := "user://saves/OpenTP/hallow/"
	var disk
	for name in DirAccess.get_files_at(folder):
		if name.ends_with(suffix+".otpsave"):
			disk = JSON.parse_string(FileAccess.get_file_as_string(folder+name))
	if disk == null: return stop("Halloween "+suffix)
	var old = disk.VisitorState.Rides[0]
	if old.TypeId!=2116 or (suffix=="H" and (old.Ride.Queue.size()!=12 or old.Ride.Customers!=0)): return stop("original Insecticide queue")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not await enter_park("hallow"): return
	await key(KEY_ESCAPE)
	if not paused and not label_button(["Load","Charger"]): await key(KEY_ESCAPE)
	if not await use(label_button(["Load","Charger"]),"load"): return
	await frames(8)
	var list: Tree = control("Saves")
	if not list: return stop("save list")
	var selected: TreeItem
	for row in list.get_root().get_children():
		if suffix+"  —" in row.get_text(0): selected=row
	if not selected or not await choose_row(list,selected): return stop("select "+suffix)
	if not await use(control("Okay"),"confirm load"): return
	if not await until(func():return loader.CurrentLevel=="hallow" and loader.ParkTurn>=disk.Turn,360,"restored turn"): return
	park_visitors = loader.get_node_or_null("visitors")
	var first = JSON.parse_string(loader.CapturePark()).VisitorState.Rides[0]
	if first.Script!=old.Script and loader.ParkTurn==disk.Turn: return stop("script restored identically")
	for i in 121:
		await frames(20)
		var live = JSON.parse_string(loader.CapturePark()).VisitorState.Rides[0]
		if i%10==0: print("BUG_PROGRESS ",loader.ParkTurn," ",live.Ride.Customers," ",live.Script.Machine.InstructionPointer," ",live.Script.Machine.Variables," ",live.Script.get("Companion",{}).get("InstructionPointer",-1))
		if live.Ride.Customers>old.Ride.Customers and live.Ride.Takings>old.Ride.Takings:
			if not live.Script.has("Companion"): return stop("door state saved")
			if suffix=="H" and not await save_checkpoint("B"): return
			print("WORLD_BUG_OK ",suffix," ",loader.ParkTurn," ",live.Ride.Customers," ",live.Ride.Takings," ",live.Ride.get("Queue",[]).size())
			quit(0)
			return
	stop("Insecticide paid passengers")
