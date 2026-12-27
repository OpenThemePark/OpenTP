# Fresh profile, queue Astra. Exercise a rejected purchase, the full ride
# connection, demolition while empty and a second purchase on the same site.
extends "res://tools/test_campaign_replay.gd"

func buy_bellows() -> bool:
	if not await super.use(control("giz_attract"),"attractions"):return false
	if not await super.use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return false
	await frames(10)
	var buy = root.find_children("*","Control",true,false).filter(func(b):return b.is_visible_in_tree() and b.tooltip_text=="Place selected object")
	if buy.size()!=1 or not await super.use(buy[0],"Bellows"):return stop("buy again")
	return true

func use(node: Control, name: String) -> bool:
	if name!="park":return await super.use(node,name)
	var built = JSON.parse_string(loader.CapturePark())
	print("EMPTY built ",built.Account.Balance," ",built.Paths.size()," ",built.Objects)
	if built.GateOpenRequested or built.Objects.size()!=1 or built.VisitorState.Rides.size()!=1:return stop("one ride before opening")
	var ride = built.VisitorState.Rides[0].Ride
	if not ride.Queue.is_empty() or ride.Customers!=0 or built.Objects[0].Queue.size()!=5 or built.Account.Balance!=48590:return stop("empty connected Bellows")
	if not await buy_bellows():return false
	if not await super.tile(Vector2i(54,35)):return false
	await frames(5)
	var denied = JSON.parse_string(loader.CapturePark())
	for field in ["Objects","Account","Paths"]:
		if denied[field] != built[field]:return stop("denied changed "+field)
	print("EMPTY denied ",denied.Account.Balance)
	if not await super.use(label_button(["Demolish","Démolir"]),"demolish"):return false
	for i in 2:
		if not await super.tile(Vector2i(54,35)):return false
	await frames(14)
	var cleared = JSON.parse_string(loader.CapturePark())
	print("EMPTY cleared ",cleared.Account.Balance," ",cleared.Paths.size()," ",cleared.Objects)
	if not cleared.Objects.is_empty() or not cleared.VisitorState.Rides.is_empty():return stop("no ride or queue")
	if cleared.Account.Balance != 49690 or cleared.Paths!=built.Paths:return stop("full refund except paid paths")
	shot("172_empty")
	if not await super.use(label_button(["Select","Sélection"]),"select"):return false
	if not await buy_bellows():return false
	if not await super.tile(Vector2i(54,35)):return false
	await frames(10)
	var rebuilt = JSON.parse_string(loader.CapturePark())
	if rebuilt.Objects.size()!=1 or rebuilt.Objects[0].TopLeft!=built.Objects[0].TopLeft or rebuilt.Objects[0].TypeId!=1100 or rebuilt.Account.Balance!=48690:return stop("rebuilt on same tile")
	print("EMPTY rebuilt ",rebuilt.Account.Balance)
	shot("173_rebuilt")
	quit(1 if failed else 0)
	return false
