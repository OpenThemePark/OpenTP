# Data folder of an installed game, for scripts: OPENTPI_INC / OPENTPI_WORLD, else the
# folder chosen in the setup wizard. Empty when unknown.
extends RefCounted

func inc() -> String:
	return _data("inc")

func world() -> String:
	return _data("world")

func _data(key: String) -> String:
	var folder := OS.get_environment("OPENTPI_" + key.to_upper())
	if folder == "":
		var config := ConfigFile.new()
		if config.load("user://opentp_options.cfg") == OK:
			folder = config.get_value("data", key + "_path", "")
	if folder == "":
		return ""
	for name in DirAccess.get_directories_at(folder):
		if name.to_lower() == "data":
			return folder.path_join(name)
	return folder
