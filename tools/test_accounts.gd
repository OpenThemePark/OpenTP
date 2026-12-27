# B06. Use the same disposable Inc-17Prix profile as test_guest_needs.gd.
# --fixed-fps 10 --disable-render-loop --script res://tools/test_accounts.gd -- <shots>
# Real UI inputs, normal park speed. The inherited replay compares the entire
# T0 checkpoint and dismisses the introduction before handing over to build().
extends "res://tools/test_arabian_scorpions.gd"

# Arabian SAM level 0. [Upgrades.RunningCost, UsageInfo.InitPricePerUse,
# UsageInfo.InitCostOfGoods]. No paid research or construction in this run.
const TARIFFS := {
	3109: [130, 25, 0], # g-spnr
	3100: [60, 15, 0],  # scharm
	3102: [100, 10, 0], # mummy
	3108: [50, 10, 0],  # tbounce
	3140: [60, 25, 0],  # scorps, a fixed site
	3200: [35, 30, 12], # drinks
	3415: [35, 20, 15], # icecrm
	3206: [40, 25, 15], # balloon, two instances
}
const APRIL := 27326
const MAY := 28017
const PRINCIPAL := 10000
const PERIOD := 36
const PAYMENT := 365
const INTEREST := 87 # trunc((36 * 365 - 10000) / 36), 005c0b10

var books := {}
var tracking := false
var expected_loan_change := 0
var closes := 0
var days_seen := 0
var gate_total := 0
var sales_total := 0
var goods_total := 0
var running_total := 0
var salary_total := 0
var april_start := []

func frames(count: int):
	for i in count:
		await process_frame
		frame += 1
		# A loan confirmation can change cash without advancing the clock.
		if tracking and (loader.ParkTurn != books.Turn or loader.ParkBalance != books.Account.Balance):
			var data: Dictionary = JSON.parse_string(loader.CapturePark())
			if not reconcile(data):
				tracking = false
				return
			books = data

func build(m, park):
	if m.Number != 17 or park.Turn != 26840 or not park.GateOpenRequested:
		return stop("Arabian Inc-17Prix with the gates open")
	books = JSON.parse_string(loader.CapturePark())
	if books.Account.AdmissionFee != 32 or books.Staff.size() != 13 or payroll(books) != 488:
		return stop("admission and staff roster")
	if books.VisitorState.Rides.size() != 9 or operating(books) != 550:
		return stop("nine operating attractions including Scorpions")
	if books.VisitorState.Research.Teams.any(func(team): return team != null):
		return stop("no active research")
	var loans: Array = books.Account.Loans
	if loans.any(func(l): return l.Bought != 0) or loans.filter(func(l): return l.Available != 0).size() != 1:
		return stop("one available offer and no outstanding balance")
	var offer = loans[3]
	if offer.Available != 1 or offer.Amount != PRINCIPAL or offer.MonthlyRepayment != PAYMENT or offer.RepaymentPeriod != PERIOD:
		return stop("saved terms of offer 3")
	var initial_cash := int(books.Account.Balance)
	var initial_profit := int(books.Account.ProfitThisYear)
	print("B06_OPEN ", books.Turn, " bank=", initial_cash, " profit=", initial_profit, " offer=", offer)
	tracking = true
	if not await borrow(): return
	if not await until(func(): return closes == 1, 2000, "March close"): return
	if not await check_statistics("192_april"): return
	if not await until(func(): return closes == 2, 3000, "April close"): return
	if not await check_statistics("193_may"): return
	if not await pay_off(): return
	await frames(24)
	tracking = false
	if failed or days_seen < 31 or closes != 2 or expected_loan_change != 0: return stop("two monthly closes")
	var operating_gain := gate_total + sales_total - goods_total - running_total - salary_total
	if books.Account.Balance != initial_cash + operating_gain + PRINCIPAL - PAYMENT * PERIOD:
		return stop("whole-run balance")
	if books.Account.ProfitThisYear != initial_profit + operating_gain - (PERIOD + 2) * INTEREST:
		return stop("whole-run profit")
	if books.Account.Loans.any(func(l): return l.Bought != 0): return stop("debt cleared")
	shot("195_repaid")
	print("B06_OK turn=", books.Turn, " days=", days_seen, " gate=", gate_total, " sales=", sales_total,
		" goods=", goods_total, " running=", running_total, " wages=", salary_total,
		" borrowed=", PRINCIPAL, " repaid=", PERIOD * PAYMENT, " bank=", books.Account.Balance, " profit=", books.Account.ProfitThisYear)
	quit(1 if failed else 0)

func payroll(data: Dictionary) -> int:
	var total := 0
	for employee in data.Staff: total += int(employee.MonthlyWage)
	return total

func operating(data: Dictionary) -> int:
	# All five queues have opened. 005defff charges broken rides too.
	# stree, resrch and train_rm declare no running costs in this park.
	var total := 0
	for site in data.VisitorState.Rides:
		if int(site.Status) not in [1, 3]: total += int(TARIFFS[int(site.TypeId)][0])
	return total

func reconcile(now: Dictionary) -> bool:
	var turn := int(now.Turn)
	var elapsed := turn - int(books.Turn)
	if elapsed not in [0, 1]: return stop("no skipped park turns " + str([books.Turn, turn]))
	# 006083f1..00608433. The date advances after the visitors settle.
	var today := Time.get_date_dict_from_unix_time(946684800 + turn * 3750)
	var prior := Time.get_date_dict_from_unix_time(946684800 + int(books.Turn) * 3750)
	var month: bool = prior.month != today.month
	if month != (elapsed == 1 and turn in [APRIL, MAY]): return stop("calendar month boundary")
	if prior.day != today.day:
		days_seen += 1
		var date := str(loader.CurrentDateString).split(".")
		if date.size() != 3 or int(date[0]) != today.day or date[2] != "03":
			return stop("calendar day " + str([turn, today, date]))
		print("B06_DAY ", turn, " ", loader.CurrentDateString)

	var guests := {}
	for p in books.VisitorState.Visitors.People: guests[int(p.Id)] = p
	var gate := 0
	var paid := {}
	for p in now.VisitorState.Visitors.People:
		var old = guests.get(int(p.Id))
		if not old: continue
		if not old.Paid and p.Paid:
			if p.Spent != old.Spent + 32 or p.Cash != old.Cash: return stop("admission " + str(p.Id))
			gate += 32
		if old.State != 20 or p.State != 19: continue
		if old.RideId != p.RideId or p.Owed != 0 or p.Spent != old.Spent + old.Owed or p.Cash != old.Cash - old.Owed:
			return stop("individual receipt " + str([turn, p.Id]))
		paid[int(p.RideId)] = int(paid.get(int(p.RideId), 0)) + int(old.Owed)

	var previous := {}
	for site in books.VisitorState.Rides: previous[int(site.Ride.Id)] = site.Ride
	var gross := 0
	var goods := 0
	for site in now.VisitorState.Rides:
		var id := int(site.Ride.Id)
		var ride = site.Ride
		var old = previous[id]
		var tariff: Array = TARIFFS[int(site.TypeId)]
		var served := int(ride.Customers - old.Customers)
		var income := served * int(tariff[1])
		if served < 0 or ride.Takings != old.Takings + income or paid.get(id, 0) != income:
			return stop("customer and till agree " + str([turn, id, paid, income, ride.Takings - old.Takings]))
		gross += income
		goods += served * int(tariff[2])
		if month:
			if ride.ThisMonth != 0 or ride.LastMonth != old.ThisMonth + served: return stop("customer counter rolled over " + str(id))
		elif ride.ThisMonth != old.ThisMonth + served or ride.LastMonth != old.LastMonth:
			return stop("no early customer rollover " + str(id))
	if now.VisitorState.Sales != books.VisitorState.Sales + gross: return stop("sales ledger " + str(turn))
	gate_total += gate
	sales_total += gross
	goods_total += goods
	var cash := gate + gross - goods
	var profit := cash
	var loan = now.Account.Loans[3]
	var previous_loan = books.Account.Loans[3]
	var change := int(loan.Bought - previous_loan.Bought)
	if change != 0:
		if change != expected_loan_change or loan.MonthsRepaid != 0: return stop("unexpected loan transition")
		expected_loan_change = 0
		if change == 1:
			cash += PRINCIPAL # 005c0fc0 leaves annual profit untouched.
		else:
			# 005c1122..005c11d7 withdraws the outstanding instalments,
			# then deducts the rounded interest over the original term.
			if previous_loan.MonthsRepaid != 2: return stop("two instalments paid")
			cash -= (PERIOD - 2) * PAYMENT
			profit -= PERIOD * INTEREST
		print("B06_LOAN ", turn, " change=", change, " balance=", now.Account.Balance, " profit=", now.Account.ProfitThisYear)
	elif loan.MonthsRepaid != previous_loan.MonthsRepaid + int(month):
		return stop("exactly one instalment at each close")

	if month:
		closes += 1
		var wages := payroll(now)
		var running := operating(now)
		if loan.Bought != 1 or loan.MonthsRepaid != closes or wages != 488 or running <= 0:
			return stop("monthly obligations " + str([loan, wages, running]))
		running_total += running
		salary_total += wages
		cash -= running + wages + PAYMENT
		profit -= running + wages + INTEREST
		print("B06_CLOSE ", turn, " date=", loader.CurrentDateString, " wages=", wages, " running=", running,
			" payment=", PAYMENT, " interest=", INTEREST, " sales=", gross, " gate=", gate, " goods=", goods,
			" before=", books.Account.Balance, " after=", now.Account.Balance, " net_change=", cash)
		if turn == APRIL:
			april_start = [now.Account.Balance, gate_total, sales_total, goods_total]
		else:
			var entry := gate_total - int(april_start[1])
			var sales := sales_total - int(april_start[2])
			var cost := goods_total - int(april_start[3])
			if mini(entry, mini(sales, cost)) <= 0 or now.Account.Balance != april_start[0] + entry + sales - cost - running - wages - PAYMENT:
				return stop("reconcile full month of April")
			print("B06_APRIL opening=", april_start[0], " admissions=", entry, " sales=", sales, " goods=", cost, " closing=", now.Account.Balance)
	if now.Account.Balance != books.Account.Balance + cash or now.Account.ProfitThisYear != books.Account.ProfitThisYear + profit:
		return stop("ledger imbalance " + str([turn, books.Account.Balance, cash, now.Account.Balance, books.Account.ProfitThisYear, profit, now.Account.ProfitThisYear]))
	return true

func finance_page(index: int) -> bool:
	if not await use(control("giz_finance"), "finance"): return false
	if not await use(control("ToolbarPopup").find_children("*", "Button", true, false)[index], "loans" if index == 1 else "statistics"): return false
	await frames(10)
	return true

func one_loan(outstanding: bool, repaid: int) -> TreeItem:
	var table: Tree = control("Loans")
	if not table or not table.get_root() or table.get_root().get_child_count() != 1: return null
	var row := table.get_root().get_first_child()
	var remaining := PERIOD - repaid
	var cells := ["$ 10000", "$ 365", str(remaining), "$ " + str(PAYMENT * remaining)] if outstanding else ["36", "$ 10000", "20 %", "$ 365", "$ 13140"]
	for i in cells.size():
		if row.get_text(i + 1) != cells[i]: return null
	return row

func borrow() -> bool:
	if not await finance_page(1): return false
	var offer := one_loan(false, 0)
	if not offer or not await choose_row(control("Loans"), offer): return stop("select offer with saved terms")
	shot("190_offer")
	if not await use(control("TakeLoan"), "take loan"): return false
	expected_loan_change = 1
	if not await use(control("ConfirmYes"), "confirm loan"): return false
	if expected_loan_change != 0 or not await use(control("OutstandingLoans"), "outstanding"): return stop("loan issued")
	await frames(10)
	if not one_loan(true, 0): return stop("36 instalments outstanding")
	shot("191_credit")
	await key(KEY_ESCAPE)
	return true

func check_statistics(image: String) -> bool:
	if not await finance_page(0): return false
	# IncFinanceDialog.Statistics refreshes every quarter second. Compare
	# each caption/value grid to the ledger for the same rendered frame.
	for i in 45:
		await frames(1)
		var balance_ok := false
		var expenses_ok := false
		for grid in root.find_children("*", "GridContainer", true, false):
			if not grid.is_visible_in_tree() or grid.columns != 2: continue
			if grid.get_child_count() == 10 and grid.get_child(2) is Label and grid.get_child(2).text == "Profit this year":
				balance_ok = grid.get_child(1).text == "$ " + str(int(books.Account.Balance)) and grid.get_child(3).text == "$ " + str(int(books.Account.ProfitThisYear)) and grid.get_child(9).text == "$ " + str((PERIOD - closes) * PAYMENT)
			if grid.get_child_count() == 6 and grid.get_child(3) is Label and grid.get_child(5) is Label:
				if grid.get_child(3).text == "$ " + str(running_total) and grid.get_child(5).text == "$ " + str(salary_total):
					expenses_ok = true
		if balance_ok and expenses_ok:
			shot(image)
			await key(KEY_ESCAPE)
			return true
	return stop("bank, profit, debt, operating costs and payroll in financial statistics")

func pay_off() -> bool:
	if not await finance_page(1): return false
	if not await use(control("OutstandingLoans"), "outstanding"): return false
	await frames(10)
	var loan := one_loan(true, 2)
	if not loan or not await choose_row(control("Loans"), loan): return stop("34 instalments outstanding")
	shot("194_payoff")
	if not await use(control("RepayLoan"), "repay remaining balance"): return false
	expected_loan_change = -1
	if not await use(control("ConfirmYes"), "confirm repayment"): return false
	await frames(10)
	var table: Tree = control("Loans")
	if expected_loan_change != 0 or not table or table.get_root().get_child_count() != 0: return stop("outstanding list empty")
	await key(KEY_ESCAPE)
	return true
