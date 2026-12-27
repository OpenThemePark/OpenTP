# Test a cheaper Water park after the balance goal.
extends "res://tools/test_polar_expansion.gd"

func play_expanded(m,park):
	if await invite(m,park):
		print("WATER_INVITE complete")
		quit(0)

func invite(m,park) -> bool:
	await frames(120)
	if m.Number!=14 or not m.Here or m.PromotionLevel!=5 or m.GoldenTickets!=4 or park.Account.Balance<90000:return stop("Water balance after the promotion")
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"): return false
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return false
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_1,49)
	await key(KEY_0,48)
	await key(KEY_ENTER)
	if price.value!=10: return stop("admission 10")
	await key(KEY_ESCAPE)
	for i in 4: await key(KEY_DOWN)
	await pan(KEY_Z,9)
	shot("92_recovered")
	print("WATER promotion 5")
	if not await tile(Vector2i(55,30)):return false
	await frames(12)
	shot("93_ride")
	for i in 3:
		var dialog=control("Ride")
		if not dialog:return stop("ride dialog")
		var slider: HSlider = dialog.find_child("Price",true,false)
		if not slider: return stop("price slider")
		log_step("ride_price",str(i),str(slider.value))
		var rect=slider.get_global_rect()
		await click(Vector2(rect.position.x+2,rect.get_center().y))
		if slider.value>2:return stop("low price")
		if i<2 and not await use(dialog.find_child("next",true,false),"next ride"): return false
	await frames(8)
	if not await use(control("Done"),"done"):return false
	if not await save_checkpoint("D"):return false
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"):return false
	if not await use(control("ResearchStart"),"start"):return false
	var projects:Tree=control("ResearchProjects")
	for row in projects.get_root().get_children():print("WATER RESEARCH ",row.get_text(0))
	shot("122_options")
	await key(KEY_ESCAPE)
	await key(KEY_ESCAPE)
	var visitors=loader.get_node("visitors")
	for i in 152:
		await frames(36)
		if i%10==0:log_step("invitation",str(m.AwaitingStart),visitors.Describe())
		if m.AwaitingStart:break
	if not await save_checkpoint("E"):return false
	return true
