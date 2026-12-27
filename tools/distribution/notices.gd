extends SceneTree

func _initialize():
	var output=FileAccess.open(OS.get_cmdline_user_args()[0],FileAccess.WRITE)
	if not output:
		quit(1)
		return
	output.store_line(Engine.get_license_text())
	output.store_line(JSON.stringify(Engine.get_copyright_info(),"  "))
	for name in Engine.get_license_info():
		output.store_line(name)
		output.store_line(Engine.get_license_info()[name])
	output.close()
	quit(0)
