extends SceneTree
# Explicit CLI acceptance only. Never installed in a level or project startup.
func _initialize() -> void:
	if not "--flyingride-script-model-acceptance" in OS.get_cmdline_user_args():
		printerr("SCRIPT_MODEL_ACCEPTANCE_REFUSED: supply -- --flyingride-script-model-acceptance")
		quit(2)
		return
	var script = load("res://scripts/Runtime/VM/FlyingRideScriptModelAcceptance.cs")
	if script == null or not script.can_instantiate():
		printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: acceptance adapter missing or not built")
		quit(1)
		return
	var harness = script.new()
	root.add_child(harness)
	if not harness.RunAcceptance():
		printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: constructor/model/lifecycle assertions did not pass")
		quit(1)
		return
	print("SCRIPT_MODEL_ACCEPTANCE_PASS")
	harness.free()
	quit(0)
