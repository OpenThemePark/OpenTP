# World, continuation of world74b. Read-only observations and normal UI inputs.
extends "res://tools/test_world_keys.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] != "profit":
		quit(2)
		return
	out = args[-1]
	player = "OpenTP"
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	if not wallet(2,2,1,17,0): return
	if not await verify_lobby(2): return
	if not await enter_park("jungle"): return
	# Existing achievements stay in the profile when a new park is entered.
	if loader.WorldAdmissions!=0 or loader.WorldLocalTickets!=1: return stop("Jungle retains original ticket")
	branch = "route"
	if not await grow(JUNGLE): return
	if not await set_ride_prices(): return
	if loader.WorldAdmissions!=0: return stop("prices set before first bus")
	if not await staff_at("Mechanic",Vector2i(44,ROAD)): return
	if not await staff_at("Mechanic",Vector2i(52,ROAD)): return
	var peak := 0
	var last := -1
	while loader.ParkTurn<8100:
		await frames(1)
		if last == loader.ParkTurn: continue
		last = loader.ParkTurn
		peak = maxi(peak,park_visitors.OnFootCount)
		if last%500 == 0: report()
		if (loader.WorldLocalTickets & 16)==0: continue
		var d = JSON.parse_string(loader.CapturePark())
		report()
		if last%100!=0 or d.Account.ProfitThisYear<=15000 or d.VisitorState.Sales<=0:
			return stop("Jungle paid profit above threshold on first review")
		if not wallet(2,3,17,17,0): return
		shot("03_profit")
		if not await save_checkpoint("P"): return
		if not await return_to_islands(): return
		if not await verify_lobby(2) or not wallet(2,3,17,17,0): return
		print("WORLD_VOLUME_PROFIT_OK ",last," ",d.Account.ProfitThisYear," peak ",peak," ",loader.WorldKeys," ",loader.WorldTickets)
		quit(0)
		return
	report()
	stop("no Jungle annual profit ticket before year close")

# Same fares and ordinary gate controls as test_world_second_key, in Jungle.
func open_gate(_amount:int) -> bool:
	return await super.open_gate(20)

func book():
	return JSON.parse_string(FileAccess.get_file_as_string("user://saves/OpenTP/world-tickets.json")).Book

func wallet(keys:int,balance:int,jungle:int,hallow:int,fantasy:int) -> bool:
	var b = book()
	print("WORLD_VOLUME_WALLET ",JSON.stringify(b))
	if [int(b.Jungle),int(b.Hallow),int(b.Fantasy),int(b.Space),int(b.Spent)] != [jungle,hallow,fantasy,0,1]:
		return stop("preserve earlier awards and the one purchase")
	if loader.WorldKeys!=keys or loader.WorldTickets!=balance:
		return stop("wallet and earned keys")
	return true

func staff_at(role:String,point:Vector2i,optional:=false) -> bool:
	var before = JSON.parse_string(loader.CapturePark()).Staff.size()
	for attempt in 4:
		if not await use(control("giz_staff"),"staff"): return false
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"hire"): return false
		if not await use(control(role),"World "+role): return false
		var candidates: Tree = control("Candidates")
		if not candidates or not candidates.get_root() or not candidates.get_root().get_first_child():
			await key(KEY_ESCAPE)
			await frames(260)
			continue
		var candidate := candidates.get_root().get_first_child()
		if not await choose_row(candidates,candidate): return false
		if not await use(control("Hire"),"hire "+role): return false
		if not await world_tile(point): return false
		await frames(10)
		var roster = JSON.parse_string(loader.CapturePark()).Staff
		if roster.size()!=before+1 or not roster.any(func(s):return s.Role==role and s.has("WorldGrade")):
			return stop("hired "+role+" on "+str(point))
		print("WORLD_VOLUME_HIRE ",role," ",point," total ",roster.size())
		return true
	return optional or stop("World hiring pool "+role)
