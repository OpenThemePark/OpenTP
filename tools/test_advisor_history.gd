# First pass, fresh profile. -- queue Astra <empty capture dir>
# The regular park replay builds Bellows and keeps the entrance closed.
extends "res://tools/test_park_advisor.gd"

func check_advice(speech: int, step: String) -> bool:
	if not await super.check_advice(speech, step): return false
	var state = JSON.parse_string(loader.CapturePark()).VisitorState.get("Advisor")
	if speech != 1 or not state or state.Presented.size() != 1:
		return stop("one recorded waiting hint")
	var item = state.Presented[0]
	if item.ResponseId != 1 or item.History.VariantIndex04 != 0 or item.History.PresentationCount10 != 1:
		return stop("waiting hint first variant")
	if not await save_checkpoint("H"): return false
	if failed: return stop("capture")
	print("TEST PASS advisor checkpoint after SP_0001 at turn ", item.Turn)
	quit(0)
	return false
