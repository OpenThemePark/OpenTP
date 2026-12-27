# Campaign Water after challenge 21. Advance only through the objectives panel.
extends "res://tools/test_polar_resume.gd"

func play_expanded(m,park):
	if m.Number!=14 and m.Number!=0:return stop("expected Water objective")
	await frames(120)
	if m.Number!=14 or not m.Here or m.PromotionLevel!=5 or m.GoldenTickets!=4 or m.ChallengeStage(21)!=4:return stop("promotion retained")
	if int(park.Account.AdmissionFee) not in [10,38]:return stop("park pricing")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,8)
	shot("119_water")
	var visitors=loader.get_node("visitors")
	for i in 200:
		await frames(16)
		if i%10==0:log_step("water objective",str(m.AwaitingStart),visitors.Describe())
		if m.AwaitingStart:break
		if i in [55,125,205,300]:
			if not await save_checkpoint(["O","P","Q","R"][[55,125,205,300].find(i)]):return
	if not await save_checkpoint("S"):return
	if not m.AwaitingStart:return stop("water target")
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3],"objectives"):return
	shot("120_ready")
	if not await use(control("mission_activate"),"proceed"):return
	if not await until(func():return m.Number==15,1200,"mission 15"):return
	await frames(120)
	shot("121_cliff")
	if not await save_checkpoint("T"):return
	print("WATER_GROWTH 15")
	quit(0)
