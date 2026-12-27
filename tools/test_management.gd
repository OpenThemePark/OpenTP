# B06 start and invariant checks. Continue after a fully settled loan.
extends "res://tools/test_accounts.gd"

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
	if not await check_holdings(): return
	if not await opinions(): return
	if not await check_sales(): return
	if not await change_drinks(): return
	if not await check_drinks_row(): return
	if not await fresh_sale(): return
	if not await check_sales(): return
	print("F04_OK T=",loader.ParkTurn," drinks=30->31 unit_goods=12 shares=13250 tickets=2")
	quit(1 if failed else 0)

func state_f04() -> Dictionary:
	return JSON.parse_string(loader.CapturePark())

func page_f04(button:String, index:int) -> bool:
	if not await use(control(button),button): return false
	var popup = control("ToolbarPopup")
	if not popup: return stop("missing toolbar popup")
	var options = popup.find_children("*","Button",true,false)
	if options.size() <= index: return stop("missing option " + button)
	if not await use(options[index],button+" option "+str(index)): return false
	await frames(9)
	return true

func figures_f04(caption:String) -> Array:
	for grid in root.find_children("*","GridContainer",true,false):
		if not grid.is_visible_in_tree() or grid.columns != 2 or grid.get_child_count()<2: continue
		if not grid.get_child(0) is Label or grid.get_child(0).text != caption: continue
		var values := []
		for i in range(1,grid.get_child_count(),2):
			if not grid.get_child(i) is Label: return []
			values.append(grid.get_child(i).text)
		return values
	return []

func check_holdings() -> bool:
	var owned := {}
	for entry in state_f04().Campaign:
		if entry.Section == "campaign": owned[entry.Key]=int(entry.Value)
	if owned.get("shares") != 12250 or owned.get("tickets") != 2: return stop("campaign wallet")
	if not await finance_page(2): return false
	var values := figures_f04("Current Share Price")
	if values != ["n/a","13250","n/a","2"]: return stop("portfolio " + str(values))
	print("F04_PORTFOLIO initial=1000 earned=12250 owned=13250 tickets=2 quote_unavailable=true")
	shot("196_shares")
	await key(KEY_ESCAPE)
	return true

func opinions() -> bool:
	if not await page_f04("giz_visitors",1): return false
	var table:Tree=control("Visitors")
	if not table or not table.get_root(): return stop("visitor list")
	# English THOUGHTS.str. Only match the corresponding person's current thought.
	var thoughts := {1:"Hungry",2:"Thirsty",3:"Hungry and thirsty",4:"Need the toilet",5:"I liked that!",6:"I didn't like that",7:"Too messy",9:"Happy!",11:"Unhappy",14:"Feeling sick"}
	for attempt in 30:
		await frames(1)
		var data := state_f04()
		var by_id := {}
		for person in data.VisitorState.Visitors.People: by_id[int(person.Id)]=person
		if table.get_root().get_child_count() != by_id.size(): continue
		var count := 0
		var texts := {}
		for row in table.get_root().get_children():
			var person = by_id.get(int(row.get_metadata(0)))
			if not person or row.get_text(2) != str(int(person.Happiness))+" %":
				count=-1
				break
			var thought := int(person.Thought)
			if not thoughts.has(thought): continue
			if row.get_text(3) != thoughts[thought]:
				count=-1
				break
			texts[thought]=true
			count+=1
		if count < 2 or texts.size()<2: continue
		print("F04_OPINIONS T=",data.Turn," satisfaction=",by_id.size()," decoded=",count," thought_ids=",texts.keys())
		shot("197_opinions")
		await key(KEY_ESCAPE)
		return true
	return stop("visitor IDs, satisfaction and decoded thoughts")

func check_sales() -> bool:
	if not await finance_page(0): return false
	var values := []
	for attempt in 30:
		await frames(1)
		var data := state_f04()
		var rides := 0
		var shops := 0
		for site in data.VisitorState.Rides:
			if int(site.TypeId) in [3200,3206,3415]: shops+=int(site.Ride.Takings)
			else: rides+=int(site.Ride.Takings)
		values=figures_f04("Gate Takings")
		if values != ["n/a","$ "+str(rides),"$ "+str(shops),"$ 0","$ 0","$ "+str(int(data.VisitorState.Sales))]: continue
		if shops+rides != int(data.VisitorState.Sales): return stop("sum of all nine tills")
		print("F04_SALES T=",data.Turn," receipts=",values)
		shot("198_sales_"+str(int(data.Turn)))
		await key(KEY_ESCAPE)
		return true
	return stop("sales by category " + str(values))

func drinks_f04(data:Dictionary) -> Dictionary:
	for site in data.VisitorState.Rides:
		if int(site.TypeId)==3200: return site.Ride
	return {}

func change_drinks() -> bool:
	await pan(KEY_Z,5) # Same framing as test_guest_needs.gd.
	var panel: Control
	for point in [Vector2i(45,27),Vector2i(46,27),Vector2i(45,28),Vector2i(46,28)]:
		if not await tile(point): return false
		await frames(8)
		panel=control("Ride")
		if panel: break
		await key(KEY_ESCAPE)
	if not panel: return stop("drinks window")
	var slider:HSlider=panel.find_child("Price",true,false)
	if not slider or slider.value!=30: return stop("original drinks price")
	if not await use(panel.find_child("PriceMore",true,false),"raise price"): return false
	await frames(6)
	if slider.value!=31 or drinks_f04(state_f04()).Price!=31: return stop("live price")
	shot("199_price")
	return await use(panel.find_child("Done",true,false),"close shop window")

func check_drinks_row() -> bool:
	if not await page_f04("giz_attract",3): return false
	var table:Tree=control("Attractions")
	if not table or not table.get_root(): return stop("attraction finance table")
	var found:TreeItem
	for row in table.get_root().get_children():
		if row.get_text(2)=="$ 31" and row.get_text(3)=="$ 35":
			if found: return stop("ambiguous changed price")
			found=row
	if not found: return stop("changed price and running cost missing")
	if not await choose_row(table,found): return false
	for attempt in 30:
		await frames(1)
		var ride := drinks_f04(state_f04())
		var values := figures_f04("Total takings")
		if values.size()<2 or values[0]!="$ "+str(int(ride.Takings)) or values[1]!="$ 12": continue
		print("F04_PRICE ",found.get_text(0)," price=",found.get_text(2)," monthly=",found.get_text(3)," receipts=",values)
		shot("200_attraction_finance")
		await key(KEY_ESCAPE)
		return true
	return stop("drinks till and cost of goods")

func fresh_sale() -> bool:
	var prev := state_f04()
	var target := int(drinks_f04(prev).Id)
	for attempt in 2200:
		await frames(1)
		if loader.ParkTurn == prev.Turn: continue
		var data := state_f04()
		if data.Turn != prev.Turn+1: return stop("non-contiguous payment")
		var before := drinks_f04(prev)
		var after := drinks_f04(data)
		if after.Price!=31: return stop("price reverted")
		if after.Takings == before.Takings+31 and after.Customers==before.Customers+1:
			var payer = null
			for guest in prev.VisitorState.Visitors.People:
				if guest.State==20 and guest.RideId==target and guest.Owed==31: payer=guest
			if not payer: return stop("31 owed before payment")
			var paid := false
			for guest in data.VisitorState.Visitors.People:
				if guest.Id==payer.Id and guest.State==19 and guest.RideId==target and guest.Owed==0 and guest.Cash==payer.Cash-31 and guest.Spent==payer.Spent+31: paid=true
			if not paid: return stop("named customer payment")
			var gross := int(data.VisitorState.Sales-prev.VisitorState.Sales)
			if gross<31: return stop("missing sale")
			# Require an isolated receipt, without any gate, payroll or other till adjustment.
			if gross==31 and data.Account.Balance==prev.Account.Balance+19 and data.Account.ProfitThisYear==prev.Account.ProfitThisYear+19:
				print("F04_PAYMENT T=",data.Turn," visitor=",payer.Id," price=31 goods=12 net=19 bank=",prev.Account.Balance,"->",data.Account.Balance)
				return true
		prev=data
	return stop("isolated gross 31 and net 19")
