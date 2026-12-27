# Water, Astra M from inc17bn. Old checkpoint -> February forecast X -> March weather Y.
# Cold X and cold Y each load a single named copy via the campaign UI.
extends "res://tools/test_campaign_replay.gd"

const FEB := 34376
const MAR := 35044
const DATA := "user://saves/Astra/water/Water.otpsave"

func next_crt(seed: int) -> int:
	return (seed * 214013 + 2531011) & 0xffffffff

func forecast(seed: int) -> Dictionary:
	# Water Seasons[1] = (0,25,0,0). Independent from WeatherScheduleGeneratorCore.
	var roll := next_crt(seed)
	var rain := ((roll >> 16) & 32767) % 100 < 25
	# Past Water's one-year gate, both outcomes consume a quality draw:
	# 006427fd for chance, 00642861 for rain or 00642929 for normal.
	roll = next_crt(roll)
	var raw := (roll >> 16) & 32767
	return {"Random":roll, "Month":3, "Kind":2 if rain else 0, "Duration":3,
		"Quality": raw % 40 if rain else 40 + raw % 55}

func check_day(w: Dictionary, expected: Dictionary, pending: bool) -> bool:
	if int(w.Random) != int(expected.Random): return stop("one weather stream, exact draw count " + str([w, expected]))
	if pending and w.Current.Kind != 0: return stop("the forecast must wait until March")
	if not pending and w.Pending != null: return stop("forecast consumed once")
	var slot = w.Pending if pending else w.Current
	if not slot: return stop("missing descriptor")
	for k in ["Month","Duration","Quality","Kind"]:
		if slot[k] != expected[k]: return stop("weather " + k + " " + str([slot, expected]))
	return true

func show_weather(kind: int, image: String) -> bool:
	await frames(36)
	var weather = loader.get_node_or_null("ParkWeather")
	if kind == 2:
		if not weather or weather.Current != 1: return stop("Water rain shown")
		var fall = weather.get_node_or_null("Precipitation")
		if not fall or not fall.get_children().any(func(n): return n is GPUParticles3D and n.emitting and n.is_visible_in_tree()): return stop("rain emitter visible")
		for i in 8:
			RenderingServer.force_draw(false, 0.1)
			await frames(1)
	elif weather and weather.Current != 0: return stop("normal weather without precipitation")
	shot(image)
	return true

func run():
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["old","pending","applied"]:
		quit(2)
		return
	var phase := args[0]
	player = "Astra"
	out = args[1]
	var expected = JSON.parse_string(FileAccess.get_file_as_string(DATA))
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"): return
	if not await use(control("tile1"),"Inc"): return
	if not await until(func():return loader.CurrentLevel == "wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0") != null,300,"profile"):return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel == "water",600,"Water"):return
	var live = JSON.parse_string(loader.CapturePark())
	if not live.get("IncWeather") or live.Turn != expected.Turn or live.Account != expected.Account or live.VisitorState.Visitors.Random != expected.VisitorState.Visitors.Random or live.VisitorState.Arrival != expected.VisitorState.Arrival:
		return stop("weather, turn, account, visitors RNG and transport state on load")
	# Two Water February traces from Game.exe 00641f60, independent of the live seed.
	if forecast(1031865002) != {"Random":2317203060, "Month":3, "Kind":2, "Duration":3, "Quality":29}:
		return stop("native rain forecast fixture")
	if forecast(3769906618) != {"Random":3882418692, "Month":3, "Kind":0, "Duration":3, "Quality":58}:
		return stop("native normal forecast fixture")
	var w = live.IncWeather
	var oracle := {}
	if phase == "old":
		if expected.has("IncWeather") or live.Turn != 34288 or w.Current.Month != -1 or w.Current.Kind != 0 or w.Pending != null:
			return stop("old save starts clear, no historical weather draws")
		oracle = forecast(int(w.Random))
		print("WEATHER_ORACLE ", JSON.stringify({"seed":w.Random,"expected":oracle}))
		if not await until(func():return loader.ParkTurn == FEB,400,"February 2004"): return
		w = JSON.parse_string(loader.CapturePark()).IncWeather
		print("WEATHER_READBACK ", JSON.stringify(w))
		if not check_day(w, oracle, true):return
		print("WEATHER_FORECAST ",JSON.stringify(w))
		shot("01_pending")
		if not await save_checkpoint("X"):return
	else:
		if expected.IncWeather != w: return stop("same current and pending forecasts on cold load")
		var descriptor = w.Pending if phase == "pending" else w.Current
		if not descriptor: return stop("named checkpoint has the requested state")
		oracle = descriptor.duplicate()
		oracle.Random = w.Random
		if not check_day(w,oracle,phase == "pending"): return
	if phase != "applied":
		if not await until(func():return loader.ParkTurn == MAR,2200,"March 2004"):return
		w = JSON.parse_string(loader.CapturePark()).IncWeather
		if not check_day(w,oracle,false):return
	if not await show_weather(int(w.Current.Kind),"02_march"):return
	if phase == "old" and not await save_checkpoint("Y"):return
	if failed:return stop("captures")
	print("WEATHER_CALENDAR PASS ",phase," ", JSON.stringify(w))
	quit(0)
