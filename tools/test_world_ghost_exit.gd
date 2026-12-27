# World, Halloween. Run the existing Q -> T repair with an extra refused
# purchase at the original position, then retry with the same cursor.
extends "res://tools/test_world_hallow_reopen.gd"

var checked_fence:=false

func world_tile(point:Vector2i)->bool:
	if point==Vector2i(8,29) and not checked_fence:
		if not wanted_title.is_empty():return stop("raw position for Ghost Ship")
		var before:=read_jungle()
		var tool:int=cursor.get("_tool")
		if before.Objects.size()!=11 or before.Objects.any(func(o):return o.TypeId==2117):
			return stop("old ship removed first")
		# The body at this anchor is free. Only the exit tile hits the fence.
		if not await super.world_tile(Vector2i(8,30)):return false
		await frames(6)
		var denied:=read_jungle()
		if denied.Objects!=before.Objects or denied.Paths!=before.Paths or denied.VisitorState.Rides.size()!=11:
			return stop("blocked exit must refuse purchase without disturbing the park")
		if cursor.get("_tool")!=tool:return stop("keep the placement cursor on refusal")
		# Other customers still pay while the cursor is active.
		print("HALLOW_FENCE_REFUSED ",denied.Turn," balances ",before.Account.Balance," ",denied.Account.Balance)
		shot("10_rejected")
		checked_fence=true
	return await super.world_tile(point)

func move_ghost(start:Dictionary)->bool:
	if not await super.move_ghost(start):return false
	return checked_fence or stop("exercise rejected and accepted Ghost Ship positions")
