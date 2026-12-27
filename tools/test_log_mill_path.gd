extends "res://tools/test_log_mill.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=14 or m.Here or m.PromotionLevel!=4 or m.GoldenTickets!=3:return stop("mission 14 Science")
	await frames(120)
	var site=loader.get_node("rides/logmill")
	var train=loader.TrainOf(site)
	if not train or train.get_meta("track_excitement",0)<60 or m.ChallengeValue(21)<60:return stop("mill rating")
	for ob in loader.get_node("obstacles").get_children():
		if ob.has_meta("bridge_deck"):print("DECK ",ob.name," ",ob.has_meta("obstacle_open")," ",ob.get_meta("bridge_deck"))
	for y in range(25,63):
		var line=""
		for x in range(15,86):
			var t=Vector2i(y+4,x)
			line+=("B" if loader.IsOpenDeck(t) else "." if loader.CanWalkAt(loader.MapTileCentre(t)) else "#")
		print("BASIN ",y," ",line)
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_D,18)
	await pan(KEY_Z,38)
	shot("113_mill_restored")
	if not await use(label_button(["Path","Chemin"]),"path"):return false
	for line in [[71,61,71,55],[71,55,71,49],[71,49,64,49],[64,49,62,49],[62,49,62,43],[62,43,62,37],[62,37,58,37]]:
		if not await stroke(line):return false
	if not await use(label_button(["Select","Sélection"]),"select"):return false
	if not await save_checkpoint("P"):return false
	print("MILL_OK path ",m.ChallengeStage(21)," ",m.ChallengeValue(21))
	return true
