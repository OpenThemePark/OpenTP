# Same fresh Jungle campaign as test_world_land_ui.gd. The attempted purchase
# touches ordinary floor at both clicks but crosses a wall along its west edge.
extends "res://tools/test_world_land_ui.gd"

func choose_land()->bool:
	await centre_land(Vector2i(64,38))
	var before := fence()
	var cash:int = loader.ParkBalance
	if not await super.choose_land():return false
	if not await tile(Vector2i(59,33)) or not await tile(Vector2i(65,41)):return false
	await frames(8)
	var live=JSON.parse_string(loader.CapturePark())
	if fence()!=before or cash!=loader.ParkBalance or not live.get("LandPurchases",[]).is_empty():
		return stop("two blocked Jungle posts on west edge")
	shot("01_wall_refusal")
	print("WORLD_LAND_MASK_OK 59,35 59,37 ",cash," ",before.size())
	if not await use(label_button(["Select","Sélection"]),"cancel invalid purchase"):return false
	await centre_land(Vector2i(67,43))
	return await super.choose_land()
