# One new pocket park, created from the existing lobby without overwriting an
# earlier Jungle save. The profile already has eleven tickets, one spent.
extends "res://tools/test_world_fantasy_volume.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0]!="security":
		quit(2)
		return
	out=args[-1]
	player="OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not wallet(4,10,23,23,22): return
	var original=book()
	var island=loader.get_node("LobbyController")
	for i in 4:
		if island.SelectedPark=="space": break
		await key(KEY_RIGHT)
		await frames(36)
	if island.SelectedPark!="space": return stop("Space selected")
	shot("space_locked")
	await key(KEY_ENTER)
	await frames(40)
	if island.Phase!="Orbit" or loader.CurrentLevel!="lobby" or book()!=original:
		return stop("Space refused at four keys with no debit")
	print("WORLD_SPACE_REFUSED ",loader.WorldKeys," ",loader.WorldTickets)
	if not await enter_park("jungle"): return
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await use(label_button(["Path","Chemin"]),"short path"): return
	for point in [Vector2i(47,21),Vector2i(47,ROAD)]:
		if not await world_tile(point): return
	if not await use(label_button(["Select","Sélection"]),"select"): return
	if book()!=original: return stop("no security award without protection")
	for i in 3:
		if not await hire_team("Guard",[47]): return
		var review:int=(int(loader.ParkTurn/100)+2)*100
		while loader.ParkTurn<review and loader.WorldKeys==4: await frames(1)
		print("WORLD_GUARD ",i+1," turn ",loader.ParkTurn," ",JSON.stringify(book()))
		if loader.WorldKeys==5: break
	var expected=original.duplicate()
	expected.Secret=1.0
	if book()!=expected or loader.WorldKeys!=5 or loader.WorldTickets!=11:
		return stop("security coverage gives exactly one secret ticket")
	shot("security")
	await frames(600)
	if book()!=expected: return stop("no second payment on next scans")
	if not await save_checkpoint("S"): return
	if not await return_to_islands(): return
	if book()!=expected or not await verify_space(): return
	print("WORLD_VOLUME_SECURITY_OK ",JSON.stringify(book())," keys ",loader.WorldKeys," tickets ",loader.WorldTickets)
	quit(0)
