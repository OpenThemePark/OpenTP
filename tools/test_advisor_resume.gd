# Resume the named Science checkpoint immediately before the first gate hint.
extends "res://tools/test_park_advisor.gd"

func run():
	player="Astra"
	out=OS.get_cmdline_user_args()[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(24)
	if not await use(control("tile0"),"campaign"):return
	if not await use(control("tile1"),"Inc"):return
	if not await until(func():return loader.CurrentLevel=="wIntro",300,"intro"):return
	await frames(12)
	await key(KEY_ESCAPE)
	if not await until(func():return control("Profile0")!=null,300,"profile"):return
	await frames(8)
	if not await use(label_button(["Astra"]),"Astra"):return
	if not await use(control("EnterGame"),"resume"):return
	if not await until(func():return loader.CurrentLevel=="science",600,"Science"):return
	var data=JSON.parse_string(loader.CapturePark())
	if data.GateOpenRequested or data.Objects[0].TypeId!=1100:return stop("saved Bellows and closed gate")
	if not await use(control("giz_park"),"park"):return
	if not await use(control("ToolbarPopup").find_children("*","Button",true,false)[0],"entrance"):return
	await use(control("OpenPark"),"open park")
