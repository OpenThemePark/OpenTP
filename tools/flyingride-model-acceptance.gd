extends SceneTree
# Explicit CLI acceptance only. Never installed in a level or project startup.
func _initialize() -> void:
	if not "--flyingride-model-acceptance" in OS.get_cmdline_user_args():
		printerr("MODEL_ACCEPTANCE_REFUSED: supply -- --flyingride-model-acceptance")
		quit(2)
		return
	var script = load("res://scripts/Runtime/VM/FlyingRideModelAcceptance.cs")
	if script == null or not script.can_instantiate():
		printerr("MODEL_ACCEPTANCE_FAIL: acceptance adapter missing or not built")
		quit(1)
		return
	var harness = script.new()
	root.add_child(harness)
	if not harness.RunAcceptance():
		printerr("MODEL_ACCEPTANCE_FAIL: constructor/model/lifecycle assertions did not pass")
		quit(1)
		return
	print("MODEL_ACCEPTANCE_PASS")
	harness.free()
	quit(0)
