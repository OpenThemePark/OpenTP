extends "res://tools/test_palace_coaster.gd"

func build(m,park):
	if not ready_for_track(park) or m.Awards!=4:return stop("qualified palace crew")
	var lab=loader.get_node("visitors")
	var paid=lab.ResearchPaid
	for stage in [1,2]:
		if not await study(3180,stage):return
		if not await until(func():return lab.ProjectPercent(0)<0,5000,"level researched"):return
		await frames(24)
		var research=JSON.parse_string(loader.CapturePark()).VisitorState.Research
		print("PALACE lab ",loader.ParkTurn," ",research)
		if not research.get("Upgrades",[]).any(func(s):return s.ObjectId==3180 and s.Level==stage):return stop("catalogue upgrade")
		if lab.ResearchPaid-paid!=100*stage:return stop("research fees "+str(lab.ResearchPaid-paid))
		if m.GoldenTickets!=2 or m.SharesOwned!=13250:return stop("no prize for research")
	if not await save_checkpoint("C"):return
	print("PALACE studied ",loader.ParkTurn," ",lab.ResearchPaid-paid)
	quit(1 if failed else 0)

func study(id,stage) -> bool:
	if not await use(control("giz_attract"),"attractions"):return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"):return false
	if not await use(control("ResearchStart"),"start"):return false
	var projects:Tree=control("ResearchProjects")
	var target:TreeItem
	for row in projects.get_root().get_children():
		print("PALACE option ",row.get_metadata(1)," ",row.get_metadata(2)," ",row.get_text(0))
		if row.get_metadata(1)==id and row.get_metadata(2)==stage:target=row
	if not target:return stop("available project "+str(stage))
	projects.scroll_to_item(target,true)
	await frames(5)
	shot("200_list"+str(stage))
	if not await choose_row(projects,target):return false
	if not await use(control("ResearchConfirm"),"confirm project"):return false
	shot("201_lab"+str(stage))
	if not await use(control("ResearchDone"),"leave lab"):return false
	return true
