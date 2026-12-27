# Fresh copy of staff86a H. Buy 3418 and save I during the first real break.
extends "res://tools/test_science_capacity.gd"

func run():
	player = "Astra"
	out = OS.get_cmdline_user_args()[0]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func(): return loader.CurrentLevel == "wIntro", 300, "intro"): return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func(): return control("Profile0") != null, 300, "profile"): return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"): return
	if not await use(control("EnterGame"),"resume"): return
	if not await until(func(): return loader.CurrentLevel == "arabian", 600, "Arabian"): return
	var m = root.find_child("ParkMissions",true,false)
	var park = JSON.parse_string(loader.CapturePark())

	var dir := "user://saves/Astra/arabian"
	var expected=JSON.parse_string(FileAccess.get_file_as_string(dir.path_join(DirAccess.get_files_at(dir)[0])))
	for field in ["Turn","Account","Campaign","Paths","Objects","Staff","GateOpenRequested","VisitorState"]:
		if park[field]!=expected[field]: return stop("T0 Arabian "+field)
	var mission_number:=5
	for entry in park.Campaign:
		if entry.Section=="campaign" and entry.Key=="mission": mission_number=int(entry.Value)
	if not await until(func(): return m.Number==mission_number, 120, "Arabian mission restored"): return

	if m.Number != 17:return stop("mission 17")
	var tracked:Array=park.Staff.filter(func(p):return p.has("Happiness") or p.has("Energy"))
	if tracked.size()!=1 or park.Staff.size()!=12: return stop("one guard with readings and eleven older contracts")
	var guard=tracked[0]
	if guard.Role!="Guard" or guard.Experience!=27526: return stop("guard from checkpoint H")
	var cold:bool=park.Objects.any(func(o): return o.TypeId==3418)
	print("REST_LOAD ",park.Turn," cold=",cold," ",guard.Name," E=",guard.Energy," H=",guard.Happiness," M=",guard.Motivation)
	if cold:
		if guard.Duty.State!=7 or not room_door(guard): return stop("I saved inside the staff room")
		await finish_rest(guard)
		return
	if guard.Energy!=94 or park.Turn!=19090: return stop("H after guard hire")
	if loader.ParkShadeOrigin!=Vector2i(4,0) or not park.Paths.any(func(pt): return pt.X==30 and pt.Y==48):
		return stop("existing path in front of staff room")
	await frames(120)
	await pan(KEY_Z,5)
	if not await buy_staff_room(): return
	var built=JSON.parse_string(loader.CapturePark())
	var rooms=built.Objects.filter(func(o): return o.TypeId==3418)
	print("REST_PLACED ",rooms)
	if rooms.size()!=1 or built.Objects.size()!=park.Objects.size()+1 or built.Paths!=park.Paths:
		return stop("one new staff room, paths preserved")
	if rooms[0].TopLeft.X!=31 or rooms[0].TopLeft.Y!=47 or rooms[0].Angle!=0:
		return stop("staff room above path 30,48")
	shot("rest_placement")
	var start:int=built.Turn
	var latest:int=-1
	var approaching:=false
	var last_report:int=start-200
	var visitors=loader.get_node("visitors")
	for i in 8000:
		await frames(1)
		var turn:int=loader.ParkTurn
		if latest==turn: continue
		latest=turn
		if turn-start>2500: break
		var text:String=visitors.Describe()
		var going:bool="Guard:ToRest" in text
		var inside:bool="Guard:Resting" in text
		if turn-last_report<200 and not inside and (not going or approaching): continue
		var guard_state=read_guard(guard.Name)
		if guard_state.is_empty(): return stop("same guard while walking")
		print("REST_WATCH ",turn," state=",guard_state.Duty.State," E=",guard_state.Energy," H=",guard_state.Happiness)
		last_report=turn
		if going:
			if guard_state.Duty.State!=6 or not room_door(guard_state) or guard_state.Energy>=50: return stop("walk to staff room")
			approaching=true
		if inside:
			if guard_state.Duty.State!=7 or not room_door(guard_state) or guard_state.Energy>=50: return stop("arrival in 3418")
			# The walk may start at the door, in which case it can be very short.
			print("REST_INSIDE ",turn," approach=",approaching," ",guard_state.Duty.RestEntrance)
			shot("rest_arrival")
			if not await save_checkpoint("I"): return
			var checkpoint:="user://saves/Astra/arabian/New saveI.otpsave"
			if not FileAccess.file_exists(checkpoint): return stop("I saved to expected slot")
			var data=JSON.parse_string(FileAccess.get_file_as_string(checkpoint))
			var saved=data.Staff.filter(func(p): return p.Name==guard.Name and p.Role=="Guard")
			if saved.size()!=1 or saved[0].Duty.State!=7 or not room_door(saved[0]): return stop("I persisted occupied room")
			print("REST_OK saved ",data.Turn," E=",saved[0].Energy)
			quit(1 if failed else 0)
			return
	stop("no natural staff break within 2500 turns")

func room_door(guard)->bool:
	var door=guard.Duty.get("RestEntrance")
	return door!=null and door.X==48 and door.Y==27

func read_guard(guard_name:String)->Dictionary:
	var data=JSON.parse_string(loader.CapturePark())
	var matches=data.Staff.filter(func(p): return p.Name==guard_name and p.Role=="Guard")
	return matches[0] if matches.size()==1 else {}

func finish_rest(initial):
	var start:int=loader.ParkTurn
	var latest:int=start
	var observed_increase:=false
	var full:=false
	for i in 1800:
		await frames(1)
		var turn:int=loader.ParkTurn
		if turn==latest: continue
		latest=turn
		if turn-start>450: break
		var person=read_guard(initial.Name)
		if person.is_empty(): return stop("same guard after resume")
		if person.Duty.State==7:
			if not room_door(person) or person.Energy<initial.Energy: return stop("inside the original room")
			if person.Energy>initial.Energy: observed_increase=true
			continue
		if person.Duty.has("RestEntrance"): return stop("room released")
		if not full:
			if not observed_increase or person.Energy!=100: return stop("native full-energy exit")
			print("REST_EXIT ",turn," E=",person.Energy," H=",person.Happiness," M=",person.Motivation)
			full=true
		if person.Duty.State==1 and person.Energy<100:
			shot("rest_patrol")
			print("REST_OK resumed ",turn," E=",person.Energy)
			quit(1 if failed else 0)
			return
	stop("guard failed to resume patrol")

func buy_staff_room() -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[0], "catalogue"): return false
	await frames(8)
	var tabs := root.find_children("Facilities", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Facilities")
	if tabs.is_empty() or not await use(tabs[0], "facilities"): return stop("facilities tab")
	await frames(6)
	var trees := root.find_children("*", "Tree", true, false).filter(func(n): return n.is_visible_in_tree())
	if trees.size() != 1: return stop("facilities catalogue")
	var tree: Tree = trees[0]
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		print("REST_CATALOGUE ",title)
		if "staff" in title and "room" in title:
			selected = row
			break
	if not selected or not await choose_row(tree, selected): return stop("staff room listed")
	var buy := root.find_children("*", "Control", true, false).filter(func(b):
		return b.is_visible_in_tree() and b.tooltip_text == "Place selected object")
	if buy.size() != 1 or not await use(buy[0], "place staff room"): return stop("staff room purchase")
	if not await tile(Vector2i(47,27)): return false
	await frames(10)
	return true

