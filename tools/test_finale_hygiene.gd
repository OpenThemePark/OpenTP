# Named G from Arabian, then Water through the atlas. Existing staff keep
# cleaning while the player researches and plants a grove in open land.
extends "res://tools/test_finale_security.gd"

func build(m, park):
	if not m.HasAward(4) or m.Awards != 3 or m.SharesOwned != 13250: return stop("security checkpoint")
	if not await travel("water","AtlasPrevious",3): return
	await frames(120)
	if m.Here or not m.HasAward(4) or m.ChallengeStage(26)!=4: return stop("Water after guard")
	if not await save_checkpoint("A"): return
	if not await start_tree(): return
	for i in 200:
		await frames(24)
		if loader.get_node("visitors").ResearchDone(2409): break
	if not loader.get_node("visitors").ResearchDone(2409): return stop("Large Tree research")
	if not await save_checkpoint("B"): return
	print("TREES researched")
	quit(0)

func start_tree() -> bool:
	if not await use(control("giz_attract"), "attractions"): return false
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[2],"laboratory"): return false
	if not await use(control("ResearchStart"), "start"): return false
	var projects: Tree = control("ResearchProjects")
	var target: TreeItem
	for row in projects.get_root().get_children():
		var title := row.get_text(0).to_lower()
		print("TREES project ",row.get_text(0)," ",row.get_text(1))
		if "tree" in title and "large" in title: target=row
	if not target: return stop("large tree project")
	await scroll_to_challenge(projects,target)
	if not await choose_row(projects,target): return false
	if not await use(control("ResearchConfirm"), "fund tree research"): return false
	if not await use(control("ResearchDone"), "leave lab"): return false
	await frames(20)
	print("TREES planning ",JSON.parse_string(loader.CapturePark()).VisitorState.Research)
	return true
