# Alternate approach from P. Open the other rides before Scorpions.
# Continue from X using test_arabian_scorpions.gd to open the arena.
extends "res://tools/test_arabian_scorpions.gd"

func build(m,park):
	if not park.Objects.any(func(o):return o.TypeId==3100):
		if not await use(label_button(["Path","Chemin"]),"path"):return
		for leg in [[40,26,40,36],[40,36,40,46],[40,46,40,56],[40,56,40,61],[40,61,40,66],[40,66,50,66],[50,66,59,66],[77,66,80,66],[80,66,80,62],[80,62,85,62]]:
			if not await stroke(leg):return
		if not await use(label_button(["Select","Sélection"]),"select"):return
		if not await expand():return
		if not await save_checkpoint("W"):return
		for i in 95:
			await frames(36)
			if i%6==0:
				var active=JSON.parse_string(loader.CapturePark())
				print("SCORPIONS crowd ",active.Turn," ",active.VisitorState.Visitors.People.size()," ",loader.get_node("visitors").Score)
				if active.VisitorState.Visitors.People.size()>=65:break
		if not await save_checkpoint("X"):return
		print("SCORPIONS ready")
		quit(0)
		return
	return stop("expected a park without the three new rides")
