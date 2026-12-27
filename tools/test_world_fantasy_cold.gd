# Cold launch on a copy of the earned three-key profile.
extends "res://tools/test_world_fantasy_volume.gd"

func run():
	var args := OS.get_cmdline_user_args()
	out=args[-1]
	player="OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if loader.WorldKeys != 3 or loader.WorldTickets != 6: return stop("three keys, six unspent tickets")
	var before=book()
	shot("three_keys")
	if not await resume_world("fantasy","G"): return
	if book()!=before or loader.WorldLocalTickets!=16: return stop("Fantasy keeps its earned ticket")
	shot("fantasy_loaded")
	print("WORLD_KEY_COLD_OK ",loader.WorldKeys," ",loader.WorldTickets)
	quit(0)
