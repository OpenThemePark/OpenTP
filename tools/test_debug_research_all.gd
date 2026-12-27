extends "res://tools/test_world_crowd.gd"

func catalogue_count()->int:
	if not await use(control("giz_attract"),"attractions"):return -1
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"catalogue"):return -1
	await frames(9)
	var rows:=0
	for tree:Tree in root.find_children("*","Tree",true,false):
		if tree.is_visible_in_tree() and tree.get_root()!=null:
			rows+=tree.get_root().get_child_count()
	shot("catalogue_"+str(rows))
	await key(KEY_ESCAPE)
	await frames(4)
	return rows

func run():
	var args:=OS.get_cmdline_user_args()
	out=args[-1]
	var level:=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	if level=="jungle":
		player="OpenTP"
		if not await lobby():return
		if not await resume_world("jungle","U"):return
	else:
		player="Astra"
		await frames(24)
		if not await use(control("tile0"),"campaign"): return
		if not await use(control("tile1"),"Inc"): return
		if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"):return
		await frames(12)
		await key(KEY_ESCAPE)
		if not await until(func():return control("Profile0")!=null,300,"profile"):return
		await frames(8)
		if not await use(label_button(["Astra"]),"Astra"):return
		if not await use(control("EnterGame"),"resume"):return
		if not await until(func():return loader.CurrentLevel==level,600,"park"):return
	await frames(18)
	var first:=await catalogue_count()
	if first<1:return stop("initial catalogue")
	await key(KEY_F1)
	await frames(6)
	if not control("DebugSearch"):return stop("F1 opens debug")
	var button:Button=root.find_child("DebugResearchAll",true,false)
	if not button:return stop("research button installed")
	var tabs:TabContainer=button.get_parent().get_parent()
	var bar:=tabs.get_tab_bar()
	await click(bar.global_position+bar.get_tab_rect(button.get_parent().get_index()).get_center())
	await frames(6)
	if not button.is_visible_in_tree() or button.disabled:return stop("F1 Attractions enabled")
	var previous=JSON.parse_string(loader.CapturePark()).VisitorState.Research
	if not await use(button,"all research"):return
	await frames(4)
	var result=JSON.parse_string(loader.CapturePark()).VisitorState.Research
	shot("unlocked")
	print("DEBUG_ALL ",level," initial=",previous.Done.size()," now=",result.Done.size()," upgrades=",result.get("Upgrades",[]).size()," pending=",result.get("World",{}).get("Pending",[]).size()," paid=",result.Paid)
	if result.Done.size()<=previous.Done.size() or not result.get("World",{}).get("Pending",[]).is_empty():return stop("all projects completed")
	if not await use(button,"repeat research"):return
	if result!=JSON.parse_string(loader.CapturePark()).VisitorState.Research:return stop("idempotent")
	await key(KEY_F1)
	await frames(6)
	var last:=await catalogue_count()
	if last<first:return stop("catalogue regression")
	print("DEBUG_ROWS ",level," before=",first," after=",last)
	if not await save_checkpoint("Z"):return
	print("DEBUG_OK ",level)
	quit(0)
