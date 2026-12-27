# A playable checkpoint before the first gate hint. Use a fresh queue profile.
extends "res://tools/test_campaign_replay.gd"

func use(node: Control, name: String) -> bool:
	if name!="park":return await super.use(node,name)
	if not await save_checkpoint("A"):return false
	var data = JSON.parse_string(loader.CapturePark())
	if data.GateOpenRequested or data.Objects[0].TypeId!=1100:return stop("Bellows before opening")
	print("ADVISOR checkpoint ",data.Turn)
	quit(1 if failed else 0)
	return false
