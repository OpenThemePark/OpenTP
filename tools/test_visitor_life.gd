# Godot .NET --fixed-fps 30 --script res://tools/test_visitor_life.gd -- science [/absolute/shots]
# What makes visitors alive: the walk keeps pace with the ground, thought bubbles, voices,
# the murmur of the crowd, and the card opened by a click. Needs a window (use a virtual display).
extends "res://tools/test_visitors.gd"

var sounds := {}
var bubbles := 0

# Watches every frame for bubbles up and voices playing.
func observe():
	for child in visitors().get_children():
		if child is Sprite3D and child.has_node("thought") and child.get_node("thought").visible:
			bubbles += 1
		if str(child.name).begins_with("voice_") or child.name == "crowd":
			for player in child.get_children():
				if player.has_meta("rse_sound"): sounds[player.get_meta("rse_sound")] = true

func shot(name: String):
	if out == "": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, name])

func body_with(test: Callable) -> Sprite3D:
	for child in visitors().get_children():
		if child is Sprite3D and child.has_node("thought") and child.visible and test.call(child):
			return child
	return null

# Waits for a visitor who passes the test, with the camera close on them.
func close_on(test: Callable, limit: int) -> Sprite3D:
	for i in limit:
		await process_frame
		observe()
		var body := body_with(test)
		if body:
			await follow(body, 0.35, 45)
			return body
	return null

# The camera glides to its target: keep it on the walker until it is there.
func follow(body: Sprite3D, zoom: float, count: int):
	for i in count:
		if not is_instance_valid(body): return
		park.set("_zoom", zoom)
		park.set("_target", body.global_position)
		await process_frame
		observe()

func press_escape():
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = KEY_ESCAPE
		event.physical_keycode = KEY_ESCAPE
		event.pressed = down
		Input.parse_input_event(event)
		await frames(3)

func click_at(at: Vector2):
	root.warp_mouse(at)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	await frames(2)
	for pressed in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.pressed = pressed
		button.position = at
		root.push_input(button, true)
	await frames(3)

func start():
	var args = OS.get_cmdline_user_args()
	out = args[1] if args.size() > 1 else ""
	# The mission mail would cover the park and take the click.
	var seen := ConfigFile.new()
	seen.set_value("arrivals", args[0], true)
	seen.set_value("campaign", "briefed", 0)
	seen.save("user://missions.cfg")
	var scene = load("res://scenes/main.tscn").instantiate()
	loader = scene.get_node("LevelLoader")
	loader.LevelName = args[0]
	root.add_child(scene)
	await frames(30)
	for node in root.find_children("*", "Node", true, false):
		var script = node.get_script()
		if script and script.resource_path.ends_with("ParkCamera.cs"): park = node
		if script and script.resource_path.ends_with("ParkCursorController.cs"): controller = node
	check(visitors() != null and park != null, "the park has visitors and a camera")
	if visitors() == null:
		quit(1)
		return

	# The shipped price of an empty park is judged too dear: people think about it.
	var gates = loader.get_node_or_null("features/Gates")
	if gates == null: gates = loader.get_node("features/gates")
	await wait_for(func(d): return "AtBooth" in d or "Admitted" in d, 6000, "a visitor reaches the booths")
	check(click(gates, "Open"), "the gates open from their menu")
	var thinker := await close_on(func(b): return b.get_node("thought").visible, 4000)
	check(thinker != null, "a visitor shows a thought bubble")
	if thinker:
		await shot("%s_thought" % args[0])

	check(click(gates, "Edit entrance"), "the entrance screen opens from the gate")
	await frames(5)
	root.find_child("Entrance", true, false).find_child("Price", true, false).value = 5
	root.find_child("Entrance", true, false).hide()

	# A bubble in the open, past the booths.
	var inside := await close_on(func(b): return b.get_node("thought").visible and b.global_position.z < -140, 4000)
	check(inside != null, "a visitor inside the park shows a thought bubble")
	if inside:
		await shot("%s_thought_inside" % args[0])

	# A walker changes picture several times a second: a turn of the park is a quarter.
	var walker := await close_on(func(b): return true, 3000)
	var changes := 0
	var moving := 0
	var best := 0.0
	for i in 1800:
		await process_frame
		observe()
		if walker == null or not is_instance_valid(walker): walker = body_with(func(b): return true)
		if walker == null: continue
		var before: Texture2D = walker.texture
		var from: Vector3 = walker.global_position
		await process_frame
		if not is_instance_valid(walker): continue
		if from.distance_to(walker.global_position) > 0.05:
			moving += 1
			if walker.texture != before: changes += 1
		if moving == 90: break
	if moving > 0: best = changes * 30.0 / moving
	check(best > 8.0, "a walker's picture changes %.1f times a second over %d frames" % [best, moving])
	if walker != null and is_instance_valid(walker):
		await follow(walker, 0.35, 45)
		for i in 4:
			await follow(walker, 0.35, 2)
			await shot("%s_walk_%d" % [args[0], i])

	# A click on a visitor opens their card.
	var chosen := await close_on(func(b): return true, 3000)
	check(chosen != null, "a visitor to click")
	if chosen:
		var height: float = chosen.texture.get_height() * chosen.pixel_size
		await click_at(park.unproject_position(chosen.global_position + park.global_basis.y * height / 2))
		var card := root.find_child("Satisfaction", true, false)
		check(card != null and card.is_visible_in_tree(), "the click opens the visitor card")
		await frames(10)
		await shot("%s_card" % args[0])
	await press_escape()
	for i in 3600:
		await process_frame
		observe()
	var crowd := body_with(func(b): return true)
	if crowd: await follow(crowd, 1.0, 60)
	check(visitors().CrowdControl > 0 and visitors().has_node("crowd"),
		"the crowd murmurs for %d people in view" % visitors().CrowdControl)
	check(bubbles > 0, "bubbles were up on %d frames" % bubbles)
	check(sounds.keys().any(func(id): return id != 91), "visitors were heard: %s" % str(sounds.keys()))
	check(91 in sounds, "the murmur of the crowd plays (cat_kids 91)")

	print("VISITOR_LIFE_TEST ", args[0], " failures=", failures)
	quit(1 if failures else 0)
