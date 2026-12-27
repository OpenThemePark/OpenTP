# Second pass, same profile as test_advisor_history.gd. -- <empty capture dir>
extends "res://tools/test_advisor_resume.gd"

func use(node: Control, name: String) -> bool:
	if name != "park": return await super.use(node, name)
	var folder := "user://saves/%s/science" % player
	var files := DirAccess.get_files_at(folder)
	if files.size() != 1: return stop("single named checkpoint H")
	var saved = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join(files[0])))
	var live = JSON.parse_string(loader.CapturePark())
	if saved.Turn != live.Turn or not saved.VisitorState.has("Advisor") or saved.VisitorState.Advisor != live.VisitorState.get("Advisor"):
		return stop("T0 advisor history, scan position and remaining delay")
	var first := int(saved.VisitorState.Advisor.Presented[0].Turn)
	var expected := first + 5 * 290 # four suppressed scans, then second variant
	log_step("T0", "no speech", str(live.VisitorState.Advisor))
	while not active(2):
		var dialogue := loader.get_node_or_null("AdvisorDialogue") as CanvasLayer
		if dialogue and dialogue.visible: return stop("unexpected speech after reload")
		if loader.ParkTurn > expected + 1 or frame > 15000: return stop("missing second waiting hint")
		await frames(1)
	var next = JSON.parse_string(loader.CapturePark()).VisitorState.Advisor.Presented[0]
	if next.Turn != expected or next.ResponseId != 1 or next.History.PresentationCount10 != 2 or next.History.VariantIndex04 != 1:
		return stop("first eligible repeat at original scan phase")
	if not await check_advice(2, "10_second_waiting"): return false
	if failed: return stop("capture")
	print("TEST PASS advisor reload SP_0001 to SP_0002 turns ", first, " -> ", next.Turn)
	quit(0)
	return false
