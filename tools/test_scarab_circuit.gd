# I in Arabian. Shift the oracle rectangle two cells west to avoid the rocky ridge.
extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	var site=loader.get_node("rides/gokarts")
	if m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=13850 or not ready_for_track(park):return stop("Scarabs prerequisites")
	await centre_palace(Vector2(19,68))
	if not await open_palace(site):return
	var draft=root.find_child("KartBuilder",true,false)
	if not draft:return stop("kart editor")
	if draft.IsSectionAvailable(17,63) or draft.IsSectionAvailable(18,63):return stop("clear approach to both doors")
	shot("209_scarab_start")
	if not await tile(Vector2i(16,65)):return
	if draft.SectionCount!=2:return stop("station protected")
	for row in [[24,65,5],[24,77,11],[8,77,19],[8,65,25],[14,65,28]]:
		var goal=Vector2i(row[0],row[1])
		await centre_palace(Vector2(goal))
		if not await tile(goal):return
		print("SCARAB section ",goal," count ",draft.SectionCount," complete ",draft.Complete," end ",draft.LastSection," price ",draft.Price)
		if draft.SectionCount!=row[2] or draft.Complete!=(row[2]==28):
			shot("210_blocked")
			return stop("section "+str(goal))
	await key(KEY_BACKSPACE)
	if draft.SectionCount!=27 or draft.Complete:return stop("reopen the last section")
	if not await tile(Vector2i(14,65)):return
	if not draft.Complete:return stop("close the circuit again")
	await centre_palace(Vector2(19,70))
	await frames(12)
	shot("211_scarab_rail")
	if site.has_meta("footprint") or m.GoldenTickets!=3:return stop("no purchase while editing")
	await complete_route(m,site,draft)

func complete_route(m,site,draft):
	await key(KEY_ESCAPE)
	await frames(12)
	if site.has_meta("footprint") or m.GoldenTickets!=3 or root.find_child("KartBuilder",true,false) or loader.get_node_or_null("CircuitDraft"):return stop("cancel route")
	if m.ChallengeStage(27)!=0:return stop("no offer for a draft")
	print("SCARAB cancelled ",loader.ParkTurn," ",m.GoldenTickets)
	quit(1 if failed else 0)
