# Replay after the first two local admission tickets and a single Jungle purchase.
# Use the same profile, start a new Halloween and set fares before the first bus.
extends "res://tools/test_world_keys.gd"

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
	if loader.WorldKeys!=1 or loader.WorldTickets!=1: return stop("two awards and one spent")
	if not await verify_lobby(1): return
	if not await enter_park("hallow"): return
	if loader.WorldLocalTickets!=1 or loader.WorldAdmissions!=0: return stop("fresh park with earlier award")
	branch = "route"
	if not await grow(HALLOW): return
	if not await set_ride_prices(): return
	if loader.WorldAdmissions!=0: return stop("set fares before opening day visitors")
	if not await earn_third(): return
	if (loader.WorldLocalTickets & 16)==0: return stop("annual profit ticket")
	var snapshot = JSON.parse_string(loader.CapturePark())
	for ride in snapshot.VisitorState.Rides:
		print("WORLD_USE ",ride.TypeId," ",ride.Ride.Customers," ",ride.Ride.Takings)
	if not await save_checkpoint("K"): return
	if not await return_to_islands(): return
	if not await verify_lobby(2): return
	print("WORLD_KEY_OK ",loader.WorldKeys," ",loader.WorldTickets)
	quit(0)
