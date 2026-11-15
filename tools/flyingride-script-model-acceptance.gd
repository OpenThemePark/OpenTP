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
	if "--flyingride-script-model-continuation" in OS.get_cmdline_user_args():
		# Check the managed result, not the requested flag or a possibly stale report.
		# Older baseline DLLs have no result method: fail explicitly before calling it.
		if not harness.has_method("IsContinuationCompleted"):
			printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: managed continuation completion method missing (stale baseline DLL)")
			harness.free()
			quit(1)
			return
		var completed = harness.call("IsContinuationCompleted")
		if typeof(completed) != TYPE_BOOL or completed != true:
			printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: managed continuation did not complete all themes and teardown")
			harness.free()
			quit(1)
			return
	if "--flyingride-script-model-registry-binding" in OS.get_cmdline_user_args():
		if not harness.has_method("IsRegistryBindingCompleted"):
			printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: managed registry binding completion method missing (stale DLL)")
			harness.free()
			quit(1)
			return
		var registry_completed = harness.call("IsRegistryBindingCompleted")
		if typeof(registry_completed) != TYPE_BOOL or registry_completed != true:
			printerr("SCRIPT_MODEL_ACCEPTANCE_FAIL: managed registry binding did not complete")
			harness.free()
			quit(1)
			return
	print("SCRIPT_MODEL_ACCEPTANCE_PASS")
	if "--flyingride-script-model-registry-binding" in OS.get_cmdline_user_args():
		print("SCRIPT_MODEL_REGISTRY_BINDING_PASS: bounded registry binding; see actual service boundaries; no flight")
	if "--flyingride-script-model-continuation" in OS.get_cmdline_user_args():
		print("SCRIPT_MODEL_CONTINUATION_PASS: shipped controls through ENDSLICE; domain refused at missing resource binding; no flight")
	harness.free()
	quit(0)
