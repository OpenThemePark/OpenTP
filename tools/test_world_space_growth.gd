# Space Z, an existing five-key profile with Tubes Of Zob and its add-on.
# A named checkpoint is created only after all the claimed flags have been read.
extends "res://tools/test_world_space_route.gd"

const GOALS := 16|4|2
const NEW_SPACE := [[3101,1750,31,"Hover Bot Havoc"],[3111,2500,25,"Missile Madness"]]
var start_book:Dictionary
var seen_mask:=-1
var previous_wallet:=-1
var peak:=0
var peak_profit:=-2147483648
var bad_review:=""

func run():
	var args:=OS.get_cmdline_user_args()
	if args.size()!=2 or args[0] not in ["play","build","base","resume","cold","crowd","verify"]:
		quit(2)
		return
	var stage:=args[0]
	out=args[-1]
	player="OpenTP"
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if not await lobby():return
	start_book=book()
	if loader.WorldKeys<5:return stop("Space earned")
	var slot:="Z"
	if stage=="resume":slot="N"
	if stage in ["cold","crowd"]:slot="F"
	if stage=="verify":slot="G"
	if not await resume_world("space",slot):return
	if not park_visitors.GatesOpen or book()!=start_book:return stop("open Space and preserved wallet")
	if not state().Objects.any(func(o):return o.TypeId==3502):return stop("existing Tubes Of Zob add-on")
	seen_mask=int(loader.WorldLocalTickets)
	previous_wallet=int(loader.WorldTickets)
	if stage in ["cold","verify"]:
		var goal:int=20 if stage=="cold" else GOALS
		if (seen_mask&goal)!=goal:return stop("Space awards on disk")
		var review:int=loader.ParkTurn+210
		var initial:int=loader.WorldAdmissions
		if not await until(func():return loader.ParkTurn>=review,900,"two further reviews"):return
		if book()!=start_book or loader.WorldAdmissions<initial or not bad_review.is_empty():return stop("stable wallet and live gate")
		sample_space("cold")
		shot("08_restored")
	elif stage=="crowd":
		if (seen_mask&20)!=20:return stop("previous profit and happiness")
		if not await wait_for_space(GOALS):return
		if not await persist_space("G"):return
	else:
		if slot=="Z":
			if seen_mask!=0 or loader.WorldAdmissions<130:return stop("unawarded Space Z")
			if not await grow_space(stage!="base"):return
			if not await save_checkpoint("N"):return
			sample_space("ready")
		if stage!="build":
			if not await wait_for_space(20):return
			if not await persist_space("F"):return
	print("SPACE_GROWTH_",stage.to_upper(),"_OK ",JSON.stringify(book())," peak ",peak," peak_profit ",peak_profit)
	quit(1 if failed else 0)

func frames(count:int):
	for i in count:
		await process_frame
		frame+=1
		if seen_mask<0 or loader.CurrentLevel!="space":continue
		var mask:=int(loader.WorldLocalTickets)
		if mask==seen_mask:continue
		var fresh:=mask&~seen_mask
		var earned:=0
		for bit in [1,2,4,8,16,32]:
			if (fresh&bit)!=0:earned+=1
		var now:=int(loader.WorldTickets)
		if (mask&seen_mask)!=seen_mask or loader.ParkTurn%100!=0 or now!=previous_wallet+earned:
			bad_review="review turn, mask or ticket count"
		seen_mask=mask
		previous_wallet=now
		var data=state()
		if (fresh&16)!=0 and data.Account.ProfitThisYear<=30000:bad_review="strict annual profit"
		if (fresh&2)!=0 and data.VisitorState.Visitors.People.size()<=350:bad_review="population threshold"
		if (fresh&4)!=0 and data.VisitorState.Visitors.People.size()<=150:bad_review="happiness population"
		if book().Space!=mask:bad_review="flag persisted immediately"
		sample_space("award "+str(fresh))
		var file=FileAccess.open(out.path_join("award_%d_%d.json"%[loader.ParkTurn,fresh]),FileAccess.WRITE)
		if file:
			file.store_string(JSON.stringify({"Park":data,"Book":book()}))
			file.close()
		shot("award_%d_%d"%[loader.ParkTurn,fresh])

func sample_space(reason:String):
	var d=state()
	var v=d.VisitorState
	var people:Array=v.Visitors.People
	var total:=0
	for person in people:total+=int(person.Happiness)
	peak=maxi(peak,people.size())
	peak_profit=maxi(peak_profit,int(d.Account.ProfitThisYear))
	print("SPACE_GROWTH_SAMPLE ",reason," turn ",loader.ParkTurn," mask ",loader.WorldLocalTickets," tickets ",loader.WorldTickets,
		" admissions ",loader.WorldAdmissions," score ",park_visitors.Score," total ",people.size()," onfoot ",park_visitors.OnFootCount,
		" mean_all ",float(total)/maxi(people.size(),1)," profit ",d.Account.ProfitThisYear," cash ",loader.ParkBalance," arrivals ",v.Arrival,
		" staff ",d.Staff.size()," sales ",v.Sales," rides ",v.Rides.map(func(r):return [r.TypeId,r.Status,r.Ride.Price,r.Ride.Customers,r.Ride.Takings]))

func grow_space(expand:bool) -> bool:
	sample_space("start")
	if not await set_ride_prices():return false
	if not await staff_at("Mechanic",Vector2i(53,ROAD),true):return false
	if expand:
		if not await use(label_button(["Path","Chemin"]),"western street"):return false
		for x in [36,22]:
			if not await world_tile(Vector2i(x,ROAD)):return false
		if not await use(label_button(["Select","Sélection"]),"select"):return false
		for entry in NEW_SPACE:
			if not await research_only(0,entry[0]):return false
			if not await open_researched(entry):return false
			var rides=state().VisitorState.Rides.filter(func(r):return r.TypeId==entry[0])
			if rides.size()!=1 or rides[0].Status!=0:return stop("open controller "+str(entry[0]))
		if not await staff_at("Mechanic",Vector2i(30,ROAD),true):return false
		shot("01_extended")
	if not await price_space():return false
	if not await hire_team("Handyman",[37,46,54]):return false
	var team:=[37,43,49,55,40,47,51,53,36,39,42,45,48,50,54,56]
	if expand:team.append_array([31,25,28,34])
	if not await cheer_team(team):return false
	if not bad_review.is_empty():return stop(bad_review)
	shot("02_team")
	return true

func price_space() -> bool:
	if not await world_tile(Vector2i(43,30)):return false
	await frames(10)
	var count:int=state().VisitorState.Rides.size()
	for i in count:
		var dialog=control("Ride")
		if not dialog:return stop("ride pricing "+str(i))
		var slider:HSlider=dialog.find_child("Price",true,false)
		if not slider:return stop("real ride price")
		if slider.value<100:
			var bounds:=slider.get_global_rect()
			await click(Vector2(bounds.end.x-2,bounds.get_center().y))
		if slider.value!=100:return stop("paid ride "+str(i))
		if i<count-1 and not await use(dialog.find_child("next",true,false),"next ride"):return false
	if not await use(control("Done"),"done"):return false
	var rides=state().VisitorState.Rides
	return rides.all(func(r):return r.Ride.Price==100) or stop("all controllers priced")

func wait_for_space(required:int) -> bool:
	var last:=-1
	var deadline:int=loader.ParkTurn+18000
	while (seen_mask&required)!=required and loader.ParkTurn<deadline and Time.get_ticks_msec()<545000:
		await frames(1)
		if not bad_review.is_empty():return stop(bad_review)
		if last==loader.ParkTurn:continue
		last=loader.ParkTurn
		if last%500==0:sample_space("running")
	sample_space("finish")
	if (seen_mask&required)!=required:return stop("Space flags "+str(required))
	var current=state()
	if current.VisitorState.Sales<=0 or current.VisitorState.WorldAdmissions<=133:return stop("additional arrivals and sales")
	if not bad_review.is_empty():return stop(bad_review)
	var expected:Dictionary=start_book.duplicate(true)
	expected.Space=float(seen_mask)
	return book()==expected or stop("only local Space flags changed")

func persist_space(slot:String) -> bool:
	if not await save_checkpoint(slot):return false
	var earned=book()
	seen_mask=-1
	if not await return_to_islands():return false
	shot("07_wallet")
	return book()==earned and control("KeysOwned").text==str(loader.WorldKeys)+" x" or stop("persisted award and lobby keys")

func world_tile(point:Vector2i)->bool:
	if point==Vector2i(25,30):point.y=29
	return await super.world_tile(point)
