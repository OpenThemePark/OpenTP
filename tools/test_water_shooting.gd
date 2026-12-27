extends "res://tools/test_science_capacity.gd"

func play_expanded(m,_park):
	await frames(120)
	if m.Number!=14 or not m.Here or m.GoldenTickets!=2:return stop("Water mission 14")
	var visitors=loader.get_node("visitors")
	if not visitors.ResearchDone(2300):
		if not await use(control("giz_attract"),"attractions"):return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"):return
		if not await use(control("ResearchStart"),"start"):return
		var projects:Tree=control("ResearchProjects")
		var selected: TreeItem
		for row in projects.get_root().get_children():
			if row.get_text(0)=="Shooting Gallery":selected=row
		if not selected or not await choose_row(projects,selected):return stop("Shooting Gallery")
		if not await use(control("ResearchConfirm"),"confirm project"): return
		if not await use(control("ResearchDone"),"leave lab"):return
		if not await until(func():return visitors.ResearchDone(2300),4500,"research shooting gallery"):return
		if not await save_checkpoint("A"):return
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,4)
	var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
	if not await polar_buy(cursor,"Showcase",["shoot","penguin"],2300,26,[48,49,50,51,46,47,45,41,57,58,59],[28,29,24]):return
	shot("106_shoot")
	if not await save_checkpoint("B"):return
	for i in 50:
		await frames(36)
		if i%6==0:log_step("sideshow",str([m.ChallengeStage(12),m.ChallengeValue(12)]),visitors.Describe())
		if m.ChallengeStage(12)==1:break
	if not await take_offer(m,12,"sideshow"):return
	for i in 100:
		await frames(36)
		if i%6==0:log_step("sideshow",str([m.ChallengeStage(12),m.ChallengeValue(12)]),visitors.Describe())
		if m.ChallengeStage(12) in [4,5]:break
	if not await save_checkpoint("C"):return
	if m.ChallengeStage(12)!=4 or m.GoldenTickets!=4:return stop("twenty customers")
	print("WATER_SHOOTING four tickets")
	quit(0)
