# Replay train from Science B, then resume C in a new process.
extends "res://tools/test_campaign_replay.gd"

func doors() -> bool:
	for col in [51,54]:
		var tile=loader.find_child("path_27_%d_*"%col,true,false)
		if not tile:return stop("path at entrance "+str(col))
		var tex=str(tile.get_meta("dbg_path_texture_suffix","")).to_lower()
		var turns=int(tile.get_meta("dbg_path_rotation_turns",-1))
		print("SCIENCE_DOOR ",col," ",tex," ",turns)
		if "end" not in tex or turns!=2:return stop("door-facing path "+str(col))
	shot("door_paths")
	return true

func room_and_hire(training:bool,trainee:="Gardener") -> bool:
	if not await super.room_and_hire(training,trainee):return false
	return doors()

func finish_training() -> bool:
	if not doors():return false
	return await super.finish_training()
