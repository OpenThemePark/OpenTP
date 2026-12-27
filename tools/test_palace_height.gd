# Same Inc mission 17 route as test_palace_coaster, beginning at inc17bx/A.
# Lift only the western support and descend to the original final support.
extends "res://tools/test_palace_coaster.gd"

func support_click(draft,goal:Vector2i,loop:bool) -> bool:
	var lift:=goal==Vector2i(74,35)
	if lift:
		for i in 3:await key(KEY_PAGEUP)
	if not await super.support_click(draft,goal,loop):return false
	if lift:
		for i in 3:await key(KEY_PAGEDOWN)
	return true

func check_palace(site,m,park) -> bool:
	if not super.check_palace(site,m,park):return false
	var train=loader.TrainOf(site)
	var peak=float(train.get_meta("track_height",0.0))
	var circuit=park.Objects.filter(func(o):return o.TypeId==3180)[0].Track
	var raised=circuit.Pylons.filter(func(p):return p.Level==3)
	print("PALACE rail ",peak," height award ",m.HasAward(0)," raised ",raised)
	if raised.size()!=1 or raised[0].X!=8 or raised[0].Y!=-4:return stop("one high western support")
	if peak<110:return stop("height threshold")
	return true
