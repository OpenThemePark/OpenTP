# Cold load the connected Palace after raising one support, then reload the won challenge.
extends "res://tools/test_palace_work.gd"

var previous_records: Array = []
var last_award_turn: int = -1

func observe_records(m,site,train):
	var flags=[site.get_meta("has_opened",false),site.get_meta("track_edited",false),site.get_meta("track_month",false),m.HasAward(0),m.HasAward(1)]
	if flags==previous_records:return
	var speed=train.get_meta("track_speed",0)
	var height=train.get_meta("track_height",0)
	print("RECORDS ",loader.ParkTurn," opened edited month height speed ",flags," measured ",height," ",speed)
	if not previous_records.is_empty():
		for i in [3,4]:
			if flags[i]==previous_records[i]:continue
			if not flags[i] or not flags[0] or not flags[1] or not flags[2]:return stop("award eligibility")
			if loader.ParkTurn%100!=0 or loader.ParkTurn==last_award_turn:return stop("one record per hundred turns")
			if (i==3 and height<110) or (i==4 and (speed<100 or not previous_records[3])):return stop("record order and threshold")
			last_award_turn=loader.ParkTurn
	previous_records=flags

func build(m,park):
	var site=loader.get_node("rides/apcoast")
	var train=loader.TrainOf(site)
	if not train or not site.get_meta("track_edited",false):return stop("edited train on reload")
	if train.get_meta("track_height",0)<110:return stop("restored summit")
	var observe=observe_records.bind(m,site,train)
	observe.call()
	process_frame.connect(observe)
	if m.ChallengeStage(29)!=4:
		if m.Awards!=4 or site.get_meta("track_month",false):return stop("no early records")
		await super.build(m,park)
		return
	await centre_palace(Vector2(80,28))
	if not await until(func():return m.HasAward(0) and m.HasAward(1),4500,"both records"):return
	await frames(280)
	var ride=palace()
	if m.SharesOwned!=13850 or m.GoldenTickets!=3 or m.Awards!=6:return stop("six distinct trophies and one challenge reward")
	if ride.Speed!=90 or ride.Train.Variables.VAR_CAPACITY!=6:return stop("restored improvements")
	if not await until(func():return palace().Ride.Customers>0,1000,"paid passenger"):return
	ride=palace()
	if ride.Ride.Takings!=35*ride.Ride.Customers:return stop("passenger payments")
	shot("206_records")
	if not await save_checkpoint("G"):return
	print("RECORDS confirmed ",loader.ParkTurn," ",m.Awards," ",ride.Ride.Customers," ",ride.Ride.Takings)
	quit(1 if failed else 0)
