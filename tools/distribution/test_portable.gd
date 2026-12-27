# External test driver. Never shipped in the portable folder.
extends SceneTree
var out:String

func frames(n:int):
	for i in n: await process_frame

func shot(name:String):
	RenderingServer.force_draw(false)
	root.get_texture().get_image().save_png(out+"/"+name+".png")

func fail(message:String):
	print("PORTABLE_FAIL ",message)
	quit(1)

func type_path(field:LineEdit,value:String):
	field.grab_focus()
	field.select_all()
	DisplayServer.clipboard_set(value)
	for pressed in [true,false]:
		var key:=InputEventKey.new()
		key.keycode=KEY_V
		key.ctrl_pressed=true
		key.pressed=pressed
		Input.parse_input_event(key)
		await frames(2)

func _initialize():
	run.call_deferred()

func run():
	var args=OS.get_cmdline_user_args()
	out=args[0]
	var scene=load("res://scenes/main.tscn").instantiate()
	var loader=scene.get_node("LevelLoader")
	root.add_child(scene)
	await frames(12)
	var wizard=scene.get_node_or_null("DataSetupWizard")
	if args[1]=="setup":
		if not wizard: return fail("fresh wizard")
		var confirm:Button=wizard.find_child("confirm",true,false)
		var field:LineEdit=wizard.find_child("path_"+args[2],true,false)
		if not confirm.disabled: return fail("empty folder")
		await type_path(field,args[3])
		if field.text!=args[3] or not confirm.disabled: return fail("reject incomplete folder")
		var missing="lobby.wad" if args[2]=="world" else "levels/science"
		if not wizard.find_children("*","Label",true,false).any(func(label):return label.text.contains(missing)):
			return fail("missing marker")
		shot(args[2]+"_incomplete")
		await type_path(field,args[4])
		if confirm.disabled or field.text!=args[4]: return fail("corrected path")
		confirm.grab_focus()
		for pressed in [true,false]:
			var key:=InputEventKey.new()
			key.keycode=KEY_ENTER
			key.pressed=pressed
			Input.parse_input_event(key)
			await frames(3)
		await frames(30)
		if scene.get_node_or_null("DataSetupWizard"): return fail("confirm")
	elif wizard: return fail("cold profile")
	if loader.CurrentLevel!="menu" or not root.find_child("tile0",true,false): return fail("title menu")
	shot(args[2]+"_"+args[1])
	if args[1]=="cold":
		var park:="science" if args[2]=="inc" else "jungle"
		loader.Reload(park)
		await frames(30)
		if loader.CurrentLevel!=park or not loader.get_node_or_null("visitors"): return fail("simulation")
		var names=loader.GetLoadedFontNames()
		if names.is_empty(): return fail("installed fonts")
		var font=ResourceLoader.load(loader.GetFontPath(names[0]))
		if not font is FontFile or font.data.is_empty():return fail("font unavailable")
		print("PORTABLE_FONTS ",names.size()," ",park," ",loader.ParkTurn)
		shot(park)
	print("PORTABLE_OK ",args[2]," ",args[1])
	quit(0)
