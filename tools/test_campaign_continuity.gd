# S06. Inc, 10 Hz. All changes through the visible UI. No Save/LoadPark calls.
# Start from Astra's working Palace D and two actual travel saves.
# Boreal holds an independent copy of the original mission 02 Science save.
extends "res://tools/test_campaign_replay.gd"

const MAIN := "Astra"
const OTHER := "Boreal"
const EXPECTED_AWARDS := [2,3,4,5]
const EXPECTED_WINS := [3,6,9,12,13,14,16,20,21,23,24,25,26,28,30]
const ORDER := ["science","water","arabian"]
const ENTRANCE := [4,3,2]
var catch_level := ""
var first_frame := {}
var frozen := {}
var seq := 0

func read_save(profile: String, park: String, leaf: String) -> Dictionary:
	var path := "user://saves/%s/%s/%s.otpsave" % [profile,park,leaf]
	if not FileAccess.file_exists(path): return {}
	return JSON.parse_string(FileAccess.get_file_as_string(path))

func park_checkpoint(park: String) -> Dictionary:
	return read_save(MAIN,park,".travel/park")

func section(data: Dictionary, name_id: String) -> Dictionary:
	var result := {}
	for entry in data.Campaign:
		if entry.Section == name_id: result[entry.Key] = int(entry.Value)
	return result

func earned(data: Dictionary, name_id: String) -> Array:
	var result := []
	for entry in data.Campaign:
		if entry.Section == name_id and entry.Value != 0: result.append(int(entry.Key))
	result.sort()
	return result

# GameTimeFunnyClockCore and ParkMissions.Day. The 29.end date belongs to
# Arabian, never the active calendar in Water, Science or another profile.
func remaining(arabian: Dictionary) -> int:
	var deadline: int = section(arabian,"offers-arabian").get("29.end",-1)
	return deadline - floori(float(arabian.Turn) * 3750.0 / 86400.0)

func goal(data: Dictionary) -> Dictionary:
	var row := {}
	for entry in data.Campaign:
		if entry.Section == "offers-arabian" and entry.Key.begins_with("29."):
			row[entry.Key] = int(entry.Value)
	return row

func local_state(data: Dictionary) -> Dictionary:
	var visitors := []
	for p in data.VisitorState.Visitors.People: visitors.append([p.Id,p.State,p.RideId,p.Spent,p.Cash])
	var rides := []
	for a in data.VisitorState.Rides: rides.append([a.TypeId,a.Ride.Id,a.Ride.Customers,a.Ride.Takings,a.Status])
	var staff := []
	for s in data.Staff: staff.append([s.Role,s.Name,s.get("Ability",0)])
	var objects := []
	for obj in data.Objects: objects.append("%d/%d/%d" % [obj.TypeId,obj.TopLeft.X,obj.TopLeft.Y])
	objects.sort()
	var paths := []
	for cell in data.Paths: paths.append("%d/%d" % [cell.X,cell.Y])
	paths.sort()
	return {"level":data.Level,"turn":int(data.Turn),"cash":data.Account.Balance,
		"clock":data.VisitorState.Clock.Milliseconds,"gate":data.GateOpenRequested,
		"visitors":visitors,"staff":staff,"rides":rides,"objects":objects,"paths":paths,
		"research":data.VisitorState.Research.Done,"research_paid":data.VisitorState.Research.Paid}

# The regular click helper waits several frames after mouse-up. Sample the
# transition before the restored park's first turn, even during those frames.
func catch_first_frame():
	if catch_level != "" and loader.CurrentLevel == catch_level:
		catch_level = ""
		first_frame = JSON.parse_string(loader.CapturePark())

func expect_arrival(level: String):
	first_frame = {}
	catch_level = level

func check_arrival(expected: Dictionary, label: String) -> bool:
	if not await until(func():return not first_frame.is_empty(),600,label+" arrived"): return false
	var live := local_state(first_frame)
	var before := local_state(expected)
	print("CONTINUITY T0 ",label," park=",live.level," turn=",live.turn," expected=",before.turn,
		" cash=",live.cash," visitors=",live.visitors.size()," staff=",live.staff.size(),
		" objects=",live.objects.size()," research=",live.research)
	for k in before:
		if before[k] != live[k]:
			print("CONTINUITY difference ",label," ",k," before=",str(before[k]).left(260)," after=",str(live[k]).left(260))
			return stop(label+" local "+k)
	if player == MAIN and first_frame.Level == "arabian":
		if goal(expected) != goal(first_frame) or remaining(expected) != remaining(first_frame) or remaining(first_frame) <= 0:
			return stop(label+" exact Arabian deadline and remaining days")
		print("CONTINUITY remaining ",label," ",remaining(first_frame)," days, end=",goal(first_frame)["29.end"])
	await frames(65)
	if control("mission_dismiss") and not await use(control("mission_dismiss"),"dismiss"): return false
	return check_progress(label)

func check_progress(label: String) -> bool:
	var m = root.find_child("ParkMissions",true,false)
	var current: Dictionary = JSON.parse_string(loader.CapturePark())
	var awards := earned(current,"awards")
	var wins := earned(current,"challenges")
	var c := section(current,"campaign")
	var row := goal(current)
	var main := player == MAIN
	print("CONTINUITY state ",label," player=",player," park=",current.Level," turn=",current.Turn," mission=",m.Number,
		" shares=",m.SharesOwned," tickets=",m.GoldenTickets," awards=",awards," wins=",wins," 29=",row)
	if [m.Number,m.PromotionLevel,m.GoldenTickets,m.SharesOwned] != ([17,5,1,13250] if main else [2,0,0,1000]):
		return stop(label+" live promotion, shares and tickets")
	if [c.mission,c.get("promotion",0),c.tickets,c.get("shares",0)] != ([17,5,1,12250] if main else [2,0,0,0]):
		return stop(label+" stored progress")
	if awards != (EXPECTED_AWARDS if main else []) or m.Awards != awards.size() or wins != (EXPECTED_WINS if main else []):
		return stop(label+" earned awards and completed challenges")
	for i in 8:
		if m.HasAward(i) != awards.has(i): return stop(label+" trophy "+str(i))
	var vis = loader.get_node("visitors")
	for done in current.VisitorState.Research.Done:
		if not vis.ResearchDone(int(done)): return stop(label+" research "+str(done))
	if not main:
		if not row.is_empty() or m.ChallengeStage(29) != -1 or vis.ResearchDone(1702) or not vis.ResearchDone(1703):
			return stop("second profile isolated from the finale")
		return true
	if row.get("29.type") != 51 or row.get("29.state") != 3 or row.get("29.losses") != 0 or row.get("29.end") != 1267 or row.get("29.value") != 3:
		return stop(label+" ongoing three-loop challenge")
	if current.Level == "arabian":
		if m.ChallengeStage(29) != 3 or m.ChallengeValue(29) != 3 or remaining(current) <= 0:
			return stop(label+" live Rival time and score")
	elif not frozen.is_empty():
		var on_disk := park_checkpoint("arabian")
		if m.ChallengeStage(29) != -1 or row != goal(frozen) or on_disk != frozen or remaining(on_disk) != remaining(frozen):
			return stop(label+" unchanged Arabian clock and inactive local challenge")
	if current.Level == "science" and (not vis.ResearchDone(1702) or not vis.ResearchDone(1701)):
		return stop("Science bridge and forest researched")
	if current.Level == "water" and (not vis.ResearchDone(2702) or not vis.ResearchDone(2300)):
		return stop("Water research")
	if current.Level == "arabian" and not vis.ResearchDone(3703): return stop("Arabian research")
	return true

func open_profile(who: String, park: String, leaf: String) -> bool:
	player = who
	var expected := read_save(who,park,leaf)
	if expected.is_empty(): return stop("source "+leaf)
	if not await until(func():return control("tile0") != null,300,"main menu"): return false
	if not await use(control("tile0"),"campaign"): return false
	if not await use(control("tile1"),"Inc"): return false
	if not await until(func():return loader.CurrentLevel == "wIntro",300,"intro"): return false
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0") != null,300,"profile"): return false
	await frames(8)
	if not label_button([MAIN]) or not label_button([OTHER]): return stop("both player files on screen")
	if not await use(label_button([who]),who): return false
	shot("file_"+who+"_"+park)
	expect_arrival(park)
	if not await use(control("EnterGame"),"resume "+who): return false
	return await check_arrival(expected,who+" "+leaf)

func menu() -> bool:
	await key(KEY_ESCAPE)
	if not await use(label_button(["Main menu","Menu principal"]),"main menu"): return false
	if not await until(func():return loader.CurrentLevel == "menu" and not paused,600,"back to menu"): return false
	await frames(45)
	return true

func atlas(destination: String, allow: bool) -> bool:
	var from: String = loader.CurrentLevel
	var old := ORDER.find(from)
	var next := ORDER.find(destination)
	if old < 0 or next < 0 or abs(old-next) != 1: return stop("adjacent atlas parks")
	var expected := park_checkpoint(destination) if allow else {}
	if allow and expected.is_empty(): return stop("real checkpoint for "+destination)
	if not await use(control("giz_maps"),"maps"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[1],"park map"): return false
	await frames(10)
	if not await use(control("AtlasNext" if next > old else "AtlasPrevious"),destination): return false
	await frames(15)
	if not await use(control("AtlasZoneChoice"+str(ENTRANCE[next])),"entrance "+destination): return false
	var enter := control("AtlasEnter") as Button
	if not enter or enter.disabled == allow: return stop("atlas unlock "+destination)
	seq += 1
	shot("atlas_%d_%s_%s" % [seq,player,destination])
	print("CONTINUITY atlas ",player," ",from," to ",destination," allowed=",allow)
	if not allow:
		await key(KEY_ESCAPE)
		await frames(6)
		return (loader.CurrentLevel == from and not control("AtlasEnter")) or stop("locked Water, stayed in Science")
	expect_arrival(destination)
	if not await use(enter,"enter "+destination): return false
	if not await until(func():return loader.CurrentLevel == destination,600,destination): return false
	var left := park_checkpoint(from)
	if left.is_empty() or left.Level != from: return stop("travel wrote "+from)
	if from == "arabian":
		frozen = left
		print("CONTINUITY frozen turn=",left.Turn," remaining=",remaining(left)," 29=",goal(left))
	return await check_arrival(expected,"atlas "+destination)

func campaign_roundtrip() -> bool:
	if not await open_profile(MAIN,"arabian","Arabian"): return false
	if int(first_frame.Turn) != 28419 or remaining(first_frame) != 34: return stop("Palace D with 34 days left")
	if not await save_checkpoint("R"): return false
	var named := read_save(MAIN,"arabian","New saveR")
	if goal(named).get("29.state") != 3 or remaining(named) <= 0: return stop("save during the challenge")
	if not await atlas("water",true): return false
	if not await atlas("science",true): return false
	if not await atlas("water",true): return false
	if not await save_checkpoint("W"): return false
	var water := read_save(MAIN,"water","New saveW")
	if goal(water) != goal(frozen): return stop("remote goal in named Water save")
	if not await menu(): return false
	if not await open_profile(OTHER,"science","Science"): return false
	if not await atlas("water",false): return false
	if not await save_checkpoint("B"): return false
	if not check_progress("Boreal after save"): return false
	if read_save(MAIN,"water","New saveW") != water or park_checkpoint("arabian") != frozen:
		return stop("Boreal must not write Astra files")
	if not await menu(): return false
	if not await open_profile(MAIN,"water","New saveW"): return false
	if not await atlas("arabian",true): return false
	var before := remaining(first_frame)
	await frames(150)
	var resumed: Dictionary = JSON.parse_string(loader.CapturePark())
	if remaining(resumed) >= before or goal(resumed)["29.end"] != goal(frozen)["29.end"]:
		return stop("only Arabian turns consume remaining time")
	if not check_progress("active again"): return false
	if not await save_checkpoint("Z"): return false
	print("CONTINUITY route OK frozen=",before," running=",remaining(resumed))
	return true

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["route","reload"]:
		quit(2)
		return
	mode = "resume"
	out = args[1]
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	process_frame.connect(catch_first_frame)
	await frames(12)
	if args[0] == "route":
		if not await campaign_roundtrip(): return
	else:
		if not await open_profile(MAIN,"arabian","New saveZ"): return
		await frames(90)
		if not check_progress("cold"): return
		print("CONTINUITY reload OK ",loader.ParkTurn)
	quit(1 if failed else 0)
