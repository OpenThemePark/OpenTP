# Inc Arabian, campaign 17. Q from inc17ds, or the real L checkpoint from this driver.
# "loss" leaves both cleaners on their normal jobs. "patrol" restricts them via the roster.
extends "res://tools/test_campaign_replay.gd"

const TIDY_DAY := 864000000000

func tidy_state(data:Dictionary) -> Dictionary:
	var record:Dictionary={}
	for row in data.Campaign:
		if row.Section=="offers-arabian" and row.Key.begins_with("1."):
			record[row.Key.substr(2)]=int(row.Value)
	return record

const GOAL := 1
const RETRY_HINTS := ["Last attempt failed. You can try again.", "Dernière tentative échouée. Vous pouvez réessayer."]
var initial_dirty := {}

func result_of(data:Dictionary) -> int:
	for row in data.Campaign:
		if row.Section=="challenges" and row.Key=="1":return int(row.Value)
	return -1

func dirty_people(data:Dictionary) -> Dictionary:
	var ids:Dictionary={}
	for person in data.VisitorState.Visitors.People:
		if int(person.Thought)==7:ids[int(person.Id)]=int(person.ThoughtTurn)
	return ids

# Counts here cover the entire population. Only the engine knows the survey tile mask.
func monitor(m,label:String) -> Dictionary:
	var current=JSON.parse_string(loader.CapturePark())
	var slot:=tidy_state(current)
	var ids:=dirty_people(current)
	var fresh:=0
	for id in ids:
		if not initial_dirty.has(id) or initial_dirty[id]!=ids[id]:fresh+=1
	print("DIRTY_MONITOR ",label," T",loader.ParkTurn," people=",current.VisitorState.Visitors.People.size()," litter=",current.VisitorState.Visitors.Litter.size()," thought7=",ids.size()," changed7=",fresh," survey=",m.ChallengeValue(1)," result=",result_of(current)," ",slot)
	return slot

func same_campaign(m) -> bool:
	return [m.GoldenTickets,m.PromotionLevel,m.SharesOwned]==[3,5,15300]

func confirm_loss(m,data:Dictionary) -> bool:
	var slot:=tidy_state(data)
	return m.ChallengeStage(1)==1 and same_campaign(m) and slot.get("type")==43 and slot.get("state")==1 and slot.get("losses")==1 and slot.get("value")==1 and result_of(data)==0

func show_review(m, label: String, retry: bool, won: bool, accept: bool) -> bool:
	if not await use(control("giz_park"),"park"): return false
	var popup = control("ToolbarPopup")
	if not popup: return stop("park menu")
	var buttons = popup.find_children("*","Button",true,false)
	if buttons.size() < 4 or not await use(buttons[3],"objectives"): return stop("objectives button")
	if not await use(control("mission_challenges"),"challenges"): return false
	var tree: Tree = control("mission_offers")
	if not tree or not tree.get_root(): return stop("challenge list")
	var selected: TreeItem
	for row in tree.get_root().get_children():
		var title: String = row.get_text(0).to_lower()
		if "tidiness" in title or "propret" in title:
			selected = row
			break
	if not selected: return stop("Tidiness Inspection row")
	var tip := selected.get_tooltip_text(1)
	var status := selected.get_text(1)
	print("DIRTY_ROW row ",label," ",selected.get_text(0)," / ",status," hint=",tip)
	if status not in (["Won","Réussi"] if won else ["Offered","Proposé"]): return stop(label+" status")
	if (retry and tip not in RETRY_HINTS) or (not retry and not tip.is_empty()): return stop(label+" retry tooltip")
	await scroll_to_challenge(tree,selected)
	var pos := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,0).get_center()
	if not tree.get_global_rect().has_point(pos): return stop("visible Tidiness Inspection")
	if retry:
		var over := tree.get_global_transform_with_canvas() * tree.get_item_area_rect(selected,1).get_center()
		if not tree.get_global_rect().has_point(over): return stop("visible status column")
		root.warp_mouse(over)
		var motion := InputEventMouseMotion.new()
		motion.position = over
		motion.global_position = over
		root.push_input(motion,true)
		await frames(9)
	shot(label+"_list")
	await click(pos)
	shot(label+"_letter")
	var button := control("mission_accept") as Button
	if won:
		if button or m.ChallengeStage(GOAL) != 4: return stop("won offer cannot be accepted again")
	else:
		if not button or button.disabled or m.ChallengeStage(GOAL) != 1: return stop("available review")
		if accept:
			if not await use(button,"accept Tidiness Inspection"): return false
			if m.ChallengeStage(GOAL) != 2: return stop("31 days of preparation")
	return await use(control("mission_dismiss"),"dismiss")

func centre_palace(point:Vector2):
	var cam=root.get_camera_3d()
	var dx=point.x-cam.global_position.x/10
	var dy=point.y+cam.global_position.z/10-6
	if abs(dx)>2:await pan(KEY_D if dx>0 else KEY_Q,roundi(abs(dx)*3/3.8667))
	if abs(dy)>2:await pan(KEY_Z if dy>0 else KEY_S,roundi(abs(dy)*3/3.8667))

func assigned_to(member, x: int) -> bool:
	# Two inclusive corners, all three cells on the promenade. The map stores (row + 4, column).
	return member.PatrolPosition != null and member.PatrolSize != null and member.PatrolPosition.X == 30 and member.PatrolPosition.Y == x - 1 and member.PatrolSize.X == 1 and member.PatrolSize.Y == 3

func zone_cleaner(full_name: String, x: int) -> bool:
	await centre_palace(Vector2(x, 26))
	if not await use(control("giz_staff"), "staff"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[1], "roster"): return false
	if not await use(control("Handyman"), "cleaners"): return false
	await frames(8)
	var roster: Tree = control("Staff")
	if not roster or not roster.get_root(): return stop("cleaner roster")
	var row: TreeItem
	for candidate in roster.get_root().get_children():
		if candidate.get_text(0) == full_name.replace("\n", " "):
			row = candidate
			break
	if not row or not await choose_row(roster, row): return stop("roster row " + full_name)
	if not await use(control("SetPatrol"), "set patrol"): return false
	await frames(8)
	if not await tile(Vector2i(x - 1, 26)): return false
	if not await tile(Vector2i(x + 1, 26)): return false
	await frames(8)
	var people: Array = JSON.parse_string(loader.CapturePark()).Staff
	var found := people.filter(func(p): return p.Role == "Handyman" and p.Name == full_name)
	if found.size() != 1 or not assigned_to(found[0], x): return stop("patrol at " + str(x))
	print("STAFFING patrol ", full_name.replace("\n", " "), " ", found[0].PatrolPosition, " ", found[0].PatrolSize)
	return true

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["loss","patrol","cold"]:
		quit(2)
		return
	player="Astra"
	mode="resume"
	out=args[1]
	var stage:String=args[0]
	var disk=JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/arabian/Arabian.otpsave"))
	if not disk or disk.Level!="arabian" or (stage!="cold" and int(disk.Turn)!=35287):
		return stop("Arabian Q or its L checkpoint")
	initial_dirty=dirty_people(disk)
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"):return
	if not await use(control("tile1"),"Inc"):return
	if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button([player]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel=="arabian",600,"Arabian"):return
	var m=root.find_child("ParkMissions",true,false)
	var live=JSON.parse_string(loader.CapturePark())
	if live.Turn!=disk.Turn or live.Account.Balance!=disk.Account.Balance or dirty_people(live)!=initial_dirty or live.VisitorState.Visitors.Litter.size()!=disk.VisitorState.Visitors.Litter.size():return stop("saved turn, money, thoughts and litter")
	if not await until(func():return m.Number==17,120,"saved mission"):return
	if not same_campaign(m) or not loader.get_node("visitors").ResearchDone(3415):return stop("Q campaign and shop research")
	monitor(m,"restored")
	if stage=="cold":
		# ChallengeStage is initially -1 even after the mission number and campaign data are restored.
		if not await until(func():return m.ChallengeStage(1)!=-1,120,"challenge registry"):return
		live=JSON.parse_string(loader.CapturePark())
		print("DIRTY_RELOAD ", live.Turn, " stage ", m.ChallengeStage(1), " same_record ", tidy_state(disk)==tidy_state(live))
		if not confirm_loss(m,disk) or tidy_state(disk)!=tidy_state(live):return stop("reloaded loss")
		if not await show_review(m,"05_retry",true,false,true):return
		var retry:=monitor(m,"retry")
		if retry.state!=2 or retry.losses!=1 or not same_campaign(m):return stop("new preparation without reward")
	else:
		if initial_dirty.size()!=24 or disk.VisitorState.Visitors.Litter.size()!=22 or result_of(disk)!=-1:return stop("original Q without inspection result")
		if not await until(func():return m.ChallengeStage(1)==1,3000,"Tidiness Inspection offered"):return
		var offered:=monitor(m,"offered")
		if offered.type!=43 or offered.losses!=0:return stop("first offer for challenge 1")
		if not await show_review(m,"01_offer",false,false,true):return
		var prep:=monitor(m,"preparing")
		if prep.state!=2 or prep.losses!=0:return stop("preparing with no failure")
		if stage=="patrol":
			var cleaners:Array=disk.Staff.filter(func(p):return p.Role=="Handyman")
			if cleaners.size()!=2:return stop("both cleaners")
			for i in 2:
				if not await zone_cleaner(cleaners[i].Name,42+5*i):return
		var prior_cash:int=loader.ParkBalance
		var prior_stage:=2
		for i in 11000:
			var current_stage:int=m.ChallengeStage(1)
			if current_stage not in [2,3]:break
			if current_stage!=prior_stage or i%300==0:monitor(m,"inspection" if current_stage==3 else "grace")
			prior_stage=current_stage
			prior_cash=loader.ParkBalance
			await frames(1)
		var lost:=monitor(m,"resolved")
		if not confirm_loss(m,JSON.parse_string(loader.CapturePark())) or lost.offer!=offered.offer:return stop("dirty thought caused loss and same offer with no prize")
		var left:int=lost.end*TIDY_DAY+lost.deadlineSecond*10000000-loader.ParkTimeTicks
		var delta:int=loader.ParkBalance-prior_cash
		print("DIRTY_RESULT T",loader.ParkTurn," previous_stage=",prior_stage," remaining_ticks=",left," cash_delta=",delta," tickets=",m.GoldenTickets)
		if left<TIDY_DAY or delta>=5000:return stop("early defeat, no 5000 credit")
		shot("02_lost")
		if not await show_review(m,"03_again",true,false,false):return
		if not await save_checkpoint("L"):return
		if not confirm_loss(m,JSON.parse_string(loader.CapturePark())):return stop("loss preserved until save")
	print("DIRTY_",stage.to_upper(),"_OK ",loader.ParkTurn," ",m.GoldenTickets)
	quit(1 if failed else 0)
