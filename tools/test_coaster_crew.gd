# A, Arabian: keep the existing abilities while training a second mechanic
# for SkillSet[5].Num = 2 at the 3180 site. Use the four-award N checkpoint.
extends "res://tools/test_arabian_scorpions.gd"

func ready_for_track(park):
	var staff = park.Staff.filter(func(p):return p.Role=="Mechanic")
	return staff.any(func(p):return p.Ability==2) and staff.filter(func(p):return p.Ability==6).size()>=2

func build(m,park):
	if m.Awards!=4 or m.SharesOwned!=13250 or m.GoldenTickets!=2:return stop("four awards before the coaster")
	if not ready_for_track(park):
		if not await hire_at("Mechanic",Vector2i(44,26)):return
		await frames(24)
		var team=JSON.parse_string(loader.CapturePark()).Staff.filter(func(p):return p.Role=="Mechanic")
		if team.size()!=5 or team.back().Ability!=0:return stop("new mechanic")
		print("CREW hired ",team.back().Experience)
		if not await train_courses([[1,4,6]]):return
		if not await until(func():return ready_for_track(JSON.parse_string(loader.CapturePark())),6000,"second six"):return
		if not await save_checkpoint("A"):return
	var current=JSON.parse_string(loader.CapturePark())
	var team_now=current.Staff.filter(func(p):return p.Role=="Mechanic")
	if not ready_for_track(current) or not team_now.any(func(p):return p.Ability==3) or not team_now.any(func(p):return p.Ability==5):
		return stop("all existing skills kept")
	if m.Awards!=4 or m.SharesOwned!=13250 or m.GoldenTickets!=2:return stop("no unearned reward")
	var site=loader.get_node("rides/apcoast")
	var cells=site.get_meta("special_footprint",[])
	print("CREW ready ",loader.ParkTurn," ",team_now.map(func(p):return p.Ability)," footprint ",cells.size()," lit ",cells.filter(func(t):return loader.ParkShadeAt(t)>0).size()," ",site.global_position)
	shot("196_team")
	quit(1 if failed else 0)
