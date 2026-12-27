# Resume the named Arabian J (after Water Z) or G (Best Security).
# All staff management uses the regular UI and two world clicks per patrol.
extends "res://tools/test_arabian_scorpions.gd"

func build(m, park):
	if m.SharesOwned != 13250 or m.GoldenTickets != 2 or m.ChallengeStage(26) != 4: return stop("Water rewards")
	if m.HasAward(4):
		if not guard(park) or not guard(park).PatrolPosition: return stop("lost guard patrol")
		await frames(320)
		if m.Awards != (4 if m.HasAward(2) else 3): return stop("distinct awards after restart")
		print("PATROL restored ",guard(park)," ",m.Awards)
		if m.HasAward(2):
			shot("169_arabian")
			quit(0)
			return
		if not await use(control("giz_attract"), "attractions"): return
		if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"): return
		if not await use(control("ResearchStart"), "start"): return
		var projects: Tree = control("ResearchProjects")
		for row in projects.get_root().get_children(): print("PATROL project ",row.get_text(0)," ",row.get_text(1))
		shot("168_projects")
		quit(0)
		return
	if not guard(park):
		if not await hire_at("Guard", Vector2i(44,26)): return
		await frames(32)
	if not guard(JSON.parse_string(loader.CapturePark())): return stop("guard hired")
	if not await patrol(Vector2i(42,25),Vector2i(46,27)): return
	await frames(320)
	if m.HasAward(4): return stop("small patrol cannot win")
	if not await save_checkpoint("C"): return
	if not await patrol(Vector2i(18,16),Vector2i(82,68)): return
	if not await until(func():return m.HasAward(4),550,"Best Security"): return
	if m.Awards != 3 or m.GoldenTickets != 2 or m.SharesOwned != 13250: return stop("award alone")
	if not await save_checkpoint("G"): return
	if not await use(control("giz_park"),"park"): return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"awards"): return
	await frames(15)
	shot("167_security")
	var panel: Control = control("AwardPanel")
	var labels := root.find_children("*","Label",true,false).filter(func(label):return label.is_visible_in_tree() and label.text=="Best Security")
	if labels.size()!=1 or not panel: return stop("award shown")
	var badge: TextureRect = labels[0].get_parent().get_child(1)
	if not badge.texture or not panel.get_global_rect().encloses(badge.get_global_rect()): return stop("badge visible")
	print("PATROL won ",loader.ParkTurn," ",m.Awards)
	quit(0)

func guard(park):
	for member in park.Staff:
		if member.Role == "Guard": return member
	return null

func centre_patrol(cell: Vector2i):
	var cam := root.get_camera_3d()
	var dx := cell.x - cam.global_position.x/10
	var dy := cell.y + cam.global_position.z/10 - 6
	if abs(dx)>2: await pan(KEY_D if dx>0 else KEY_Q, roundi(abs(dx)*3/3.8667))
	if abs(dy)>2: await pan(KEY_Z if dy>0 else KEY_S, roundi(abs(dy)*3/3.8667))

func patrol(a: Vector2i,b: Vector2i) -> bool:
	if not await use(control("giz_staff"),"staff"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"roster"): return false
	if not await use(control("Guard"),"guards"):return false
	await frames(8)
	var list: Tree = control("Staff")
	if not list or not await choose_row(list,list.get_root().get_first_child()):return stop("first guard")
	if not await use(control("SetPatrol"), "set patrol"):return false
	await frames(8)
	await centre_patrol(a)
	if not await tile(a):return false
	await centre_patrol(b)
	shot("165_patrol_" + str(b.x))
	if not await tile(b):return false
	await frames(8)
	var member = guard(JSON.parse_string(loader.CapturePark()))
	print("PATROL area ",member)
	if not member or not member.PatrolSize: return stop("patrol assigned")
	if member.PatrolSize.X != b.y-a.y+1 or member.PatrolSize.Y != b.x-a.x+1: return stop("patrol corners")
	return true
