# Launch as test_campaign_replay.gd -- resume Astra <screens>, with an
# incomplete v2 Science save. The UI driver only reads simulation state.
extends "res://tools/test_water_travel.gd"

func check_promotion() -> bool:
	var folder="user://saves/Astra/science"
	var witness=JSON.parse_string(FileAccess.get_file_as_string(folder.path_join(DirAccess.get_files_at(folder)[0]))).VisitorState
	var old=witness.Rides.filter(func(r):return r.TypeId==1140)[0].Ride
	var stranded=witness.Visitors.People.filter(func(p):return p.RideId==old.Id and p.State==20)
	if stranded.size()!=2:return stop("two stranded riders")
	var owed=0
	for p in stranded:owed+=p.Owed
	for i in 100:
		var v=JSON.parse_string(loader.CapturePark()).VisitorState
		var ride=v.Rides.filter(func(r):return r.TypeId==1140)[0].Ride
		if ride.Customers==old.Customers+2:
			if ride.Takings!=old.Takings+owed:return stop("one sale per exit")
			for p in stranded:
				var present=v.Visitors.People.filter(func(n):return n.Id==p.Id)
				if present.size()!=1 or present[0].Cash!=p.Cash-p.Owed or present[0].Spent!=p.Spent+p.Owed or present[0].Owed!=0:return stop("individual payment")
			log_step("recovered",str(owed),str(ride.Customers))
			break
		if i==99:return stop("passenger release")
		await frames(2)
	for i in 130:
		await frames(12)
		var v=JSON.parse_string(loader.CapturePark()).VisitorState
		var ride=v.Rides.filter(func(r):return r.TypeId==1140)[0].Ride
		var arena=v.Bumpers.World.Rides.filter(func(r):return r.Type==-6)[0]
		if i%10==0:log_step("rotation",str(ride.Customers),str([arena.Vehicles,arena.Aboard,arena.State,arena.Duration]))
		if ride.Customers>old.Customers+2 and arena.Vehicles>0 and arena.Duration==750:
			if not await save_checkpoint("U"):return false
			print("HOVER_RECOVERY ",old.Customers," ",ride.Customers," ",ride.Takings)
			return true
	return stop("new paying rotation after restore")
