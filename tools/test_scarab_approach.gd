# G in Arabian, make a walking route to the Scarabs without blocking the track.
extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	if not ready_for_track(park) or m.Awards!=6 or m.GoldenTickets!=3 or m.SharesOwned!=13850:return stop("Scarabs crew and progress")
	var site=loader.get_node("rides/gokarts")
	var cells=site.get_meta("special_footprint",[])
	print("SCARAB site ",site.global_position," ",site.rotation_degrees," ",cells," origin ",loader.ParkShadeOrigin," lit ",cells.filter(func(t):return loader.ParkShadeAt(t)>0).size())
	if cells.is_empty() or cells.any(func(t):return loader.ParkShadeAt(t)<1):return stop("site revealed")
	if not await use(label_button(["Path","Chemin"]),"path"):return
	for leg in [[40,66,40,67],[40,67,34,67],[34,67,28,67],[28,67,28,64],[28,64,26,64],[26,64,26,62],[26,62,18,62]]:
		if not await stroke(leg):return
	if not await use(label_button(["Select","Sélection"]),"select"):return
	await centre_palace(Vector2(19,68))
	shot("208_scarabs")
	if site.has_meta("footprint") or m.GoldenTickets!=3:return stop("path only")
	if not await save_checkpoint("I"):return
	print("SCARAB path ",loader.ParkTurn," ",loader.ParkBalance," ",m.ChallengeStage(27))
	quit(1 if failed else 0)
