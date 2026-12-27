# Resume Science after challenge 21 and return to the Water objectives.
extends "res://tools/test_polar_resume.gd"

func check_promotion() -> bool:
	var m=root.find_child("ParkMissions",true,false)
	if m.Number!=14 or m.Here or m.GoldenTickets!=4 or m.PromotionLevel!=5 or m.ChallengeStage(21)!=4 or m.SharesOwned!=10900:return stop("promotion 5 in Science")
	var science=JSON.parse_string(loader.CapturePark())
	var r= science.VisitorState.Rides.filter(func(a):return a.TypeId==1180)
	if r.size()!=1 or r[0].Ride.Customers<1 or r[0].Ride.Takings!=r[0].Ride.Customers*30:return stop("Log Mill settlement")
	await frames(120)
	if not await travel("water","AtlasNext",3):return false
	await frames(120)
	if m.Number!=14 or not m.Here or m.GoldenTickets!=4 or m.PromotionLevel!=5 or m.ChallengeStage(21)!=4:return stop("promotion 5 in Water")
	shot("118_return")
	if not await save_checkpoint("V"):return false
	if not await use(control("giz_park"),"park"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"): return false
	var price: SpinBox = control("Price")
	if not price or not await use(price.get_line_edit(),"admission"): return false
	await key(KEY_HOME)
	for i in 3: await key(KEY_DELETE)
	await key(KEY_3,51)
	await key(KEY_8,56)
	await key(KEY_ENTER)
	if price.value!=38: return stop("admission 38")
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
		await click(Vector2(rect.end.x-2,rect.get_center().y))
		if slider.value!=100:return stop("price 100")
		if i<2 and not await use(dialog.find_child("next",true,false),"next ride"): return false
	await frames(8)
	if not await use(control("Done"),"done"):return false
	if not await save_checkpoint("L"):return false
	print("MILL_OK prices")
	return true
