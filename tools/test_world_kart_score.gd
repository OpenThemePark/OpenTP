# One legal settings change crosses the World ticket threshold.
# U is the existing 24-section Dino Karts from test_world_kart.gd.
extends "res://tools/test_world_kart.gd"

func run():
	var args := OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["score","verify"]:
		quit(2)
		return
	player="OpenTP"
	out=args[-1]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby(): return
	var cold := args[0]=="verify"
	if not await resume_world("jungle","K" if cold else "U"): return
	if not check_kart(): return
	var original:Dictionary=book()
	if (int(original.Global)&2) != (2 if cold else 0): return stop("expected kart ticket ownership")
	var keys:=int(loader.WorldKeys)
	var balance:=int(loader.WorldTickets)
	if not await inspect_dino(): return
	if cold:
		if not settings_are(70,4,91): return
		if not await use(control("Done"),"close kart"): return
		if not await await_review(2): return
		if book()!=original or loader.WorldTickets!=balance or loader.WorldKeys!=keys:
			return stop("kart ticket remains unique after cold reload")
		shot("05_cold")
	else:
		if not settings_are(60,3,63): return
		if not await use(control("DurationMore"),"one more lap"): return
		if not settings_are(60,4,78): return
		for i in 9:
			if not await use(control("SpeedMore"),"speed "+str(61+i)): return
		if not settings_are(69,4,90): return
		shot("01_threshold")
		if not await use(control("Done"),"close at 90"): return
		if not await await_review(1): return
		if book()!=original or loader.WorldTickets!=balance: return stop("no ticket at excitement 90")
		if not await inspect_dino(): return
		if not settings_are(69,4,90): return
		if not await use(control("SpeedMore"),"speed 70"): return
		if not settings_are(70,4,91): return
		shot("02_above")
		if not await use(control("Done"),"close at 91"): return
		if not await await_review(1): return
		var expected:=original.duplicate(true)
		expected.Global=float(int(original.Global)|2)
		if book()!=expected or loader.WorldTickets!=balance+1 or loader.WorldKeys!=keys:
			return stop("one global kart flag and one more unspent ticket")
		shot("03_ticket")
		if not await await_review(2): return
		if book()!=expected or loader.WorldTickets!=balance+1: return stop("no duplicate kart ticket")
		if not await save_checkpoint("K"): return
		shot("04_saved")
	print("WORLD_KART_",args[0].to_upper(),"_OK ",loader.ParkTurn," ",loader.WorldKeys," ",loader.WorldTickets," ",JSON.stringify(book()))
	quit(1 if failed else 0)

func inspect_dino() -> bool:
	for p in [Vector2i(82,17),Vector2i(81,17),Vector2i(83,17)]:
		if not await world_tile(p): return false
		await frames(8)
		if control("Ride"): break
	return control("Ride")!=null or stop("Dino Karts controls")

func settings_are(speed:int,duration:int,score:int) -> bool:
	var panel:=control("Ride")
	if not panel: return stop("visible ride dialog")
	var speed_slider:HSlider=panel.find_child("Speed",true,false)
	var laps:HSlider=panel.find_child("Duration",true,false)
	var info:Label=panel.find_child("State",true,false)
	if not speed_slider or not laps or not info: return stop("kart settings and score")
	var rides:Array=kart_state().VisitorState.Rides.filter(func(r):return r.TypeId==1150)
	print("WORLD_KART_SETTING ",loader.ParkTurn," ",speed_slider.value," ",laps.value," ",info.text," speed ",rides[0].Speed)
	if speed_slider.value!=speed or laps.value!=duration or rides[0].Speed!=speed or rides[0].Script.Machine.Variables[3]!=duration:
		return stop("settings applied to Dino Karts controller")
	return info.text.contains("excitement %d,"%score) or stop("native Dino Karts score "+str(score))

func await_review(count:int) -> bool:
	var target:=int(floori(loader.ParkTurn/100.0)+count)*100
	if not await until(func():return loader.ParkTurn>=target,900,"ticket review "+str(target)): return false
	print("WORLD_KART_REVIEW ",loader.ParkTurn," ",loader.WorldKeys," ",loader.WorldTickets," ",JSON.stringify(book()))
	return true
