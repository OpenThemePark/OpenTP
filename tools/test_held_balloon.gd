# Inc Arabian, from an unmodified Inc-17Prix profile. The parent compares
# the whole loaded visitor population with its save before the first turn.
extends "res://tools/test_arabian_scorpions.gd"

func read_balloon() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func just_paid(old:Dictionary, now:Dictionary, guest:Dictionary, previous:Dictionary) -> bool:
	if not guest.has("Balloon") or previous.has("Balloon"):return false
	if previous.State!=20 or previous.Owed!=25 or previous.RideId!=guest.RideId:return false
	if guest.State!=19 or guest.Owed!=0 or guest.Cash!=previous.Cash-25 or guest.Spent!=previous.Spent+25:return false
	if guest.Purchases!=previous.Purchases+1 or guest.Balloon.Life not in [126.0,127.0]:return false
	for i in now.VisitorState.Rides.size():
		var site=now.VisitorState.Rides[i]
		if site.TypeId!=3206 or site.Ride.Id!=guest.RideId:continue
		var till=old.VisitorState.Rides[i].Ride
		return site.Ride.Id==till.Id and site.Ride.Customers==till.Customers+1 and site.Ride.Takings==till.Takings+25
	return false

func in_view(guest:Dictionary) -> bool:
	var colour:=int(guest.Balloon.Colour)
	if colour<0 or colour>3 or int(guest.State)==20:return false
	var body:Sprite3D=loader.get_node_or_null("visitors/visitor_"+str(int(guest.Id)))
	if not body or not body.is_visible_in_tree() or not body.texture:return false
	var balloon:Sprite3D=body.get_node_or_null("balloon")
	if not balloon or not balloon.is_visible_in_tree() or not balloon.texture:return false
	# ESP steps 4,2,0,6. All four held pictures are 16 wide, with
	# 54 pixels between the bottom of the balloon and the foot pivot.
	var expected:=Vector2(16,19 if colour==2 else 20)
	if balloon.texture.get_size()!=expected or balloon.offset!=Vector2(-8,54):return false
	var cam:=root.get_camera_3d()
	if cam.is_position_behind(balloon.global_position):return false
	var top:=balloon.global_position+cam.global_basis.y*float(balloon.offset.y+expected.y*0.5)*balloon.pixel_size
	var pos:=cam.unproject_position(top)
	if not Rect2(85,65,1750,855).has_point(pos):return false
	print("F03_HAND_VISIBLE T",loader.ParkTurn," guest=",int(guest.Id)," colour=",colour,
		" life=",int(guest.Balloon.Life)," size=",expected," point=",pos," feet=",cam.unproject_position(body.global_position))
	return true

func build(m,park):
	if m.Number!=17 or park.Level!="arabian" or park.VisitorState.Rides.filter(func(r):return r.TypeId==3206).size()!=2:
		return stop("two Arabian balloon counters")
	var old_holders:={}
	var old_sales:=0
	for person in park.VisitorState.Visitors.People:
		old_sales+=int(person.Purchases)
		if person.has("Balloon"):old_holders[int(person.Id)]=person.Balloon
	var cold:=OS.get_environment("OPENTPI_HAND_COLD")=="1"
	if cold and old_holders.is_empty():return stop("saved held items")
	if not cold and (park.Turn!=26840 or old_sales!=120 or not old_holders.is_empty()):return stop("legacy purchases never grant a balloon at load")
	print("F03_HAND_START T",park.Turn," cold=",cold," prior_purchases=",old_sales," carried=",old_holders)
	await pan(KEY_Z,5)
	var prior:=read_balloon()
	var paid:={}
	var shown_id:=-1
	var initial_life:=0
	var seen_turn:=-1
	for step in 4800:
		await frames(1)
		if loader.ParkTurn==prior.Turn:continue
		var data:=read_balloon()
		if data.Turn!=prior.Turn+1:return stop("contiguous park turns")
		var by_id:={}
		for p in prior.VisitorState.Visitors.People:by_id[int(p.Id)]=p
		for p in data.VisitorState.Visitors.People:
			if not p.has("Balloon"):continue
			var id:=int(p.Id)
			if not cold and by_id.has(id) and just_paid(prior,data,p,by_id[id]):
				paid[id]=p.Balloon.Colour
				print("F03_HAND_PAID T",data.Turn," guest=",id," shop=",int(p.RideId)," price=25 balloon=",p.Balloon)
			if cold:
				if not old_holders.has(id) or p.Balloon.Colour!=old_holders[id].Colour or p.Balloon.Life>=old_holders[id].Life:continue
			elif not paid.has(id) or p.Balloon.Colour!=paid[id]:continue
			if seen_turn>=0 and int(data.Turn)>seen_turn+45:shown_id=-1
			if shown_id>=0 and shown_id!=id:continue
			if shown_id<0:
				if not in_view(p):continue
				shown_id=id
				initial_life=int(p.Balloon.Life)
				seen_turn=int(data.Turn)
				shot("balloon_cold" if cold else "balloon_paid")
			elif int(p.Balloon.Life)<initial_life and in_view(p):
				if not cold:
					if not await save_checkpoint("V"):return
					var saved=JSON.parse_string(FileAccess.get_file_as_string("user://saves/Astra/arabian/New saveV.otpsave"))
					if not saved.VisitorState.Visitors.People.any(func(q):return q.Id==id and q.has("Balloon") and q.Balloon.Colour==paid[id]):
						return stop("saved identity and colour")
				print("F03_HAND_","COLD" if cold else "PLAY","_OK guest=",id," life=",initial_life,"->",p.Balloon.Life)
				quit(1 if failed else 0)
				return
		prior=data
	return stop("visible paid Arabian balloon and timed movement")
