# F03 Inc. Empty disposable profile, --fixed-fps 10 --disable-render-loop -- queue Astra <shots>.
# test_campaign_replay builds the first path and connects Bellows by mouse.
# All park changes below use the same public UI. CapturePark is a read-only witness.
extends "res://tools/test_campaign_replay.gd"

const EPOCH := 946684800 # 2000-01-01 UTC
const SECONDS_PER_TURN := 3750 # 006083f1..00608433, default 15000 / 4
const PERIOD := 30 * 86400
const RUNNING := 50 # science/rides/bellows.wad/bellows.sam, Upgrades[0].RunningCost

func use(node: Control, name: String) -> bool:
	if name == "attractions":
		if not await spend_before_building(): return false
		return await super.use(control("giz_attract"), name)
	if name != "park": return await super.use(node, name)
	# Stop the parent's replay here, before its first click on the gate menu.
	await wait_for_bankruptcy()
	return false

func one_row() -> TreeItem:
	var table: Tree = control("Loans")
	if not table or not table.get_root() or table.get_root().get_child_count() != 1: return null
	return table.get_root().get_first_child()

func spend_before_building() -> bool:
	var original = JSON.parse_string(loader.CapturePark())
	if original.GateOpenRequested or original.Paths.size() != 15 or original.Account.Balance != 49850 or not original.Objects.is_empty() or not original.Staff.is_empty():
		return stop("fresh Science, 15 paid path cells and no recurring costs")
	# Standard.sam LoanInfo[3]. Repeated payoff is a real expense (005c10f0),
	# even in the same month. No monthly boundary is needed to incur interest.
	if not await super.use(control("giz_finance"), "finance"): return false
	if not await super.use(control("ToolbarPopup").find_children("*", "Button", true, false)[1], "loans"): return false
	await frames(10)
	for cycle in 15:
		if cycle > 0 and not await super.use(control("AvailableLoans"), "available"): return false
		var offer := one_row()
		if not offer or offer.get_text(2) != "$ 10000" or offer.get_text(4) != "$ 365" or offer.get_text(5) != "$ 13140":
			return stop("Science loan 10,000, total payoff 13,140")
		if not await choose_row(control("Loans"), offer): return false
		if cycle == 0: shot("05a_offer")
		if not await super.use(control("TakeLoan"), "take loan"): return false
		if not await super.use(control("ConfirmYes"), "confirm loan"): return false
		if not await super.use(control("OutstandingLoans"), "outstanding"): return false
		var loan := one_row()
		if not loan or loan.get_text(1) != "$ 10000" or not await choose_row(control("Loans"), loan):
			return stop("one outstanding loan")
		if not await super.use(control("RepayLoan"), "repay"): return false
		if not await super.use(control("ConfirmYes"), "confirm payoff"): return false
		var account = JSON.parse_string(loader.CapturePark()).Account
		if account.Balance != 49850 - 3140 * (cycle + 1) or account.Loans.any(func(l): return l.Bought != 0):
			return stop("cycle %d, payoff and instalments together cost 3140" % (cycle + 1))
		print("F03_LOAN ",cycle + 1," T", loader.ParkTurn, " balance=",account.Balance)
	await key(KEY_ESCAPE)
	# Rebuild only paid cells already picked in 05_path. 16 * 9 + 2 = 146.
	# Keep 1290 for Bellows, queue and exit, leaving 30, less than one month's 50.
	for i in 17:
		var first := Vector2i(48,27)
		var last := Vector2i(56 if i < 16 else 49,27)
		var before := int(loader.ParkBalance)
		if not await super.use(label_button(["Demolish","Démolir"]), "demolish path"): return false
		if not await tile(first) or not await tile(last): return false
		if loader.ParkBalance != before: return stop("no refund for paid path")
		if not await super.use(label_button(["Path","Chemin"]), "path"): return false
		if not await tile(first) or not await tile(last): return false
		if loader.ParkBalance != before - 10 * (last.x - first.x + 1): return stop("rebuild paid cells")
	if not await super.use(label_button(["Select","Sélection"]), "select"): return false
	var now = JSON.parse_string(loader.CapturePark())
	if now.Account.Balance != 1290 or now.Paths.size() != original.Paths.size() or not original.Paths.all(func(p): return now.Paths.has(p)):
		return stop("same path and 1290 left")
	shot("05b_budget")
	return true

func month(t: int) -> int:
	return Time.get_date_dict_from_unix_time(EPOCH + t * SECONDS_PER_TURN).month

func wait_for_bankruptcy():
	var park = JSON.parse_string(loader.CapturePark())
	var rides := loader.find_children("*", "Node3D", true, false).filter(func(n): return n.has_meta("has_opened") and n.get_meta("has_opened"))
	var gates := loader.find_children("*ates_rse", "Node", true, false)
	if gates.size() != 1 or rides.size() != 1 or loader.GetRideStatus(rides[0]) != 0 or gates[0].GetVar("VAR_COMMAND", -1) == 2:
		return stop("one operating ride and no gate shutdown")
	if park.GateOpenRequested or park.Account.Balance != 30 or park.Objects.size() != 1 or park.Objects[0].TypeId != 1100 or park.Objects[0].Queue.size() != 5:
		return stop("Bellows connected, admission closed, balance 30")
	shot("09_before_close")
	var red := -1
	var closes := 0
	var last := int(park.Turn)
	var previous_month := month(last)
	var limit := frame + 16500
	while frame < limit:
		await frames(1)
		var turn := int(loader.ParkTurn)
		if loader.get_node_or_null("GameEndScreen") and turn == last: return stop("end outside a due month close")
		if turn == last: continue
		if turn != last + 1: return stop("skipped park turn")
		last = turn
		var current := month(turn)
		if previous_month == current:
			if loader.ParkBalance != 30 - closes * RUNNING or loader.get_node_or_null("GameEndScreen"): return stop("unexpected debit or early end")
			continue
		previous_month = current
		closes += 1
		var data = JSON.parse_string(loader.CapturePark())
		var account = data.Account
		if red < 0: red = turn
		if data.GateOpenRequested or account.Balance != 30 - RUNNING * closes or account.LastBalance != account.Balance or account.TurnEnteredRed != red:
			return stop("one 50 debit per close and original overdraft turn")
		# 005c0b10 and 00608d50. Six full periods, evaluated only on calendar closes.
		var due := (turn - red) * SECONDS_PER_TURN >= 6 * PERIOD
		print("F03_CLOSE ", JSON.stringify({"turn": turn, "date": loader.CurrentDateString, "red": red, "cash": account.Balance, "due": due}))
		if not due:
			if loader.get_node_or_null("GameEndScreen") or gates[0].GetVar("VAR_COMMAND", -1) == 2: return stop("premature loss")
			if closes == 1: shot("10_first_deficit")
			if closes == 6: shot("11_still_playing")
			continue
		if not await until(func(): return loader.get_node_or_null("GameEndScreen") != null, 4, "bankruptcy panel"): return
		var panel := loader.get_node("GameEndScreen")
		var captions := panel.find_children("*", "Label", true, false)
		if captions.size() != 1 or not captions[0].is_visible_in_tree() or "BANKRUPT" not in captions[0].text.to_upper():
			return stop("visible BANKRUPT caption in English")
		if gates[0].GetVar("VAR_COMMAND", -1) != 2 or loader.GetRideStatus(rides[0]) != 2: return stop("00649e60 gate shutdown and ride breakdown")
		shot("12_bankrupt")
		await frames(25)
		await key(KEY_ESCAPE)
		await frames(10)
		if loader.get_node_or_null("GameEndScreen") or loader.GetRideStatus(rides[0]) != 2: return stop("Escape dismisses the panel and leaves the park lost")
		shot("13_after_escape")
		if failed: return stop("capture failure")
		print("F03_NATURAL_BANKRUPTCY PASS first_red=",red," end=",turn," closes=",closes," final_balance=",account.Balance)
		quit(0)
		return
	return stop("clock did not reach natural bankruptcy")
