# One original Space checkpoint per isolated bench profile. Run twice. The
# second profile must contain only the Z checkpoint saved in the first run.
# For the first pass, WORLD_ZOB_TILES is rideX,rideY,emptyX,emptyY in the
# same park-local coordinates used by test_world_keys.world_tile.
extends "res://tools/test_world_crowd.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 1:
		quit(2)
		return
	out = args[0]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	var folder := "user://saves/OpenTP/space/"
	var paths := []
	for name in DirAccess.get_files_at(folder):
		if name.ends_with(".otpsave"): paths.append(folder+name)
	if paths.size()!=1: return stop("one Space checkpoint in test profile")
	var disk = JSON.parse_string(FileAccess.get_file_as_string(paths[0]))
	if not disk or not disk.Objects.any(func(o):return o.TypeId==3109):
		return stop("build Tubes Of Zob before this check")
	# The campaign list spans all four parks, even with one Space save.
	var suffix:String=paths[0].get_basename().right(1)
	if not await resume_world("space",suffix):return
	if book()!=prior_book:return stop("Space wallet after load")
	var prior = disk.Objects.filter(func(o):return o.TypeId==3502)
	var now = JSON.parse_string(loader.CapturePark())
	if prior.size()==1:
		var after = now.Objects.filter(func(o):return o.TypeId==3502)
		if prior!=after: return stop("independent extension restored exactly once")
		shot("03_restored")
		print("WORLD_ZOB_COLD_OK ",after)
		quit(0)
		return
	if prior.size()!=0: return stop("no extra tube before the first purchase")
	var coords := OS.get_environment("WORLD_ZOB_TILES").split(",",false)
	if coords.size()!=4: return stop("WORLD_ZOB_TILES=rideX,rideY,emptyX,emptyY")
	var ride_tile := Vector2i(int(coords[0]),int(coords[1]))
	var free_tile := Vector2i(int(coords[2]),int(coords[3]))
	if not await world_tile(ride_tile): return
	await frames(8)
	var buy: Button = control("RideAddon3502")
	if not buy or buy.disabled or not "800" in buy.text: return stop("researched Zob extension at 800")
	shot("01_offer")
	if not await use(buy,"purchase Tube extension"): return
	var cash := int(loader.ParkBalance)
	if not await world_tile(ride_tile): return
	await frames(4)
	now = JSON.parse_string(loader.CapturePark())
	if int(loader.ParkBalance)!=cash or now.Objects.any(func(o):return o.TypeId==3502):
		return stop("occupied square must be refused without a charge")
	if not await world_tile(free_tile): return
	await frames(8)
	now = JSON.parse_string(loader.CapturePark())
	var extras = now.Objects.filter(func(o):return o.TypeId==3502)
	if extras.size()!=1 or extras[0].get("PhotoParent")!=null or not extras[0].get("Queue",[]).is_empty():
		return stop("one standalone extra with no queue or photo link")
	if cash-int(loader.ParkBalance)!=800: return stop("one 800 payment, choose a quiet checkpoint for cash comparison")
	shot("02_bought")
	if not await save_checkpoint("Z"): return
	print("WORLD_ZOB_OK ",extras)
	quit(0)
