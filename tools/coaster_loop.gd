# Sets pylons through a builder's yellow cells until the loop can be linked to its start.
extends RefCounted
func link(builder) -> bool:
	for side in [1, -1]:
		var start := Vector2(builder.StartTile)
		var end := Vector2(builder.EndTile)
		var along := (end - start).normalized()
		var across: Vector2 = Vector2(-along.y, along.x) * side
		var waypoints := [end + along * 6, end + along * 6 + across * 9, end + across * 12,
			start + across * 12, start - along * 6 + across * 7, start - along * 5, start]
		var next := 0
		var set_count := 0
		for i in 30:
			if next >= 4 and builder.CanLink(): return true
			var best = null
			for tile in builder.ValidTiles():
				if best == null or Vector2(tile).distance_to(waypoints[next]) < Vector2(best).distance_to(waypoints[next]):
					best = tile
			if best == null or not builder.AddPylon(best): break
			set_count += 1
			if Vector2(best).distance_to(waypoints[next]) < 4 and next < waypoints.size() - 1: next += 1
		for i in set_count: builder.Undo()
	return false
