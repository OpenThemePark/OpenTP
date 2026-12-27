# Inc 11, Profit Maximisation. Start from the old Water Q, then branch from
# the very same acceptance P. test_polar_resume selects Astra and enters Water.
extends "res://tools/test_polar_resume.gd"

const PROFIT := 11
# ParkMissions.SharesOwned adds the initial issue to the campaign supplement.
const INITIAL_SHARES := 1000
const CAMPAIGN_SHARES := 9900
const DAY_SECONDS := 86400
const TURN_SECONDS := 3750
const NOV := 23847  # 1 Nov 2002. Q was saved on 27 Oct, no historical ledger.
const DEC := 24538
const JAN := 25252
const FEB := 25967
const MAR := 26612
const SOURCE := "user://saves/Astra/water/Water.otpsave"

func profit_data() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func profit_slot(data: Dictionary) -> Dictionary:
	var slot := {"result":-1, "losses":0, "state":0}
	for entry in data.Campaign:
		if entry.Section == "offers-water" and entry.Key.begins_with("11."):
			slot[entry.Key.trim_prefix("11.")] = int(entry.Value)
		if entry.Section == "challenges" and entry.Key == "11": slot.result = int(entry.Value)
	return slot

func check_profile_shares(m, data: Dictionary) -> bool:
	var entries: Array = data.Campaign.filter(func(e): return e.Section == "campaign" and e.Key == "shares")
	if entries.size() != 1 or entries[0].Value != CAMPAIGN_SHARES:
		return stop("Water campaign share supplement " + str(entries))
	if m.SharesOwned != INITIAL_SHARES + CAMPAIGN_SHARES:
		return stop("Water total shares " + str(m.SharesOwned))
	return true

func profit_net(month: Dictionary) -> int:
	return int(month.Income - month.Spending)

func opening_balance(park: Dictionary) -> int:
	return int(park.Account.Balance) - profit_net(park.Account.IncHistory.Current)

func at_turn(turn: int) -> bool:
	if turn < loader.ParkTurn: return stop("missed turn " + str(turn))
	return await until(func():return loader.ParkTurn == turn, 3 * (turn - int(loader.ParkTurn)) + 80, "turn " + str(turn))

# The native signed whole-day quotient becomes zero *below* one day.
func profit_due(slot: Dictionary) -> int:
	var seconds := int(slot.end) * DAY_SECONDS + int(slot.deadlineSecond)
	return floori(float(seconds - DAY_SECONDS) / TURN_SECONDS) + 1

func win_or_prepare(m) -> bool:
	if not await at_turn(NOV): return false
	var first := profit_data()
	if first.Account.IncHistory.Partial or first.Account.IncHistory.get("Closed") != null or profit_slot(first).has("offer"):
		return stop("ignore incomplete October on migration")
	print("F11_PARTIAL T",NOV," ",JSON.stringify(first.Account.IncHistory))
	if not await at_turn(DEC - 1):return false
	if m.ChallengeStage(PROFIT) != 0 or profit_slot(profit_data()).has("offer"): return stop("no offer from an open month")
	if not await at_turn(DEC):return false
	var second := profit_data()
	var closed = second.Account.IncHistory.get("Closed")
	if not closed or closed.Takings < 550 or profit_net(closed) != opening_balance(second) - opening_balance(first):
		return stop("November admissions and sales plus balanced ledger")
	print("F11_TRIGGER T",DEC," ",JSON.stringify(closed))
	# 005b9880, five days before the first offer. Let the board apply its cooldown.
	if not await until(func():return m.ChallengeStage(PROFIT) == 1, 1500,"Profit Maximisation offered"): return false
	var offer := profit_slot(profit_data())
	if offer.type != 34 or offer.losses != 0 or offer.result != -1 or offer.offer != floori(DEC * 3750.0 / DAY_SECONDS) + 5:
		return stop("type 34 offered after five days")
	var began := int(loader.ParkTurn)
	if not await take_offer(m,PROFIT,"profit maximisation"):return false
	var accepted := profit_slot(profit_data())
	var accepted_second := (int(accepted.end) - 31) * DAY_SECONDS + int(accepted.deadlineSecond)
	if accepted.state != 2 or accepted_second % TURN_SECONDS != 0 or accepted_second < began * TURN_SECONDS or accepted_second > loader.ParkTurn * TURN_SECONDS:
		return stop("31-day preparation")
	# Common branch point, written by Escape > Save. No changes to the game after
	# accepting on the winning branch. The loss branch reloads this named file.
	if not await save_checkpoint("P"):return false
	print("F11_ACCEPT ",JSON.stringify(accepted)," T",loader.ParkTurn)
	return true

# Take and immediately repay the only loan offered to this park. Each cycle
# earns 10000 and spends 13140, without buying a ride or changing the price.
func pay_interest() -> bool:
	# Let the arrival overlay close before the first toolbar click.
	await frames(36)
	if not await use(control("giz_finance"),"finance"):return false
	if not await until(func():return control("ToolbarPopup")!=null,36,"finance popup after park arrival"):return false
	var popup:=control("ToolbarPopup").find_children("*","Button",true,false)
	if popup.size()<2:return stop("loans tab in finance popup")
	if not await use(popup[1],"loans"):return false
	await frames(10)
	var before = profit_data().Account.IncHistory.Current
	for i in 6:
		if i > 0 and not await use(control("AvailableLoans"),"available"):return false
		for take in [true,false]:
			if not take and not await use(control("OutstandingLoans"),"outstanding"):return false
			var table: Tree = control("Loans")
			if not table or not table.get_root() or table.get_root().get_child_count() != 1:return stop("one loan")
			var item := table.get_root().get_first_child()
			if item.get_text(2 if take else 1) != "$ 10000" or item.get_text(5 if take else 4) != "$ 13140":return stop("Water loan terms")
			if not await choose_row(table,item):return false
			if not await use(control("TakeLoan" if take else "RepayLoan"),"take" if take else "repay"):return false
			if not await use(control("ConfirmYes"),"confirm"):return false
		var ledger = profit_data().Account
		var current = ledger.IncHistory.Current
		if loader.ParkTurn >= JAN or ledger.Loans[3].Bought != 0 or current.Income - before.Income - (current.Takings - before.Takings) != 10000 * (i+1) or current.Spending - before.Spending < 13140 * (i+1):
			return stop("loans affect totals but not admissions or sales")
	shot("34_interest")
	await key(KEY_ESCAPE)
	return true

func observe_result(m, lose: bool) -> bool:
	var start := profit_data()
	var active_turn := profit_due(profit_slot(start))
	if not await at_turn(JAN):return false
	var jan := profit_data()
	var december = jan.Account.IncHistory.Closed
	print("F11_DECEMBER ", JSON.stringify(december), " T",JAN)
	if profit_net(december) != opening_balance(jan) - opening_balance(start) or (profit_net(december) < 1000) != lose:
		return stop("December net on chosen branch")
	if not await at_turn(active_turn - 1):return false
	if m.ChallengeStage(PROFIT) != 2:return stop("preparing until the native deadline")
	if not await at_turn(active_turn):return false
	var running := profit_slot(profit_data())
	if running.state != 3 or running.value != profit_net(december) or running.end * DAY_SECONDS + running.deadlineSecond != active_turn * TURN_SECONDS + 62 * DAY_SECONDS:
		return stop("running, 62 days and last closed month")
	print("F11_RUNNING ",JSON.stringify(running)," T",active_turn)
	shot("35_active")
	if lose:
		if not await at_turn(active_turn + 1):return false
		if m.ChallengeStage(PROFIT) != 1:return stop("loss on the first failing check")
	else:
		var previous := jan
		for close in [FEB,MAR]:
			if not await at_turn(close + 1):return false
			var data := profit_data()
			var month = data.Account.IncHistory.Closed
			print("F11_MAINTAIN ",JSON.stringify(month)," T",loader.ParkTurn)
			if m.ChallengeStage(PROFIT) != 3 or m.ChallengeValue(PROFIT) != profit_net(month) or profit_net(month) < 1000 or profit_net(month) != opening_balance(data) - opening_balance(previous):
				return stop("maintain the last closed month's profit")
			previous = data
		var due := profit_due(running)
		if not await at_turn(due - 1):return false
		if m.ChallengeStage(PROFIT) != 3 or m.GoldenTickets != 4:return stop("no early reward")
		if not await at_turn(due):return false
	var result := profit_data()
	var slot := profit_slot(result)
	var now = result.Account.IncHistory.Current
	if slot.result != int(not lose) or slot.state != (1 if lose else 4) or slot.losses != int(lose):
		return stop("one loss or definitive won slot")
	if not check_profile_shares(m,result):return false
	if m.GoldenTickets != (4 if lose else 6) or m.PromotionLevel != 5 or now.Income != now.Takings:
		return stop("two tickets only on success, no cash prize")
	await frames(26)
	shot("36_lost" if lose else "36_won")
	if not await save_checkpoint("L" if lose else "W"):return false
	print("F11_", "LOST" if lose else "WON", "_OK T",result.Turn," ",JSON.stringify(slot)," tickets=",m.GoldenTickets)
	return true

func play_expanded(m,park):
	var stage := OS.get_environment("OPENTPI_PROFIT_CASE")
	var disk = JSON.parse_string(FileAccess.get_file_as_string(SOURCE))
	if park.Turn != disk.Turn or park.Account.Balance != disk.Account.Balance or park.VisitorState.Visitors.Random != disk.VisitorState.Visitors.Random or park.Campaign != disk.Campaign:
		return stop("T0 Water turn, balance, visitor random and campaign")
	var history = park.Account.get("IncHistory")
	if stage == "win":
		if park.Turn != 23734 or disk.Account.has("IncHistory") or history != null:
			return stop("old Water Q with a truncated first period")
	elif stage not in ["lose","cold"] or not history or history != disk.Account.IncHistory:
		return stop("exact restored ledger on P or W")
	if not await until(func():return m.Number == 14 and m.ChallengeStage(PROFIT) >= 0,120,"mission 14 and Water challenge 11"):return
	if not check_profile_shares(m,park):return
	if m.PromotionLevel != 5:return stop("Water promotion " + str(m.PromotionLevel))
	if park.Account.AdmissionFee != 38:return stop("Water admission " + str(park.Account.AdmissionFee))
	print("F11_PROFILE T",park.Turn," shares=",m.SharesOwned," promotion=",m.PromotionLevel," admission=",park.Account.AdmissionFee)
	if stage == "cold":
		var won := profit_slot(park)
		if won.result != 1 or won.state != 4 or m.ChallengeStage(PROFIT) != 4 or m.GoldenTickets != 6:return stop("victory and tickets restored")
		await frames(250)
		var after := profit_data()
		if not check_profile_shares(m,after):return
		if m.GoldenTickets != 6 or m.ChallengeStage(PROFIT) != 4 or won != profit_slot(after):return stop("no repeated result")
		shot("37_persisted")
		print("F11_COLD_OK T",loader.ParkTurn," tickets=",m.GoldenTickets)
	else:
		if m.GoldenTickets != 4:return stop("four tickets before result")
		if stage == "win":
			if not await win_or_prepare(m):return
		else:
			if m.ChallengeStage(PROFIT) != 2 or profit_slot(park).result != -1:return stop("same acceptance P")
			if not await pay_interest():return
		if not await observe_result(m,stage == "lose"):return
	quit(1 if failed else 0)
