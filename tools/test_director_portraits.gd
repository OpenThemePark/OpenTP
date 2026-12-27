# Resume the Water checkpoint Z. Exercise the five letter portraits with
# normal clicks, including interrupted speech and dismissal during playback.
extends "res://tools/test_water_whale.gd"

func play_expanded(m, park):
	await frames(120)
	if m.Number != 17 or m.ChallengeStage(26) != 4: return stop("Water after photographs")
	if not await use(control("giz_park"), "park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[3], "objectives"): return
	if not await use(control("mission_challenges"), "challenges"): return
	var tree: Tree = control("mission_offers")
	if tree == null: return stop("challenge list")
	for example in [[0,3,1093], [1,2,1034], [3,4,1054], [4,5,1106], [10,6,1078]]:
		var item := tree.get_root().get_child(example[0])
		await scroll_to_challenge(tree, item)
		var point := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(item,0).get_center()
		if not tree.get_global_rect().has_point(point): return stop("visible row " + str(example[0]))
		var title := item.get_text(0)
		await click(point)
		await frames(4)
		if loader.has_node("ChallengeSender"): return stop("silent while changing inactive letters")
		if not await use(control("mission_voice"), "replay " + title): return
		var sender = control("mission_portrait")
		var voice = loader.get_node_or_null("WindowSpeech")
		var advisor = loader.get_node_or_null("AdvisorDialogue")
		if not sender or not sender.texture or not sender.is_visible_in_tree() or sender.get_meta("sender",0) != example[1] or not voice or voice.get_meta("speech",0) != example[2]:
			return stop("sender or speech for " + title)
		if not voice or not voice.playing or (advisor and advisor.visible): return stop("one active voice")
		if loader.has_node("ChallengeSender"): return stop("duplicate portrait during replay")
		var box: Rect2 = sender.get_global_rect()
		if not root.get_visible_rect().encloses(box): return stop("letter portrait on screen")
		print("PORTRAIT ",example," ",title," ",voice.stream.get_length()," ",box)
		shot("sender_" + str(example[1]))
	if not await use(control("mission_dismiss"), "dismiss during playback"): return
	if loader.has_node("ChallengeSender") or loader.get_node("WindowSpeech").playing: return stop("dismiss speaker and sound")
	if m.SharesOwned != 13250 or m.GoldenTickets != 2 or park.Turn != 38088: return stop("unchanged reward")
	print("PORTRAIT dismissed")
	quit(0)
