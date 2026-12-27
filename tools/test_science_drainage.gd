# Travel from Arabian G with all six prizes. Keep the existing Science qualifications.
extends "res://tools/test_arabian_scorpions.gd"

func build(m,park):
	var shares=14300 if m.ChallengeStage(27)==4 else 13850
	if m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=shares:return stop("six trophies before departure")
	if not await travel("water","AtlasPrevious",3):return
	await frames(120)
	if not await travel("science","AtlasPrevious",4):return
	await frames(120)
	if m.Here or m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=shares:return stop("global campaign in Science")
	var staff=JSON.parse_string(loader.CapturePark()).Staff
	if staff.filter(func(p):return p.Role=="Gardener").size()!=4:return stop("four original gardeners")
	for name in ["wateride","tourride"]:
		var site=loader.get_node("rides/"+name)
		var cells=site.get_meta("special_footprint",[])
		print("DRAINAGE site ",name," ",site.global_position," ",cells.size()," ",cells.filter(func(t):return loader.ParkShadeAt(t)>0).size()," ",cells.slice(0,5))
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	if not await hire_at("Gardener",Vector2i(52,27)):return
	await frames(24)
	if not await train_courses([[10,4,10]]):return
	for i in 120:
		await frames(40)
		staff=JSON.parse_string(loader.CapturePark()).Staff
		if staff.any(func(p):return p.Role=="Gardener" and p.Ability==10):break
	var skills=staff.filter(func(p):return p.Role=="Gardener").map(func(p):return int(p.Ability))
	skills.sort()
	print("DRAINAGE skills ",skills)
	if skills!=[10,12,13,13,14] or not staff.any(func(p):return p.Role=="Mechanic" and p.Ability==2):return stop("existing abilities and drainage")
	if m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=shares:return stop("no unearned rewards")
	if not await save_checkpoint("H"):return
	print("DRAINAGE ready ",loader.ParkTurn," ",loader.ParkBalance," ",m.ChallengeStage(8)," ",m.ChallengeStage(22))
	quit(1 if failed else 0)
