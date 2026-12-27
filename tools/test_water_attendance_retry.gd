# F02. Genuine Water mission 04, Astra checkpoint P. No direct park commands.
extends "res://tools/test_polar_challenges.gd"

func f02_state(id:int)->Dictionary:
	var state:Dictionary={"result":-1,"losses":0}
	var prefix:=str(id)+"."
	for entry in JSON.parse_string(loader.CapturePark()).Campaign:
		if entry.Section=="offers-water" and entry.Key.begins_with(prefix):
			state[entry.Key.trim_prefix(prefix)]=int(entry.Value)
		if entry.Section=="challenges" and entry.Key==str(id):
			state.result=int(entry.Value)
	return state

func review_attempt(m,id:int,title:String,win:bool)->bool:
	var prior:=f02_state(id)
	var tickets:int=m.GoldenTickets
	var shares:int=m.SharesOwned
	var promotion:int=m.PromotionLevel
	if m.ChallengeStage(id)!=1 or int(prior.get("state",-1))!=1:return stop("offered "+str(id))
	print("F02_START ",id," ",loader.ParkTurn," ",JSON.stringify(prior)," tickets=",tickets)
	if not await take_offer(m,id,title):return false
	var seen_running:bool=m.ChallengeStage(id)==3
	var seen_prep:bool=m.ChallengeStage(id)==2
	var start:int=loader.ParkTurn
	for step in 5760:
		await frames(1)
		var stage:int=m.ChallengeStage(id)
		seen_running=seen_running or stage==3
		seen_prep=seen_prep or stage==2
		if step%288==0:print("F02_PROGRESS ",id," ",loader.ParkTurn," ",stage," ",m.ChallengeValue(id))
		if stage in [2,3]:continue
		var ending:=f02_state(id)
		print("F02_END ",id," ",start," ",loader.ParkTurn," ",JSON.stringify(ending)," tickets=",m.GoldenTickets)
		if not seen_running or (id==3 and not seen_prep):return stop("preparation and running")
		if stage!=(4 if win else 1) or ending.get("state")!=stage or ending.result!=(1 if win else 0):
			return stop("challenge outcome "+str(id))
		if ending.losses!=prior.losses+(0 if win else 1):return stop("single loss count "+str(id))
		if m.GoldenTickets!=tickets+(2 if win else 0) or m.SharesOwned!=shares or m.PromotionLevel!=promotion:
			return stop("only agreed reward "+str(id))
		var limit:=40 if id==3 else 30
		if (int(ending.get("value",-1))>=limit)!=win:return stop("measured threshold "+str(id))
		shot("f02_"+str(id)+("_win" if win else "_loss"))
		if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss result"):return false
		return true
	return stop("deadline "+str(id))

func play_expanded(m,park):
	var folder:="user://saves/Astra/water/"
	var slots:=DirAccess.get_files_at(folder)
	if slots.size()!=1:return stop("one untouched Water checkpoint")
	var disk=JSON.parse_string(FileAccess.get_file_as_string(folder+slots[0]))
	if disk==null or disk.Turn!=park.Turn or disk.Account.Balance!=park.Account.Balance:
		return stop("reload original park turn and balance")
	if not await until(func():return m.Number==4,120,"Water 04"):return
	await frames(120)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"):return
	var baseline:=[m.GoldenTickets,m.SharesOwned,m.PromotionLevel]
	print("F02_RESUME ",m.ChallengeStage(3)," ",m.ChallengeStage(20)," ",slots[0]," ",disk.Turn," ",baseline," ",JSON.stringify(f02_state(3)))
	if m.ChallengeStage(3)==4:
		if m.ChallengeStage(9)!=4 or m.GoldenTickets!=5 or f02_state(3).losses!=1:return stop("final checkpoint")
		await frames(180)
		if [m.GoldenTickets,m.SharesOwned,m.PromotionLevel]!=baseline:return stop("no second award on reload")
		print("F02_WATER_COLD_OK ",loader.ParkTurn," ",baseline)
		quit(0)
		return
	if m.ChallengeStage(3)!=1 or m.ChallengeStage(20)!=4 or m.PromotionLevel!=3:
		return stop("manager and attendance drive available")
	var first:=f02_state(3)
	if first.losses==0:
		if int(disk.Turn) not in [5549,6472]:return stop("P or Q before attendance target")
		if not await review_attempt(m,3,"attendance",false):return
		if not await save_checkpoint("L"):return
	elif first.losses!=1 or first.result!=0:return stop("one failed attempt")
	for i in 4:await key(KEY_DOWN)
	await pan(KEY_Z,4)
	await pan(KEY_D,9)
	await pan(KEY_Z,5)
	if m.ChallengeStage(9)==1:
		var cursor=root.find_children("*","Node",true,false).filter(func(n):return n.has_method("ExitPathEnd"))[0]
		if not await polar_buy(cursor,"Shops",["drink","boisson"],2202,26,[56,55,54,49,48,50,51,58],[27]):return
		if not await review_attempt(m,9,"drink",true):return
	if m.ChallengeStage(9)!=4 or m.GoldenTickets!=3:return stop("two tickets from drinks")
	await pan(KEY_Q,7)
	await pan(KEY_S,5)
	if not team_present(JSON.parse_string(loader.CapturePark())):
		for x in [49,55]:
			if not await hire_at("Entertainer",Vector2i(x,26)):return
		if not await hire_at("Handyman",Vector2i(47,25)):return
	if not team_present(JSON.parse_string(loader.CapturePark())):return stop("hired team")
	# Since 005c797e the idle board no longer refreshes ChallengeValue. Read the actual visitor list.
	var ready:=false
	for step in 245:
		await frames(36)
		var actual:int=JSON.parse_string(loader.CapturePark()).VisitorState.Visitors.People.size()
		if step%12==0:print("F02_ATTENDANCE ",loader.ParkTurn," ",actual)
		if actual>=52:
			ready=true
			break
	if not ready:return stop("reach 52 visitors before retrying")
	if not slots[0].ends_with("H.otpsave") and not await save_checkpoint("H"):return
	if not await review_attempt(m,3,"attendance",true):return
	if m.GoldenTickets!=5 or f02_state(3).losses!=1:return stop("unique attendance award")
	if not await save_checkpoint("W"):return
	print("F02_WATER_OK ",loader.ParkTurn," ",m.GoldenTickets," ",m.SharesOwned)
	quit(0)
